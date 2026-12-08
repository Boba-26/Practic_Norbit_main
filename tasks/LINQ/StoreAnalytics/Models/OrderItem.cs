namespace StoreAnalytics.Models;

/// <summary>Строка заказа с количеством и фактической ценой за единицу.</summary>
public sealed record OrderItem(
    int ProductId,
    int Quantity,
    decimal UnitPrice);
