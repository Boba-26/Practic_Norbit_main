using StoreAnalytics.Models;

namespace StoreAnalytics.Services;

/// <summary>Рассчитывает складские и торговые показатели по данным магазина в памяти.</summary>
public static class StoreAnalyticsService
{
    private const decimal TaxMultiplier = 1.20m;
    private const int LowStockThreshold = 5;
    private const int TopSellingProductCount = 5;

    /// <summary>
    /// Формирует страницу каталога, сводку по остаткам и рейтинг товаров по выручке.
    /// </summary>
    /// <param name="categories">Категории, в том числе без товаров.</param>
    /// <param name="suppliers">Справочник поставщиков.</param>
    /// <param name="products">Полный ассортимент магазина.</param>
    /// <param name="orders">Заказы с фактическими ценами продажи.</param>
    /// <param name="minPrice">Нижняя граница цены в каталоге, включительно.</param>
    /// <param name="maxPrice">Верхняя граница цены в каталоге, включительно.</param>
    /// <param name="categoryId">Идентификатор категории для отбора товаров в каталоге.</param>
    /// <param name="searchText">Фрагмент названия товара. Регистр при поиске не учитывается.</param>
    /// <param name="pageNumber">Номер страницы, начиная с единицы.</param>
    /// <param name="pageSize">Максимальное число товаров на странице.</param>
    /// <returns>Отчёт по всем исходным данным и одна страница отфильтрованного каталога.</returns>
    /// <remarks>Фильтры применяются только к странице каталога. В неё входят активные товары в наличии.</remarks>
    /// <exception cref="ArgumentNullException">Одна из входных последовательностей равна <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Номер или размер страницы меньше единицы.</exception>
    /// <exception cref="ArgumentException">
    /// Границы цены перепутаны, у товара отрицательная цена или остаток,
    /// либо в строке заказа указаны неположительное количество или отрицательная цена.
    /// </exception>
    public static StoreAnalyticsReport BuildReport(
        IEnumerable<Category> categories,
        IEnumerable<Supplier> suppliers,
        IEnumerable<Product> products,
        IEnumerable<Order> orders,
        decimal? minPrice,
        decimal? maxPrice,
        int? categoryId,
        string? searchText,
        int pageNumber,
        int pageSize)
    {
        ArgumentNullException.ThrowIfNull(categories);
        ArgumentNullException.ThrowIfNull(suppliers);
        ArgumentNullException.ThrowIfNull(products);
        ArgumentNullException.ThrowIfNull(orders);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageNumber, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(pageSize, 1);

        if (minPrice > maxPrice)
        {
            throw new ArgumentException("Минимальная цена не может превышать максимальную.", nameof(minPrice));
        }

        // Категории, товары и заказы нужны в нескольких запросах. Сохраняем элементы
        // произвольных последовательностей для повторного чтения без обращения к источнику.
        categories = categories as IReadOnlyCollection<Category> ?? categories.ToArray();
        products = products as IReadOnlyCollection<Product> ?? products.ToArray();
        orders = orders as IReadOnlyCollection<Order> ?? orders.ToArray();

        ValidateData(products, orders);

        // Если Any вернул false, подсчёт товаров с нулевым остатком можно пропустить.
        bool hasOutOfStockProducts = products.Any(product => product.StockQuantity == 0);
        int outOfStockProducts = hasOutOfStockProducts
            ? products.Count(product => product.StockQuantity == 0)
            : 0;

        return new StoreAnalyticsReport(
            TotalProducts: products.Count(),
            ActiveProducts: products.Count(product => product.IsActive),
            OutOfStockProducts: outOfStockProducts,
            TotalStockValue: products.Sum(product => product.Price * product.StockQuantity),
            AverageActiveProductPrice: products
                .Where(product => product.IsActive)
                .Average(product => (decimal?)product.Price),
            CatalogPage: BuildCatalogPage(
                categories, suppliers, products, minPrice, maxPrice, categoryId, searchText, pageNumber, pageSize),
            Categories: BuildCategoryReports(categories, products),
            TopSellingProducts: BuildSalesReports(products, orders));
    }

    /// <summary>Проверяет цены, остатки и позиции заказов до расчёта показателей.</summary>
    private static void ValidateData(IEnumerable<Product> products, IEnumerable<Order> orders)
    {
        // При первой отрицательной цене All возвращает false, и построение отчёта прекращается.
        if (!products.All(product => product.Price >= 0m))
        {
            throw new ArgumentException("Цена товара не может быть отрицательной.", nameof(products));
        }

        Product? productWithInvalidStock = products.FirstOrDefault(product => product.StockQuantity < 0);
        if (productWithInvalidStock is not null)
        {
            throw new ArgumentException(
                $"Остаток товара с ID {productWithInvalidStock.Id} не может быть отрицательным.",
                nameof(products));
        }

        foreach (Order order in orders)
        {
            OrderItem? invalidItem = order.Items.FirstOrDefault(item => item.Quantity <= 0 || item.UnitPrice < 0m);
            if (invalidItem is not null)
            {
                throw new ArgumentException(
                    $"В заказе №{order.Id} для товара с ID {invalidItem.ProductId} количество должно быть " +
                    "положительным, а цена за единицу — неотрицательной.",
                    nameof(orders));
            }
        }
    }

