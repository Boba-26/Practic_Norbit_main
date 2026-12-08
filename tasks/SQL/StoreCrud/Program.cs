using System.Globalization;
using System.Text;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using StoreCrud;

Console.OutputEncoding = Encoding.UTF8;
if (args.Length == 0 || args is ["--help"] or ["-h"] or ["help"])
{
    PrintHelp();
    return 0;
}

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

try
{
    if (args is ["init"])
    {
        var initialized = await DatabaseInitializer.InitializeAsync(GetConnectionString(), cancellation.Token);
        Console.WriteLine(initialized ? "Схема и демонстрационные данные созданы." : "Схема уже существует.");
        return 0;
    }

    if (args.Length < 2 || args[0] is not ("ado" or "ef"))
        throw new ArgumentException("Укажите режим ado или ef. Список команд доступен через --help.");

    var command = args[1];
    // Аргументы проверяются до чтения конфигурации и создания хранилища.
    var (id, product) = command switch
    {
        "list" when args.Length == 2 => (0, (Product?)null),
        "get" or "delete" when args.Length == 3 => (ParseId(args[2], "ID товара"), null),
        "create" or "update" when args.Length == 8 => (0, ParseProduct(args)),
        _ => throw new ArgumentException("Проверьте команду и количество аргументов. Используйте --help.")
    };

    var connectionString = GetConnectionString();
    await using IProductStore store = args[0] == "ado"
        ? new AdoProductStore(connectionString)
        : new EfProductStore(connectionString);

    switch (command)
    {
        case "list":
            var products = await store.ListAsync(cancellation.Token);
            if (products.Count == 0)
                Console.WriteLine("В каталоге нет товаров.");
            foreach (var item in products)
                PrintProduct(item);
            break;
        case "get":
            var found = await store.ReadAsync(id, cancellation.Token);
            if (found is null)
                return NotFound(id);
            PrintProduct(found);
            break;
        case "create":
            await store.CreateAsync(product!, cancellation.Token);
            Console.WriteLine($"Товар {product!.Id} создан.");
            break;
        case "update":
            if (!await store.UpdateAsync(product!, cancellation.Token))
                return NotFound(product!.Id);
            Console.WriteLine($"Товар {product!.Id} обновлён.");
            break;
        case "delete":
            if (!await store.DeleteAsync(id, cancellation.Token))
                return NotFound(id);
            Console.WriteLine($"Товар {id} удалён.");
            break;
    }

    return 0;
}
catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
{
    Console.Error.WriteLine("Операция отменена.");
    return 130;
}
catch (SqlException error)
{
    return ReportSqlError(error);
}
catch (DbUpdateException error) when (error.InnerException is SqlException)
{
    return ReportSqlError((SqlException)error.InnerException);
}
catch (ArgumentException error)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}
catch (Exception error) when (error is FileNotFoundException or FormatException or InvalidDataException)
{
    Console.Error.WriteLine("Проверьте наличие и формат appsettings.json.");
    return 2;
}

// Читаем настройки рядом со сборкой. ConnectionStrings__NorbitStore из окружения имеет приоритет.
static string GetConnectionString()
{
    var configuration = new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json")
        .AddEnvironmentVariables()
        .Build();
    string? value = configuration.GetConnectionString("NorbitStore");
    if (string.IsNullOrWhiteSpace(value))
        throw new ArgumentException("Укажите ConnectionStrings:NorbitStore в appsettings.json.");

    SqlConnectionStringBuilder settings;
    try
    {
        settings = new SqlConnectionStringBuilder(value);
    }
    catch (ArgumentException)
    {
        throw new ArgumentException("Проверьте формат строки подключения ConnectionStrings:NorbitStore.");
    }

    if (string.IsNullOrWhiteSpace(settings.DataSource) || string.IsNullOrWhiteSpace(settings.InitialCatalog))
        throw new ArgumentException("Укажите Server и Database в строке подключения.");
    return settings.ConnectionString;
}

// Проверяем значения в пределах типов SQL Server до передачи в ADO.NET или EF Core.
static Product ParseProduct(string[] arguments)
{
    var id = ParseId(arguments[2], "ID товара");
    var categoryId = ParseId(arguments[3], "ID категории");
    var sku = arguments[4].Trim();
    var name = arguments[5].Trim();
    if (sku.Length is < 1 or > 32 || name.Length is < 1 or > 100)
        throw new ArgumentException("Артикул должен содержать 1–32 символа, название — 1–100.");

    // Принимаем точку и запятую независимо от культуры операционной системы.
    if (!decimal.TryParse(arguments[6].Replace(',', '.'), NumberStyles.AllowDecimalPoint,
            CultureInfo.InvariantCulture, out var price) ||
        price > 9_999_999_999.99m || decimal.Round(price, 2) != price)
        throw new ArgumentException("Укажите цену от 0 до 9999999999.99 с точностью до двух знаков после разделителя.");

    if (!bool.TryParse(arguments[7], out var active))
        throw new ArgumentException("Для активности укажите true или false.");

    return new Product(id, categoryId, sku, name, price, active);
}

static int ParseId(string value, string label) =>
    int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0
        ? id
        : throw new ArgumentException($"{label} должен быть положительным целым числом.");

static int NotFound(int id)
{
    Console.Error.WriteLine($"Товар {id} не найден.");
    return 3;
}

// Оба режима CLI используют общий перевод ошибок SQL Server в сообщения и коды завершения.
static int ReportSqlError(SqlException error)
{
    Console.Error.WriteLine(error.Number switch
    {
        2601 or 2627 => "Товар с таким ID или артикулом уже существует.",
        547 => "Проверьте ID категории. Удалять товары из оформленных заказов нельзя.",
        208 or 4060 => "Проверьте имя базы в конфигурации и выполните init.",
        50001 or 50002 => error.Message,
        _ => $"Ошибка SQL Server ({error.Number}). Проверьте подключение и права пользователя."
    });
    return 1;
}

static void PrintProduct(Product p) =>
    Console.WriteLine($"{p.Id} | категория {p.CategoryId} | {p.Sku} | {p.Name} | " +
        $"{p.Price.ToString("F2", CultureInfo.InvariantCulture)} | {(p.IsActive ? "активен" : "неактивен")}");

static void PrintHelp() => Console.WriteLine("""
    StoreCrud — каталог интернет-магазина NorbitStore

    init
    ado|ef list
    ado|ef get <id>
    ado|ef create <id> <categoryId> <sku> <name> <price> <true|false>
    ado|ef update <id> <categoryId> <sku> <name> <price> <true|false>
    ado|ef delete <id>

    Название с пробелами заключайте в кавычки. Строка подключения задаётся в appsettings.json.
    """);
