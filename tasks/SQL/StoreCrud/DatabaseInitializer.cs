using System.Data;
using Microsoft.Data.SqlClient;

namespace StoreCrud;

/// <summary>Создаёт учебную базу и загружает схему из ресурса сборки.</summary>
internal static class DatabaseInitializer
{
    /// <summary>Создаёт базу при необходимости и загружает демонстрационную схему в пустую базу.</summary>
    /// <param name="connectionString">Строка подключения с именем целевой базы.</param>
    /// <param name="cancellationToken">Токен отмены подключения и выполнения SQL-команд.</param>
    /// <returns><see langword="true"/> после загрузки схемы или <see langword="false"/>, если все её таблицы уже есть.</returns>
    /// <exception cref="ArgumentException">Строка подключения не содержит допустимого имени базы.</exception>
    public static async Task<bool> InitializeAsync(string connectionString, CancellationToken cancellationToken)
    {
        var settings = new SqlConnectionStringBuilder(connectionString);
        string database = settings.InitialCatalog;
        if (string.IsNullOrWhiteSpace(database) || database.Length > 128 ||
            !string.IsNullOrEmpty(settings.AttachDBFilename))
            throw new ArgumentException("Для init укажите имя базы в параметре Database строки подключения.");

        // Все вызовы init берут блокировку в master и держат её до завершения загрузки схемы.
        settings.InitialCatalog = "master";
        // Закрытие физического соединения освобождает блокировку даже после отмены команды.
        settings.Pooling = false;
        await using var connection = new SqlConnection(settings.ConnectionString);
        await connection.OpenAsync(cancellationToken);

        await using var createDatabase = new SqlCommand("""
            DECLARE @lockResult int;
            EXEC @lockResult = sys.sp_getapplock
                @Resource = N'NorbitStore.Schema', @LockMode = 'Exclusive',
                @LockOwner = 'Session', @LockTimeout = 15000;
            IF @lockResult < 0
                THROW 50002, N'Не удалось получить блокировку инициализации базы.', 1;

            IF DB_ID(@database) IS NULL
            BEGIN
                DECLARE @sql nvarchar(300) = N'CREATE DATABASE ' + QUOTENAME(@database);
                EXEC sys.sp_executesql @sql;
            END;
            """, connection) { CommandTimeout = 90 };
        createDatabase.Parameters.Add("@database", SqlDbType.NVarChar, 128).Value = database;
        await createDatabase.ExecuteNonQueryAsync(cancellationToken);
        // Смена базы на том же подключении сохраняет блокировку до окончания init.
        await connection.ChangeDatabaseAsync(database, cancellationToken);

        await using var checkSchema = new SqlCommand("""
            SELECT COUNT(*)
            FROM sys.tables
            WHERE schema_id = SCHEMA_ID(N'dbo')
              AND name IN (N'Categories', N'Products', N'Customers', N'Orders', N'OrderItems');
            """, connection);
        if ((int)(await checkSchema.ExecuteScalarAsync(cancellationToken))! == 5)
            return false;

        // CLI и ручной запуск используют один скрипт схемы. Сборка содержит его как ресурс.
        using var script = typeof(DatabaseInitializer).Assembly.GetManifestResourceStream("NorbitStore.Schema.sql")
            ?? throw new InvalidOperationException("Скрипт схемы отсутствует в сборке.");
        using var reader = new StreamReader(script);
        await using var createSchema = new SqlCommand(await reader.ReadToEndAsync(cancellationToken), connection);
        await createSchema.ExecuteNonQueryAsync(cancellationToken);
        return true;
    }
}
