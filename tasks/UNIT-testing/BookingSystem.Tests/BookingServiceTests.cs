using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BookingSystem.Tests;

/// <summary>Проверяет результат бронирования и действия сервиса при оплате и ошибках.</summary>
[TestClass]
public sealed class BookingServiceTests
{
    private static readonly Guid BookingId = new("27f7b664-4ab7-4124-b09e-fb82e7b40e78");
    private static readonly DateTimeOffset CreatedAt = new(2025, 6, 12, 9, 30, 0, TimeSpan.Zero);

    private FakeEventRepository _events = null!;
    private FakeBookingRepository _bookings = null!;
    private FakePaymentService _payments = null!;
    private FakeClock _clock = null!;
    private FakeBookingIdGenerator _ids = null!;
    private BookingService _service = null!;
    private BookingRequest _request = null!;

    /// <summary>Создаёт изолированное окружение с фиксированными временем и идентификатором перед каждым тестом.</summary>
    [TestInitialize]
    public void SetUp()
    {
        _events = new FakeEventRepository();
        _bookings = new FakeBookingRepository();
        _payments = new FakePaymentService();
        _clock = new FakeClock(CreatedAt);
        _ids = new FakeBookingIdGenerator(BookingId);
        _service = new BookingService(_events, _bookings, _payments, _clock, _ids);
        _request = new BookingRequest(42, "customer@example.com", 3, 250.50m);
    }

    [TestMethod]
    public void CreateBooking_PaymentSucceeds_ConfirmsAndSavesBooking()
    {
        // Arrange
        // Резервируем весь остаток и проверяем граничный случай равенства.
        _events.AvailableSeats = 3;

        // Act
        Booking booking = _service.CreateBooking(_request);

        // Assert
        var expected = new Booking(
            BookingId, 42, "customer@example.com", 3, 751.50m, CreatedAt, BookingStatus.Confirmed);

        Assert.AreEqual(expected, booking);
        Assert.AreEqual(0, _events.AvailableSeats);
        Assert.AreEqual(1, _events.ReserveSeatsCalls);
        Assert.AreEqual(0, _events.ReleaseSeatsCalls);
        Assert.AreEqual(("ReserveSeats", 42, 3), _events.SeatChanges.Single());
        Assert.AreEqual(1, _payments.ChargeCalls);
        Assert.AreEqual(751.50m, _payments.ChargedAmount);
        Assert.AreEqual(_request.CustomerEmail, _payments.ChargedEmail);
        Assert.AreEqual(booking, _bookings.SavedBookings.Single());
    }

    [TestMethod]
    public void CreateBooking_PaymentFails_ReleasesSeatsAndSavesFailedBooking()
    {
        // Arrange
        _payments.Result = false;

        // Act
        Booking booking = _service.CreateBooking(_request);

        // Assert
        Assert.AreEqual(BookingStatus.PaymentFailed, booking.Status);
        Assert.AreEqual(booking, _bookings.SavedBookings.Single());
        Assert.AreEqual(1, _payments.ChargeCalls);
        AssertSeatsReleased();
    }

    [TestMethod]
    public void CreateBooking_PaymentThrows_ReleasesSeatsAndRethrows()
    {
        // Arrange
        var paymentError = new InvalidOperationException("Ошибка платёжного сервиса.");
        _payments.ChargeException = paymentError;

        // Act
        var error = Assert.ThrowsException<InvalidOperationException>(
            () => _service.CreateBooking(_request));

        // Assert
        // Проверяем передачу того же экземпляра исключения вызывающему коду.
        Assert.AreSame(paymentError, error);
        Assert.AreEqual(1, _payments.ChargeCalls);
        Assert.AreEqual(0, _bookings.SavedBookings.Count);
        AssertSeatsReleased();
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    [DataRow(11)]
    [DataRow(100)]
    public void CreateBooking_InvalidSeatsCount_RejectsRequestBeforeCallingDependencies(int seatsCount)
    {
        // Arrange
        BookingRequest request = _request with { SeatsCount = seatsCount };

        // Act
        var error = Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => _service.CreateBooking(request));

        // Assert
        Assert.AreEqual(nameof(BookingRequest.SeatsCount), error.ParamName);
        AssertNoDependenciesCalled();
    }

    [TestMethod]
    public void CreateBooking_NullRequest_ThrowsArgumentNullException()
    {
        // Act
        var error = Assert.ThrowsException<ArgumentNullException>(() => _service.CreateBooking(null!));

        // Assert
        Assert.AreEqual("request", error.ParamName);
        AssertNoDependenciesCalled();
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public void CreateBooking_InvalidEventId_RejectsRequestBeforeCallingDependencies(int eventId)
    {
        // Arrange
        BookingRequest request = _request with { EventId = eventId };

        // Act
        var error = Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => _service.CreateBooking(request));

        // Assert
        Assert.AreEqual(nameof(BookingRequest.EventId), error.ParamName);
        AssertNoDependenciesCalled();
    }

