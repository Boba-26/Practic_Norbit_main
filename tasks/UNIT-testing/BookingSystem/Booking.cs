namespace BookingSystem;

/// <summary>Исход попытки оплаты, сохранённый вместе с бронированием.</summary>
public enum BookingStatus
{
    /// <summary>Оплата принята, места остаются зарезервированными.</summary>
    Confirmed,
    /// <summary>В оплате отказано, резерв снят.</summary>
    PaymentFailed
}

/// <summary>Данные для создания бронирования.</summary>
/// <param name="EventId">Идентификатор мероприятия.</param>
/// <param name="CustomerEmail">Адрес электронной почты клиента.</param>
/// <param name="SeatsCount">Количество запрашиваемых мест, от 1 до 10.</param>
/// <param name="PricePerSeat">Цена одного места, строго больше нуля.</param>
public sealed record BookingRequest(
    int EventId,
    string CustomerEmail,
    int SeatsCount,
    decimal PricePerSeat);

/// <summary>Сохранённый результат попытки бронирования.</summary>
/// <param name="Id">Идентификатор бронирования.</param>
/// <param name="EventId">Идентификатор мероприятия.</param>
/// <param name="CustomerEmail">Адрес электронной почты клиента.</param>
/// <param name="SeatsCount">Количество запрошенных мест.</param>
/// <param name="TotalAmount">Полная стоимость запрошенных мест.</param>
/// <param name="CreatedAt">Время создания бронирования в UTC.</param>
/// <param name="Status">Исход попытки оплаты.</param>
public sealed record Booking(
    Guid Id,
    int EventId,
    string CustomerEmail,
    int SeatsCount,
    decimal TotalAmount,
    DateTimeOffset CreatedAt,
    BookingStatus Status);
