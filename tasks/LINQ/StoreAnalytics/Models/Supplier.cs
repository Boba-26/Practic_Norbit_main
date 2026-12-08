namespace StoreAnalytics.Models;

/// <summary>Поставщик из справочника магазина.</summary>
/// <param name="Id">Уникальный ключ поставщика в справочнике.</param>
/// <param name="Name">Название для каталога.</param>
/// <param name="Rating">Оценка поставщика в исходном справочнике.</param>
public sealed record Supplier(
    int Id,
    string Name,
    decimal Rating);
