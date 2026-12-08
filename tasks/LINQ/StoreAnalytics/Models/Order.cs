namespace StoreAnalytics.Models;

/// <summary>Оформленный заказ с позициями по ценам на момент покупки.</summary>
/// <param name="Id">Ключ для подсчёта уникальных заказов.</param>
/// <param name="CustomerId">Идентификатор покупателя.</param>
/// <param name="CreatedAt">Дата оформления.</param>
/// <param name="Items">Строки заказа. Один товар может встречаться в нескольких строках.</param>
public sealed record Order(
    int Id,
    int CustomerId,
    DateTime CreatedAt,
    IReadOnlyList<OrderItem> Items);
