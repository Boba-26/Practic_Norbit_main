using System.Globalization;
using System.Text;

namespace Norbit.Practice.CompoundInterest;

/// <summary>Builds a yearly compound interest report.</summary>
public static class DepositReport
{
    /// <summary>Returns the balance for each year.</summary>
    /// <param name="initialDeposit">Initial balance.</param>
    /// <param name="years">Number of years to report.</param>
    /// <param name="interestRate">Yearly percentage.</param>
    /// <returns>Balances with two decimal places.</returns>
    public static string Calculate(
        decimal initialDeposit, int years, decimal interestRate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            initialDeposit);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(years);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(
            interestRate);

        var report = new StringBuilder();
        var balance = initialDeposit;
        var annualMultiplier = 1m + (interestRate / 100m);

        for (var index = 0; index < years; index++)
        {
            balance *= annualMultiplier;

            if (index > 0)
            {
                report.AppendLine();
            }

            var rounded = decimal.Round(
                balance, 2, MidpointRounding.AwayFromZero);
            report.Append(
                CultureInfo.InvariantCulture,
                $"Год {index + 1}: {rounded:F2} руб.");
        }

        return report.ToString();
    }
}
