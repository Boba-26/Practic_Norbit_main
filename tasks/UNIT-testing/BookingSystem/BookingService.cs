using System.Net.Mail;

namespace BookingSystem;

/// <summary>Управляет резервированием мест, оплатой и сохранением результата бронирования.</summary>
public sealed class BookingService
{
    private readonly IEventRepository _eventRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly IPaymentService _paymentService;
    private readonly IClock _clock;
    private readonly IBookingIdGenerator _idGenerator;

    /// <summary>Создаёт сервис с явно заданными зависимостями.</summary>
    /// <param name="eventRepository">Источник сведений о мероприятиях и свободных местах.</param>
    /// <param name="bookingRepository">Хранилище результатов бронирования.</param>
    /// <param name="paymentService">Сервис списания оплаты.</param>
    /// <param name="clock">Источник времени создания бронирования.</param>
    /// <param name="idGenerator">Генератор идентификаторов бронирования.</param>
    /// <exception cref="ArgumentNullException">Одна из зависимостей равна <see langword="null"/>.</exception>
    public BookingService(
        IEventRepository eventRepository,
        IBookingRepository bookingRepository,
        IPaymentService paymentService,
        IClock clock,
        IBookingIdGenerator idGenerator)
    {
        _eventRepository = eventRepository ?? throw new ArgumentNullException(nameof(eventRepository));
        _bookingRepository = bookingRepository ?? throw new ArgumentNullException(nameof(bookingRepository));
        _paymentService = paymentService ?? throw new ArgumentNullException(nameof(paymentService));
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        _idGenerator = idGenerator ?? throw new ArgumentNullException(nameof(idGenerator));
    }

    /// <summary>Резервирует места, пытается списать оплату и сохраняет результат.</summary>
    /// <param name="request">Заявка на бронирование от 1 до 10 мест.</param>
    /// <returns>Сохранённое бронирование со статусом подтверждения или отказа оплаты.</returns>
    /// <remarks>
    /// При отказе оплаты резерв снимается до сохранения результата. При исключении платёжного
    /// сервиса резерв снимается, а исключение передаётся вызывающему коду.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Заявка равна <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">Адрес электронной почты имеет недопустимый формат.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Некорректный ID, количество мест или цена.</exception>
    /// <exception cref="InvalidOperationException">Мероприятие отсутствует или свободных мест недостаточно.</exception>
    /// <exception cref="OverflowException">Итоговая стоимость превышает диапазон <see cref="decimal"/>.</exception>
    public Booking CreateBooking(BookingRequest request)
    {
        ValidateRequest(request);

        if (!_eventRepository.Exists(request.EventId))
        {
            throw new InvalidOperationException("Мероприятие не найдено.");
        }

        // Предварительная проверка отклоняет заявку до подготовки бронирования.
        // При параллельной работе достаточный остаток должен проверять и сам ReserveSeats.
        if (_eventRepository.GetAvailableSeats(request.EventId) < request.SeatsCount)
        {
            throw new InvalidOperationException("Недостаточно свободных мест.");
        }

        // Рассчитываем сумму и получаем метаданные до изменения остатка.
        decimal totalAmount = request.SeatsCount * request.PricePerSeat;
        Guid id = _idGenerator.Create();
        DateTimeOffset createdAt = _clock.UtcNow;

        _eventRepository.ReserveSeats(request.EventId, request.SeatsCount);

        bool paid;
        try
        {
            paid = _paymentService.Charge(request.CustomerEmail, totalAmount);
        }
        catch
        {
            _eventRepository.ReleaseSeats(request.EventId, request.SeatsCount);
            throw;
        }

        // Фиксируем отказ оплаты после возврата мест в свободный остаток.
        if (!paid)
        {
            _eventRepository.ReleaseSeats(request.EventId, request.SeatsCount);
        }

        var booking = new Booking(
            id,
            request.EventId,
            request.CustomerEmail,
            request.SeatsCount,
            totalAmount,
            createdAt,
            paid ? BookingStatus.Confirmed : BookingStatus.PaymentFailed);

        _bookingRepository.Save(booking);
        return booking;
    }

    /// <summary>Проверяет заявку до обращения к репозиториям, оплате и генераторам.</summary>
    private static void ValidateRequest(BookingRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.EventId, nameof(request.EventId));

        // Парсер допускает адрес с отображаемым именем. Сравнение оставляет только сам адрес.
        if (!MailAddress.TryCreate(request.CustomerEmail, out var address) ||
            !string.Equals(address.Address, request.CustomerEmail, StringComparison.Ordinal))
        {
            throw new ArgumentException("Введите адрес электронной почты без имени получателя.", nameof(request.CustomerEmail));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(request.SeatsCount, 1, nameof(request.SeatsCount));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(request.SeatsCount, 10, nameof(request.SeatsCount));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.PricePerSeat, nameof(request.PricePerSeat));
    }
}
