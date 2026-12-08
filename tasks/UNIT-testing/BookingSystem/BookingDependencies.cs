namespace BookingSystem;

/// <summary>Управляет доступностью мест на мероприятиях.</summary>
public interface IEventRepository
{
    /// <summary>Проверяет, зарегистрировано ли мероприятие.</summary>
    bool Exists(int eventId);

    /// <summary>Возвращает количество свободных мест для существующего мероприятия.</summary>
    int GetAvailableSeats(int eventId);

    /// <summary>Резервирует заданное количество мест.</summary>
    /// <remarks>При параллельном бронировании проверка остатка и его уменьшение должны быть атомарными.</remarks>
    void ReserveSeats(int eventId, int seatsCount);

    /// <summary>Возвращает места после отмены резерва.</summary>
    void ReleaseSeats(int eventId, int seatsCount);
}

/// <summary>Хранит результаты бронирования.</summary>
public interface IBookingRepository
{
    /// <summary>Сохраняет бронирование со статусом, полученным после попытки оплаты.</summary>
    void Save(Booking booking);
}

/// <summary>Выполняет списание оплаты за бронирование.</summary>
public interface IPaymentService
{
    /// <summary>
    /// Пытается списать указанную сумму.
    /// </summary>
    /// <param name="customerEmail">Адрес плательщика.</param>
    /// <param name="amount">Полная стоимость бронирования.</param>
    /// <returns><see langword="true"/> при успешной оплате, <see langword="false"/> при отказе.</returns>
    bool Charge(string customerEmail, decimal amount);
}

/// <summary>Предоставляет время для отметок о создании бронирований.</summary>
public interface IClock
{
    /// <summary>Текущий момент времени в UTC.</summary>
    DateTimeOffset UtcNow { get; }
}

/// <summary>Предоставляет идентификаторы для новых бронирований.</summary>
public interface IBookingIdGenerator
{
    /// <summary>Создаёт идентификатор нового бронирования.</summary>
    Guid Create();
}
