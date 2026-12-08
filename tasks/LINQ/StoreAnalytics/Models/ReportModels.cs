namespace StoreAnalytics.Models;

/// <summary>Строка каталога после подстановки названий категории и поставщика.</summary>
/// <param name="Id">Ключ товара.</param>
/// <param name="Name">Название товара.</param>
/// <param name="CategoryName">Название категории или подпись для отсутствующей категории.</param>
/// <param name="SupplierName">Название поставщика или подпись для отсутствующего поставщика.</param>
/// <param name="Price">Цена без НДС.</param>
/// <param name="PriceWithTax">Цена с НДС, округлённая до копеек.</param>
/// <param name="StockStatus">Текстовая оценка остатка по порогу наличия.</param>
/// <param name="IsActive">Признак активности из исходного товара.</param>
public sealed record ProductCatalogItem(
    int Id,
    string Name,
    string CategoryName,
    string SupplierName,
    decimal Price,
    decimal PriceWithTax,
    string StockStatus,
    bool IsActive);

/// <summary>Сводка по ассортименту, страница каталога и рейтинг по выручке.</summary>
/// <param name="TotalProducts">Число товаров во всём исходном ассортименте.</param>
/// <param name="ActiveProducts">Число активных товаров независимо от наличия.</param>
/// <param name="OutOfStockProducts">Число товаров с нулевым остатком независимо от активности.</param>
/// <param name="TotalStockValue">Стоимость всех запасов по текущим ценам без НДС.</param>
/// <param name="AverageActiveProductPrice">Средняя цена активного товара или <see langword="null"/>, если активных товаров нет.</param>
/// <param name="CatalogPage">Выбранная страница после фильтрации и сортировки.</param>
/// <param name="Categories">Сводка по всем категориям, включая пустые.</param>
/// <param name="TopSellingProducts">До пяти товаров с наибольшей выручкой.</param>
public sealed record StoreAnalyticsReport(
    int TotalProducts,
    int ActiveProducts,
    int OutOfStockProducts,
    decimal TotalStockValue,
    decimal? AverageActiveProductPrice,
    IReadOnlyList<ProductCatalogItem> CatalogPage,
    IReadOnlyList<CategoryStockReport> Categories,
    IReadOnlyList<ProductSalesReport> TopSellingProducts);

/// <summary>Остатки и статистика цен по категории. Для пустой категории показатели цен отсутствуют.</summary>
/// <param name="CategoryName">Название из справочника.</param>
/// <param name="ProductCount">Число всех товаров в категории.</param>
/// <param name="ActiveProductCount">Число товаров с признаком активности.</param>
/// <param name="InStockProductCount">Число товаров с положительным остатком независимо от активности.</param>
/// <param name="TotalStockQuantity">Суммарное количество единиц на складе.</param>
/// <param name="TotalStockValue">Суммарная стоимость остатка по текущим ценам.</param>
/// <param name="AveragePrice">Средняя цена товара или <see langword="null"/> для пустой категории.</param>
/// <param name="MinPrice">Минимальная цена или <see langword="null"/> для пустой категории.</param>
/// <param name="MaxPrice">Максимальная цена или <see langword="null"/> для пустой категории.</param>
public sealed record CategoryStockReport(
    string CategoryName,
    int ProductCount,
    int ActiveProductCount,
    int InStockProductCount,
    int TotalStockQuantity,
    decimal TotalStockValue,
    decimal? AveragePrice,
    decimal? MinPrice,
    decimal? MaxPrice);

/// <summary>Продажи товара. Количество заказов учитывает каждый заказ один раз.</summary>
/// <param name="ProductId">Идентификатор проданного товара.</param>
/// <param name="ProductName">Название из текущего справочника.</param>
/// <param name="TotalQuantity">Сумма количеств по всем строкам заказов.</param>
/// <param name="OrdersCount">Число разных заказов, в которых встречается товар.</param>
/// <param name="Revenue">Сумма продаж по фактическим ценам строк заказа.</param>
public sealed record ProductSalesReport(
    int ProductId,
    string ProductName,
    int TotalQuantity,
    int OrdersCount,
    decimal Revenue);
