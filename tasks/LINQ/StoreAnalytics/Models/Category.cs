namespace StoreAnalytics.Models;

/// <summary>Категория каталога. В отчёт по остаткам входят и категории без товаров.</summary>
public sealed record Category(
    int Id,
    string Name);
