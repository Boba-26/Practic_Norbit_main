using System.Data;
using Microsoft.Data.SqlClient;

namespace StoreCrud;

/// <summary>Выполняет операции каталога через параметризованные команды ADO.NET.</summary>
internal sealed class AdoProductStore(string connectionString) : IProductStore
{
    // Порядок столбцов согласован с порядковыми индексами в MapProduct.
    private const string SelectProducts =
        "SELECT ProductID, CategoryID, SKU, Name, Price, IsActive FROM dbo.Products";

    /// <inheritdoc/>
    public async Task CreateAsync(Product product, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await using var command = new SqlCommand("""
            INSERT INTO dbo.Products (ProductID, CategoryID, SKU, Name, Price, IsActive)
            VALUES (@id, @categoryId, @sku, @name, @price, @isActive);
            """, connection);
        AddProductParameters(command, product);
        await connection.OpenAsync(cancellationToken);
        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<Product>> ListAsync(CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await using var command = new SqlCommand(SelectProducts + " ORDER BY ProductID;", connection);
        await connection.OpenAsync(cancellationToken);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        var products = new List<Product>();
        while (await reader.ReadAsync(cancellationToken))
            products.Add(MapProduct(reader));

        return products;
    }

    /// <inheritdoc/>
    public async Task<Product?> ReadAsync(int id, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await using var command = new SqlCommand(SelectProducts + " WHERE ProductID = @id;", connection);
        command.Parameters.Add("@id", SqlDbType.Int).Value = id;
        await connection.OpenAsync(cancellationToken);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        return await reader.ReadAsync(cancellationToken) ? MapProduct(reader) : null;
    }

    /// <inheritdoc/>
    /// <remarks>Считывает @@ROWCOUNT той же командой сразу после UPDATE.</remarks>
    public async Task<bool> UpdateAsync(Product product, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await using var command = new SqlCommand("""
            UPDATE dbo.Products
            SET CategoryID = @categoryId, SKU = @sku, Name = @name, Price = @price, IsActive = @isActive
            WHERE ProductID = @id;
            SELECT @@ROWCOUNT;
            """, connection);
        AddProductParameters(command, product);
        await connection.OpenAsync(cancellationToken);
        return (int)(await command.ExecuteScalarAsync(cancellationToken))! == 1;
    }

    /// <inheritdoc/>
    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        await using var connection = new SqlConnection(connectionString);
        await using var command = new SqlCommand("""
            DELETE FROM dbo.Products WHERE ProductID = @id;
            SELECT @@ROWCOUNT;
            """, connection);
        command.Parameters.Add("@id", SqlDbType.Int).Value = id;
        await connection.OpenAsync(cancellationToken);
        return (int)(await command.ExecuteScalarAsync(cancellationToken))! == 1;
    }

    /// <summary>Читает текущую строку в порядке столбцов из SelectProducts.</summary>
    private static Product MapProduct(SqlDataReader reader) => new(
        reader.GetInt32(0), reader.GetInt32(1), reader.GetString(2),
        reader.GetString(3), reader.GetDecimal(4), reader.GetBoolean(5));

    /// <summary>Привязывает параметры записи с SQL-типами, длинами и точностью из схемы Products.</summary>
    private static void AddProductParameters(SqlCommand command, Product product)
    {
        command.Parameters.Add("@id", SqlDbType.Int).Value = product.Id;
        command.Parameters.Add("@categoryId", SqlDbType.Int).Value = product.CategoryId;
        command.Parameters.Add("@sku", SqlDbType.NVarChar, 32).Value = product.Sku;
        command.Parameters.Add("@name", SqlDbType.NVarChar, 100).Value = product.Name;
        var price = command.Parameters.Add("@price", SqlDbType.Decimal);
        price.Precision = 12;
        price.Scale = 2;
        price.Value = product.Price;
        command.Parameters.Add("@isActive", SqlDbType.Bit).Value = product.IsActive;
    }

    /// <inheritdoc/>
    /// <remarks>Каждая операция сама закрывает соединение и команду.</remarks>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
