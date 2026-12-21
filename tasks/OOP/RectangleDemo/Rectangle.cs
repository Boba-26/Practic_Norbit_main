namespace Norbit.Practice.Geometry;

/// <summary>Represents an axis-aligned rectangle.</summary>
public sealed class Rectangle
{
    /// <summary>Creates a rectangle.</summary>
    public Rectangle(
        decimal x, decimal y, decimal width, decimal height)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(x);
        ArgumentOutOfRangeException.ThrowIfNegative(y);
        ArgumentOutOfRangeException.ThrowIfNegative(width);
        ArgumentOutOfRangeException.ThrowIfNegative(height);

        X = x;
        Y = y;
        Width = width;
        Height = height;
        Perimeter = 2m * (width + height);
        Area = width * height;
    }

    /// <summary>Gets the horizontal coordinate.</summary>
    public decimal X { get; }

    /// <summary>Gets the vertical coordinate.</summary>
    public decimal Y { get; }

    /// <summary>Gets the width.</summary>
    public decimal Width { get; }

    /// <summary>Gets the height.</summary>
    public decimal Height { get; }

    /// <summary>Gets the perimeter.</summary>
    public decimal Perimeter { get; }

    /// <summary>Gets the area.</summary>
    public decimal Area { get; }
}
