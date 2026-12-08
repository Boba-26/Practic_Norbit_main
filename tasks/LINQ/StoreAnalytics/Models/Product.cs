namespace StoreAnalytics.Models;

/// <summary>Товар с текущей ценой, складским остатком и необязательной привязкой к поставщику.</summary>
public sealed record Product(
    int Id,
    string Name,
    int CategoryId,
    int? SupplierId,
    decimal Price,
    int StockQuantity,
    bool IsActive,
    DateTime CreatedAt);
