namespace BookingSystem;

public sealed class BookingService
{
    private readonly IEventRepository _eventRepository;
    private readonly IBookingRepository _bookingRepository;
    private readonly IPaymentService _paymentService;
    private readonly IClock _clock;
    private readonly IBookingIdGenerator _idGenerator;

    public BookingService(
        IEventRepository eventRepository,
        IBookingRepository bookingRepository,
        IPaymentService paymentService,
        IClock clock,
        IBookingIdGenerator idGenerator)
    {
        _eventRepository = eventRepository;
        _bookingRepository = bookingRepository;
        _paymentService = paymentService;
        _clock = clock;
        _idGenerator = idGenerator;
    }

    public Booking CreateBooking(BookingRequest request)
    {
        ValidateRequest(request);

        if (!_eventRepository.Exists(request.EventId))
        {
            throw new InvalidOperationException("Мероприятие не найдено.");
        }

        if (_eventRepository.GetAvailableSeats(request.EventId) < request.SeatsCount)
        {
            throw new InvalidOperationException("Недостаточно свободных мест.");
        }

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

    private static void ValidateRequest(BookingRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.EventId, nameof(request.EventId));

        if (string.IsNullOrWhiteSpace(request.CustomerEmail) || !request.CustomerEmail.Contains('@'))
        {
            throw new ArgumentException("Введите email, содержащий @.", nameof(request.CustomerEmail));
        }

        ArgumentOutOfRangeException.ThrowIfLessThan(request.SeatsCount, 1, nameof(request.SeatsCount));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(request.SeatsCount, 10, nameof(request.SeatsCount));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(request.PricePerSeat, nameof(request.PricePerSeat));
    }
}
