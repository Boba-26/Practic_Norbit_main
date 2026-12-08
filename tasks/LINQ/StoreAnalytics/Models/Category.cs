namespace StoreAnalytics.Models;

/// <summary>Категория каталога. В отчёт по остаткам входят и категории без товаров.</summary>
/// <param name="Id">Уникальный ключ категории в справочнике.</param>
/// <param name="Name">Название для каталога и отчёта об остатках.</param>
public sealed record Category(
    int Id,
    string Name);
