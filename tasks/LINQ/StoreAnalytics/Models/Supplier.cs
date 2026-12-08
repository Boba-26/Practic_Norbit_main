namespace StoreAnalytics.Models;

/// <summary>Поставщик из справочника магазина.</summary>
public sealed record Supplier(
    int Id,
    string Name,
    decimal Rating);
