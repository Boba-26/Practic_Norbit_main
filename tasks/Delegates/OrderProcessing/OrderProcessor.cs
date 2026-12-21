using System.Diagnostics;

namespace Norbit.Practice.Orders;

/// <summary>Filters, prices and processes order items.</summary>
public sealed class OrderProcessor
{
    /// <summary>Occurs after order processing.</summary>
    public event EventHandler<OrderProcessedEventArgs>?
        OrderProcessed;

    /// <summary>Processes an order.</summary>
    /// <param name="orderId">The positive order ID.</param>
    /// <param name="items">The lines to process.</param>
    /// <param name="shouldProcess">Filters lines.</param>
    /// <param name="transformPrice">Changes the price.</param>
    /// <param name="calculateItemTotal">Prices a line.</param>
    /// <param name="log">Logs progress.</param>
    /// <returns>The sum of included order lines.</returns>
    public decimal Process(
        int orderId,
        IEnumerable<OrderItem> items,
        Predicate<OrderItem> shouldProcess,
        Func<decimal, decimal> transformPrice,
        ItemTotalCalculator calculateItemTotal,
        Action<string>? log = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            orderId);
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(shouldProcess);
        ArgumentNullException.ThrowIfNull(transformPrice);
        ArgumentNullException.ThrowIfNull(calculateItemTotal);

        var total = 0m;
        var processedItemsCount = 0;
        log?.Invoke($"Начата обработка заказа №{orderId}.");

        foreach (var item in items)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentOutOfRangeException.ThrowIfNegative(
                item.Price);
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
                item.Quantity);

            if (!shouldProcess(item))
            {
                log?.Invoke($"Пропущено: {item.Name}.");
                continue;
            }

            var unitPrice = transformPrice(item.Price);
            var priceChange =
                $"{item.Price:F2} → {unitPrice:F2}";
            log?.Invoke($"{item.Name}: {priceChange}.");

            var itemTotal = calculateItemTotal(item, unitPrice);
            total += itemTotal;
            processedItemsCount++;
            log?.Invoke(
                $"{item.Name}: стоимость {itemTotal:F2}.");
        }

        log?.Invoke(
            $"Заказ №{orderId} обработан. Итог: {total:F2}.");
        var eventArgs = new OrderProcessedEventArgs(
            orderId, total, processedItemsCount,
            DateTimeOffset.UtcNow);
        OnOrderProcessed(eventArgs, log);
        return total;
    }

    private void OnOrderProcessed(
        OrderProcessedEventArgs eventArgs, Action<string>? log)
    {
        var subscribers = OrderProcessed;
        if (subscribers is null)
        {
            return;
        }

        foreach (EventHandler<OrderProcessedEventArgs> subscriber
            in subscribers.GetInvocationList())
        {
            try
            {
                subscriber(this, eventArgs);
            }
            catch (Exception exception) when (
                exception is not OutOfMemoryException and
                    not AccessViolationException)
            {
                var handlerName = subscriber.Method.Name;
                var error = exception.Message;
                var message =
                    $"Подписчик {handlerName}: {error}";

                if (log is null)
                {
                    Trace.TraceError(message);
                }
                else
                {
                    log(message);
                }
            }
        }
    }
}