    /// <summary>Применяет фильтры, дополняет товары справочными данными и материализует страницу.</summary>
    private static List<ProductCatalogItem> BuildCatalogPage(
        IEnumerable<Category> categories,
        IEnumerable<Supplier> suppliers,
        IEnumerable<Product> products,
        decimal? minPrice,
        decimal? maxPrice,
        int? categoryId,
        string? searchText,
        int pageNumber,
        int pageSize)
    {
        IEnumerable<Product> filteredProducts = products.Where(product => product.IsActive && product.StockQuantity > 0);

        if (minPrice is decimal minimumPrice)
        {
            filteredProducts = filteredProducts.Where(product => product.Price >= minimumPrice);
        }

        if (maxPrice is decimal maximumPrice)
        {
            filteredProducts = filteredProducts.Where(product => product.Price <= maximumPrice);
        }

        if (categoryId is int selectedCategoryId)
        {
            filteredProducts = filteredProducts.Where(product => product.CategoryId == selectedCategoryId);
        }

        if (!string.IsNullOrWhiteSpace(searchText))
        {
            string searchTerm = searchText.Trim();
            filteredProducts = filteredProducts.Where(
                product => product.Name.Contains(searchTerm, StringComparison.OrdinalIgnoreCase));
        }

        // Левые соединения сохраняют товар при отсутствии соответствующей строки в справочнике.
        var catalogQuery =
            from product in filteredProducts
            join category in categories on product.CategoryId equals category.Id into categoryMatches
            from category in categoryMatches.DefaultIfEmpty()
            join supplier in suppliers on product.SupplierId equals (int?)supplier.Id into supplierMatches
            from supplier in supplierMatches.DefaultIfEmpty()
            select new ProductCatalogItem(
                product.Id,
                product.Name,
                category?.Name ?? "Неизвестная категория",
                supplier?.Name ?? "Не указан",
                product.Price,
                decimal.Round(product.Price * TaxMultiplier, 2, MidpointRounding.AwayFromZero),
                GetStockStatus(product.StockQuantity),
                product.IsActive);

        // Смещение может выйти за диапазон int даже при допустимом номере страницы.
        long offset = ((long)pageNumber - 1) * pageSize;
        if (offset >= int.MaxValue)
        {
            return [];
        }

        // Skip и Take должны работать по общему порядку каталога. При равных ценах и названиях
        // ID задаёт порядок между товарами, поэтому состав страницы не зависит от порядка источника.
        // ToList до фильтрации и пагинации сохранил бы в памяти строки, которые не войдут в страницу.
        return catalogQuery
            .OrderBy(item => item.Price)
            .ThenBy(item => item.Name, StringComparer.CurrentCulture)
            .ThenBy(item => item.Id)
            .Skip((int)offset)
            .Take(pageSize)
            .ToList();
    }

    private static string GetStockStatus(int stockQuantity) => stockQuantity switch
    {
        <= LowStockThreshold => "Мало осталось",
        _ => "В наличии"
    };

    /// <summary>Группирует остатки по справочнику категорий, включая категории без товаров.</summary>
    private static List<CategoryStockReport> BuildCategoryReports(
        IEnumerable<Category> categories,
        IEnumerable<Product> products)
    {
        // Nullable-проекции сохраняют отсутствие цены для пустой группы.
        return categories
            .GroupJoin(
                products,
                category => category.Id,
                product => product.CategoryId,
                (category, categoryProducts) => new CategoryStockReport(
                    CategoryName: category.Name,
                    ProductCount: categoryProducts.Count(),
                    ActiveProductCount: categoryProducts.Count(product => product.IsActive),
                    InStockProductCount: categoryProducts.Count(product => product.StockQuantity > 0),
                    TotalStockQuantity: categoryProducts.Sum(product => product.StockQuantity),
                    TotalStockValue: categoryProducts.Sum(product => product.Price * product.StockQuantity),
                    AveragePrice: categoryProducts.Average(product => (decimal?)product.Price),
                    MinPrice: categoryProducts.Min(product => (decimal?)product.Price),
                    MaxPrice: categoryProducts.Max(product => (decimal?)product.Price)))
            .OrderBy(categoryReport => categoryReport.CategoryName, StringComparer.CurrentCulture)
            .ToList();
    }

    /// <summary>Агрегирует позиции заказов по товару и ранжирует товары по выручке.</summary>
    private static List<ProductSalesReport> BuildSalesReports(
        IEnumerable<Product> products,
        IEnumerable<Order> orders)
    {
        // Select вернул бы коллекцию позиций для каждого заказа. SelectMany даёт плоский набор
        // строк, который можно соединить с товарами по ProductId.
        var orderLines = orders.SelectMany(
            order => order.Items,
            (order, item) => new
            {
                OrderId = order.Id,
                item.ProductId,
                item.Quantity,
                // В выручку входит фактическая цена строки заказа.
                LineTotal = item.Quantity * item.UnitPrice
            });

        // В рейтинг входят товары, которым нашлась хотя бы одна строка заказа при Join.
        // Один товар может занимать несколько строк в заказе, поэтому считаем уникальные OrderId.
        return orderLines
            .Join(
                products,
                line => line.ProductId,
                product => product.Id,
                (line, product) => new { product.Id, product.Name, line.OrderId, line.Quantity, line.LineTotal })
            .GroupBy(sale => new { sale.Id, sale.Name })
            .Select(group => new ProductSalesReport(
                ProductId: group.Key.Id,
                ProductName: group.Key.Name,
                TotalQuantity: group.Sum(sale => sale.Quantity),
                OrdersCount: group.Select(sale => sale.OrderId).Distinct().Count(),
                Revenue: group.Sum(sale => sale.LineTotal)))
            .OrderByDescending(sale => sale.Revenue)
            .ThenByDescending(sale => sale.TotalQuantity)
            .ThenBy(sale => sale.ProductName, StringComparer.CurrentCulture)
            .ThenBy(sale => sale.ProductId)
            .Take(TopSellingProductCount)
            .ToList();
    }
}
