using System.Globalization;
using System.Numerics;
using Microsoft.EntityFrameworkCore;

namespace TimeTracker.Api.Data;

/// <summary>Суммирует длительности без округления на границах дневной нормы и лимита.</summary>
internal static class HourTotals
{
    private const int Precision = 28;
    private static readonly BigInteger[] Powers = Enumerable.Range(0, Precision + 1)
        .Select(exponent => BigInteger.Pow(10, exponent)).ToArray();

    public static async Task<BigInteger> SumAsync(IQueryable<TimeEntry> entries, CancellationToken ct)
    {
        var total = BigInteger.Zero;
        // SQLite не суммирует TEXT как decimal. Читаем только колонку часов потоком.
        await foreach (var hours in entries.Select(entry => entry.Hours).AsAsyncEnumerable().WithCancellation(ct))
        {
            total += ToUnits(hours);
        }

        return total;
    }

    public static BigInteger ToUnits(decimal hours)
    {
        Span<int> parts = stackalloc int[4];
        decimal.GetBits(hours, parts);
        var magnitude = ((BigInteger)(uint)parts[2] << 64)
            | ((BigInteger)(uint)parts[1] << 32)
            | (uint)parts[0];
        var scale = (parts[3] >> 16) & 0xFF;
        return magnitude * Powers[Precision - scale];
    }

    public static decimal ToDecimal(BigInteger units)
    {
        var whole = BigInteger.DivRem(units, Powers[Precision], out var fractional);
        var digits = fractional.ToString("D28", CultureInfo.InvariantCulture).TrimEnd('0');
        var value = digits.Length == 0 ? whole.ToString(CultureInfo.InvariantCulture)
            : FormattableString.Invariant($"{whole}.{digits}");
        return decimal.Parse(value, CultureInfo.InvariantCulture);
    }
}
