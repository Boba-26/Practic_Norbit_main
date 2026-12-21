using Norbit.Practice.Orders;

OrderItem[] items =
[
    new("Клавиатура", 1000m, 2),
    new("Кабель", 50m, 1),
    new("Мышь", 500m, 1)
];

const decimal MinimumPrice = 100m;
var discount = 0.1m;
var tax = 0.2m;

Predicate<OrderItem> isEligible = item =>
    item.Price >= MinimumPrice;
Func<decimal, decimal> applyDiscount = price =>
    price * (1m - discount);
Func<decimal, decimal> applyTax = price => price * (1m + tax);
Func<decimal, decimal> transformPrice = price =>
    decimal.Round(applyTax(applyDiscount(price)), 2);
ItemTotalCalculator calculateItemTotal =
    static (item, unitPrice) => item.Quantity * unitPrice;

var journal = new List<string>();
Action<string> log = Console.WriteLine;
log += journal.Add;

var processor = new OrderProcessor();
processor.OrderProcessed += PrintTotal;
processor.OrderProcessed += SimulateNotificationFailure;
EventHandler<OrderProcessedEventArgs> printCount = static
    (_, result) =>
    {
        var itemCount = result.ProcessedItemsCount;
        Console.WriteLine($"Позиций: {itemCount}.");
    };
processor.OrderProcessed += printCount;

decimal total = processor.Process(
    1, items, isEligible, transformPrice, calculateItemTotal,
    log);

processor.OrderProcessed -= SimulateNotificationFailure;
processor.OrderProcessed -= printCount;
processor.Process(
    2, items, isEligible, transformPrice, calculateItemTotal,
    log);

Console.WriteLine($"Возвращённая сумма заказа №1: {total:F2}.");
Console.WriteLine($"Записей в журнале: {journal.Count}.");

static void PrintTotal(
    object? sender, OrderProcessedEventArgs args)
{
    Console.WriteLine($"Заказ №{args.OrderId} принят.");
}

static void SimulateNotificationFailure(
    object? sender, OrderProcessedEventArgs args)
{
    throw new InvalidOperationException(
        "Сервис уведомлений занят.");
}
