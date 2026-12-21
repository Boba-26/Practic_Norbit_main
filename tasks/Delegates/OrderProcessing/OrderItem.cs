namespace Norbit.Practice.Orders;

/// <summary>Describes a line in an order.</summary>
public sealed class OrderItem
{
    /// <summary>Creates an order item.</summary>
    public OrderItem(string name, decimal price, int quantity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);

        Name = name;
        Price = price;
        Quantity = quantity;
    }

    /// <summary>Gets the product name.</summary>
    public string Name { get; }

    /// <summary>Gets the original unit price.</summary>
    public decimal Price { get; }

    /// <summary>Gets the number of units.</summary>
    public int Quantity { get; }
}
