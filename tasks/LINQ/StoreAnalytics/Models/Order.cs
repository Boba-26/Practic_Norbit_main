namespace StoreAnalytics.Models;

/// <summary>Оформленный заказ с позициями по ценам на момент покупки.</summary>
public sealed record Order(
    int Id,
    int CustomerId,
    DateTime CreatedAt,
    IReadOnlyList<OrderItem> Items);
