namespace Norbit.Practice.Orders;

/// <summary>Describes the result of order processing.</summary>
public sealed class OrderProcessedEventArgs : EventArgs
{
    /// <summary>Creates a completion notification.</summary>
    public OrderProcessedEventArgs(
        int orderId,
        decimal total,
        int processedItemsCount,
        DateTimeOffset processedAt)
    {
        OrderId = orderId;
        Total = total;
        ProcessedItemsCount = processedItemsCount;
        ProcessedAt = processedAt;
    }

    /// <summary>Gets the order identifier.</summary>
    public int OrderId { get; }

    /// <summary>Gets the order total.</summary>
    public decimal Total { get; }

    /// <summary>Gets the number of included lines.</summary>
    public int ProcessedItemsCount { get; }

    /// <summary>Gets the processing completion time.</summary>
    public DateTimeOffset ProcessedAt { get; }
}
