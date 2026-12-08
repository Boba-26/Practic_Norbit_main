using System.Globalization;
using System.Text;
using StoreAnalytics.Data;
using StoreAnalytics.Models;
using StoreAnalytics.Services;

namespace StoreAnalytics;

/// <summary>Запускает отчёт и демонстрирует операции LINQ на воспроизводимых данных.</summary>
internal static class Program
{
    private const int DefaultPageSize = 10;
    private const decimal PriceBandWidth = 500m;
    private const decimal ExpensiveProductThreshold = 100_000m;

    /// <summary>Читает аргументы каталога, строит отчёт и выводит примеры LINQ.</summary>
    /// <param name="args">Необязательные аргументы: строка поиска, номер страницы и размер страницы.</param>
    /// <returns>Код 0 после отчёта, 1 при ошибке в аргументах.</returns>
    private static int Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");

        int pageNumber = 1;
        int pageSize = DefaultPageSize;
        if (args.Length > 3 ||
            (args.Length > 1 && (!int.TryParse(args[1], out pageNumber) || pageNumber < 1)) ||
            (args.Length > 2 && (!int.TryParse(args[2], out pageSize) || pageSize < 1)))
        {
            Console.Error.WriteLine("Использование: StoreAnalytics [поиск] [номер страницы] [размер страницы]");
            Console.Error.WriteLine("Номер и размер страницы должны быть положительными целыми числами.");
            return 1;
        }

        string? searchText = args.Length > 0 ? args[0] : null;
        Category[] categories = TestDataFactory.CreateCategories();
        Supplier[] suppliers = TestDataFactory.CreateSuppliers();
        List<Product> products = TestDataFactory.CreateProducts();
        Order[] orders = TestDataFactory.CreateOrders();

        StoreAnalyticsReport report = StoreAnalyticsService.BuildReport(
            categories, suppliers, products, orders,
            minPrice: null, maxPrice: null, categoryId: null,
            searchText: searchText, pageNumber: pageNumber, pageSize: pageSize);

