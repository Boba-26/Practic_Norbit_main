namespace Norbit.Practice.Orders;

/// <summary>Calculates the total for one order item.</summary>
public delegate decimal ItemTotalCalculator(
    OrderItem item, decimal transformedUnitPrice);
