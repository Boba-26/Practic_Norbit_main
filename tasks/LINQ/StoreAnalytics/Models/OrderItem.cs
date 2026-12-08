namespace StoreAnalytics.Models;

/// <summary>Строка заказа с количеством и фактической ценой за единицу.</summary>
/// <param name="ProductId">Идентификатор товара из каталога.</param>
/// <param name="Quantity">Проданное количество в строке, строго больше нуля.</param>
/// <param name="UnitPrice">Цена единицы на момент покупки, используемая при расчёте выручки.</param>
public sealed record OrderItem(
    int ProductId,
    int Quantity,
    decimal UnitPrice);
