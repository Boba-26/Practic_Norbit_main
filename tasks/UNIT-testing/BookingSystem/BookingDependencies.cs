namespace BookingSystem;

public interface IEventRepository
{
    bool Exists(int eventId);
    int GetAvailableSeats(int eventId);
    void ReserveSeats(int eventId, int seatsCount);
    void ReleaseSeats(int eventId, int seatsCount);
}

public interface IBookingRepository
{
    void Save(Booking booking);
}

public interface IPaymentService
{
    bool Charge(string customerEmail, decimal amount);
}

public interface IClock
{
    DateTimeOffset UtcNow { get; }
}

public interface IBookingIdGenerator
{
    Guid Create();
}
