namespace BookingSystem.Tests;

/// <summary>Моделирует остаток мест и записывает порядок изменений резерва.</summary>
internal sealed class FakeEventRepository : IEventRepository
{
    public bool EventExists { get; set; } = true;
    public int AvailableSeats { get; set; } = 10;
    public int ExistsCalls { get; private set; }
    public int GetAvailableSeatsCalls { get; private set; }
    public int ReserveSeatsCalls { get; private set; }
    public int ReleaseSeatsCalls { get; private set; }
    public List<(string Method, int EventId, int SeatsCount)> SeatChanges { get; } = new();

    public bool Exists(int eventId)
    {
        ExistsCalls++;
        return EventExists;
    }

    public int GetAvailableSeats(int eventId)
    {
        GetAvailableSeatsCalls++;
        return AvailableSeats;
    }

    public void ReserveSeats(int eventId, int seatsCount)
    {
        ReserveSeatsCalls++;
        SeatChanges.Add((nameof(ReserveSeats), eventId, seatsCount));
        AvailableSeats -= seatsCount;
    }

    public void ReleaseSeats(int eventId, int seatsCount)
    {
        ReleaseSeatsCalls++;
        SeatChanges.Add((nameof(ReleaseSeats), eventId, seatsCount));
        AvailableSeats += seatsCount;
    }
}

/// <summary>Хранит сохранённые результаты в памяти для проверок тестов.</summary>
internal sealed class FakeBookingRepository : IBookingRepository
{
    public List<Booking> SavedBookings { get; } = new();

    public void Save(Booking booking) => SavedBookings.Add(booking);
}

/// <summary>Возвращает заданный исход оплаты и запоминает параметры вызова.</summary>
internal sealed class FakePaymentService : IPaymentService
{
    public bool Result { get; set; } = true;
    public Exception? ChargeException { get; set; }
    public int ChargeCalls { get; private set; }
    public decimal? ChargedAmount { get; private set; }
    public string? ChargedEmail { get; private set; }

    public bool Charge(string customerEmail, decimal amount)
    {
        ChargeCalls++;
        ChargedAmount = amount;
        ChargedEmail = customerEmail;

        if (ChargeException is not null)
        {
            throw ChargeException;
        }

        return Result;
    }
}

/// <summary>Возвращает фиксированное время и считает обращения к часам.</summary>
internal sealed class FakeClock(DateTimeOffset utcNow) : IClock
{
    public int ReadCount { get; private set; }

    public DateTimeOffset UtcNow
    {
        get
        {
            ReadCount++;
            return utcNow;
        }
    }
}

/// <summary>Возвращает фиксированный идентификатор и считает запросы на его создание.</summary>
internal sealed class FakeBookingIdGenerator(Guid id) : IBookingIdGenerator
{
    public int CreateCalls { get; private set; }

    public Guid Create()
    {
        CreateCalls++;
        return id;
    }
}