    [DataTestMethod]
    [DataRow(null)]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("customer.example.com")]
    [DataRow("@")]
    [DataRow("customer@")]
    [DataRow("Customer <customer@example.com>")]
    public void CreateBooking_InvalidEmail_RejectsRequestBeforeCallingDependencies(string? email)
    {
        // Arrange
        BookingRequest request = _request with { CustomerEmail = email! };

        // Act
        var error = Assert.ThrowsException<ArgumentException>(() => _service.CreateBooking(request));

        // Assert
        Assert.AreEqual(nameof(BookingRequest.CustomerEmail), error.ParamName);
        AssertNoDependenciesCalled();
    }

    [DataTestMethod]
    [DataRow(0)]
    [DataRow(-1)]
    public void CreateBooking_InvalidPrice_RejectsRequestBeforeCallingDependencies(int price)
    {
        // Arrange
        BookingRequest request = _request with { PricePerSeat = price };

        // Act
        var error = Assert.ThrowsException<ArgumentOutOfRangeException>(
            () => _service.CreateBooking(request));

        // Assert
        Assert.AreEqual(nameof(BookingRequest.PricePerSeat), error.ParamName);
        AssertNoDependenciesCalled();
    }

    [TestMethod]
    public void CreateBooking_EventDoesNotExist_StopsBeforeCheckingSeats()
    {
        // Arrange
        _events.EventExists = false;

        // Act
        Assert.ThrowsException<InvalidOperationException>(() => _service.CreateBooking(_request));

        // Assert
        Assert.AreEqual(1, _events.ExistsCalls);
        Assert.AreEqual(0, _events.GetAvailableSeatsCalls);
        AssertNoBookingActions();
    }

    [TestMethod]
    public void CreateBooking_NotEnoughSeats_StopsBeforeReservation()
    {
        // Arrange
        _events.AvailableSeats = 2;

        // Act
        Assert.ThrowsException<InvalidOperationException>(() => _service.CreateBooking(_request));

        // Assert
        Assert.AreEqual(1, _events.ExistsCalls);
        Assert.AreEqual(1, _events.GetAvailableSeatsCalls);
        AssertNoBookingActions();
    }

    [DataTestMethod]
    [DataRow(1, 100, 100)]
    [DataRow(2, 500, 1000)]
    [DataRow(3, 1250, 3750)]
    [DataRow(10, 100, 1000)]
    public void CreateBooking_ValidQuantityAndPrice_CalculatesTotal(
        int seatsCount, int pricePerSeat, int expectedTotal)
    {
        // Arrange
        BookingRequest request = _request with { SeatsCount = seatsCount, PricePerSeat = pricePerSeat };

        // Act
        Booking booking = _service.CreateBooking(request);

        // Assert
        Assert.AreEqual((decimal)expectedTotal, booking.TotalAmount);
    }

    /// <summary>Проверяет остаток, порядок вызовов и возврат именно тех мест, которые занял резерв.</summary>
    private void AssertSeatsReleased()
    {
        Assert.AreEqual(1, _events.ReserveSeatsCalls);
        Assert.AreEqual(1, _events.ReleaseSeatsCalls);
        Assert.AreEqual(10, _events.AvailableSeats);
        CollectionAssert.AreEqual(
            new[] { ("ReserveSeats", 42, 3), ("ReleaseSeats", 42, 3) },
            _events.SeatChanges);
    }

    /// <summary>Проверяет, что ошибочная заявка отклонена до обращения к зависимостям.</summary>
    private void AssertNoDependenciesCalled()
    {
        Assert.AreEqual(0, _events.ExistsCalls);
        Assert.AreEqual(0, _events.GetAvailableSeatsCalls);
        AssertNoBookingActions();
    }

    /// <summary>Проверяет отсутствие резервирования, списания и создания записи при раннем выходе.</summary>
    private void AssertNoBookingActions()
    {
        Assert.AreEqual(0, _events.ReserveSeatsCalls);
        Assert.AreEqual(0, _events.ReleaseSeatsCalls);
        Assert.AreEqual(0, _payments.ChargeCalls);
        Assert.AreEqual(0, _bookings.SavedBookings.Count);
        Assert.AreEqual(0, _ids.CreateCalls);
        Assert.AreEqual(0, _clock.ReadCount);
    }
}
