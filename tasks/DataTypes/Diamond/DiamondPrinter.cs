namespace Norbit.Practice.Diamond;

/// <summary>Prints the outline of a diamond.</summary>
public static class DiamondPrinter
{
    /// <summary>Writes a diamond with a blank center.</summary>
    /// <param name="size">Positive odd diagonal.</param>
    public static void Print(int size)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        if (size % 2 == 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(size), "Размер должен быть нечётным.");
        }

        if (size == 1)
        {
            Console.WriteLine(' ');
            return;
        }

        var center = size / 2;

        for (var row = 0; row < size; row++)
        {
            var halfWidth = center - Math.Abs(center - row);
            var indent = new string(' ', center - halfWidth);

            if (halfWidth == 0)
            {
                Console.WriteLine($"{indent}X");
            }
            else
            {
                var gapWidth = (2 * halfWidth) - 1;
                var inside = new string(' ', gapWidth);
                Console.WriteLine($"{indent}X{inside}X");
            }
        }
    }
}