        PrintReport(report, pageNumber);
        PrintPriceBands(categories, products);
        DemonstrateElementOperators(categories, products);
        DemonstrateQueryExecution(products);
        return 0;
    }

    /// <summary>Выводит сводку, страницу каталога, остатки и рейтинг.</summary>
    /// <param name="report">Готовый отчёт с рассчитанными показателями.</param>
    /// <param name="pageNumber">Номер страницы для заголовка.</param>
    private static void PrintReport(StoreAnalyticsReport report, int pageNumber)
    {
        Console.WriteLine("Аналитика интернет-магазина");
        Console.WriteLine(
            $"Товаров всего: {report.TotalProducts} | Активных: {report.ActiveProducts} | " +
            $"Без остатка: {report.OutOfStockProducts}");
        Console.WriteLine($"Стоимость запасов: {report.TotalStockValue:C2}");
        Console.WriteLine($"Средняя цена активного товара: {FormatPrice(report.AverageActiveProductPrice)}");

        Console.WriteLine();
        Console.WriteLine($"Каталог, страница {pageNumber}");
        if (report.CatalogPage.Count == 0)
        {
            Console.WriteLine("На этой странице нет товаров.");
        }

        foreach (ProductCatalogItem item in report.CatalogPage)
        {
            Console.WriteLine(
                $"#{item.Id} {item.Name} | {item.CategoryName} | Поставщик: {item.SupplierName} | " +
                $"{item.Price:C2} | С НДС: {item.PriceWithTax:C2} | {item.StockStatus}");
        }

        Console.WriteLine();
        Console.WriteLine("Остатки по категориям");
        foreach (CategoryStockReport category in report.Categories)
        {
            Console.WriteLine(
                $"{category.CategoryName} | Товаров: {category.ProductCount} | Активных: {category.ActiveProductCount} | " +
                $"В наличии: {category.InStockProductCount} | Единиц на складе: {category.TotalStockQuantity} | " +
                $"Стоимость запасов: {category.TotalStockValue:C2}");
            Console.WriteLine(
                $"  Цены. Средняя: {FormatPrice(category.AveragePrice)} | " +
                $"Минимальная: {FormatPrice(category.MinPrice)} | Максимальная: {FormatPrice(category.MaxPrice)}");
        }

        Console.WriteLine();
        Console.WriteLine("Топ-5 товаров по выручке");
        foreach (ProductSalesReport sale in report.TopSellingProducts)
        {
            Console.WriteLine(
                $"#{sale.ProductId} {sale.ProductName} | Продано: {sale.TotalQuantity} | " +
                $"Заказов: {sale.OrdersCount} | Выручка: {sale.Revenue:C2}");
        }
    }

    /// <summary>Демонстрирует группировку по категории и нижней границе цены.</summary>
    private static void PrintPriceBands(IEnumerable<Category> categories, IEnumerable<Product> products)
    {
        Dictionary<int, string> categoryNames = categories.ToDictionary(category => category.Id, category => category.Name);
        var priceBands = products
            // Цена точно на границе входит в диапазон, который начинается с этой цены.
            .GroupBy(product => new
            {
                product.CategoryId,
                LowerBound = decimal.Floor(product.Price / PriceBandWidth) * PriceBandWidth
            })
            .Select(group => new
            {
                CategoryName = categoryNames.GetValueOrDefault(group.Key.CategoryId, "Неизвестная категория"),
                group.Key.LowerBound,
                ProductCount = group.Count()
            })
            .OrderBy(band => band.CategoryName, StringComparer.CurrentCulture)
            .ThenBy(band => band.LowerBound);

        Console.WriteLine();
        Console.WriteLine("Товары по категориям и ценовым диапазонам [нижняя граница, верхняя граница)");
        foreach (var band in priceBands)
        {
            Console.WriteLine(
                $"{band.CategoryName} | [{band.LowerBound:C0}, {band.LowerBound + PriceBandWidth:C0}) | " +
                $"Товаров: {band.ProductCount}");
        }
    }

    /// <summary>Сравнивает поиск необязательного товара с выбором категории, которая должна быть единственной.</summary>
    private static void DemonstrateElementOperators(IEnumerable<Category> categories, IEnumerable<Product> products)
    {
        Product? firstExpensiveProduct = products.FirstOrDefault(product => product.Price > ExpensiveProductThreshold);
        // Single проверяет наличие ровно одной категории с известным уникальным ID.
        Category electronics = categories.Single(category => category.Id == TestDataFactory.ElectronicsCategoryId);

        Console.WriteLine();
        Console.WriteLine($"FirstOrDefault, товар дороже {ExpensiveProductThreshold:C0}: " +
            (firstExpensiveProduct?.Name ?? "Совпадений нет"));
        Console.WriteLine($"Single, категория с ID {electronics.Id}: {electronics.Name}");
    }

    /// <summary>Показывает отложенный запрос, снимок списка и переход от IQueryable к IEnumerable.</summary>
    private static void DemonstrateQueryExecution(List<Product> products)
    {
        // Копия позволяет изменить источник демонстрационного запроса, сохранив данные отчёта.
        List<Product> demoProducts = [.. products];
        IEnumerable<Product> activeProducts = demoProducts.Where(product => product.IsActive);
        List<Product> snapshot = activeProducts.ToList();
        demoProducts.Add(new Product(21, "Фонарик", 4, 5, 690m, 3, true, new DateTime(2026, 1, 16)));

        Console.WriteLine();
        Console.WriteLine("Отложенное выполнение и материализация");
        Console.WriteLine($"После добавления товара запрос вернул {activeProducts.Count()}, снимок хранит {snapshot.Count}.");

        // Queryable.Where передаёт провайдеру дерево выражения. Провайдер для списка
        // выполняет запрос в памяти, поэтому AsQueryable здесь не формирует SQL.
        IQueryable<Product> queryableActiveProducts = demoProducts
            .AsQueryable()
            .Where(product => product.IsActive);

        // После AsEnumerable выбирается Enumerable.Where, который принимает делегат.
        // Делегат вызывается локально по мере перечисления результатов запроса.
        IEnumerable<Product> localQuery = queryableActiveProducts
            .AsEnumerable()
            .Where(product => product.Name.Contains("кабель", StringComparison.OrdinalIgnoreCase));

        Console.WriteLine($"AsQueryable, активных товаров в памяти: {queryableActiveProducts.Count()}.");
        Console.WriteLine($"AsEnumerable, активных товаров со словом «кабель»: {localQuery.Count()}.");
    }

    private static string FormatPrice(decimal? price) => price?.ToString("C2") ?? "—";
}
