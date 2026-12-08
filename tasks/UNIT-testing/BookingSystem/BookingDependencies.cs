namespace BookingSystem;

/// <summary>Управляет доступностью мест на мероприятиях.</summary>
public interface IEventRepository
{
    /// <summary>Проверяет, зарегистрировано ли мероприятие.</summary>
    /// <param name="eventId">Идентификатор мероприятия из заявки.</param>
    /// <returns><see langword="true"/>, если мероприятие зарегистрировано.</returns>
    bool Exists(int eventId);

    /// <summary>Возвращает количество свободных мест для существующего мероприятия.</summary>
    /// <param name="eventId">Идентификатор существующего мероприятия.</param>
    /// <returns>Число свободных мест на момент чтения.</returns>
    int GetAvailableSeats(int eventId);

    /// <summary>Резервирует заданное количество мест.</summary>
    /// <remarks>При параллельном бронировании проверка остатка и его уменьшение должны быть атомарными.</remarks>
    /// <param name="eventId">Идентификатор мероприятия для резерва.</param>
    /// <param name="seatsCount">Положительное число резервируемых мест.</param>
    void ReserveSeats(int eventId, int seatsCount);

    /// <summary>Возвращает места после отмены резерва.</summary>
    /// <param name="eventId">Идентификатор мероприятия из исходного резерва.</param>
    /// <param name="seatsCount">Число мест, возвращаемых из резерва.</param>
    void ReleaseSeats(int eventId, int seatsCount);
}

/// <summary>Хранит результаты бронирования.</summary>
public interface IBookingRepository
{
    /// <summary>Сохраняет бронирование со статусом, полученным после попытки оплаты.</summary>
    /// <param name="booking">Результат попытки бронирования с итоговым статусом.</param>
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
    /// <returns>Новый идентификатор для записи о бронировании.</returns>
    Guid Create();
}
