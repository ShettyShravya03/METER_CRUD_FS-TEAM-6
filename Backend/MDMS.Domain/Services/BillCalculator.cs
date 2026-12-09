namespace MDMS.Domain.Services;

public record BillCalculation(
    decimal OpeningReading,
    decimal ClosingReading,
    decimal Consumption,
    decimal TariffPerUnit,
    decimal Amount);

// Pure, deterministic fixed-tariff calculation. No database, no clock, no I/O:
// the same readings and tariff always produce the same bill amount.
public static class BillCalculator
{
    public static BillCalculation Calculate(
        decimal openingReading,
        decimal closingReading,
        decimal tariffPerUnit)
    {
        if (tariffPerUnit < 0)
            throw new ArgumentOutOfRangeException(
                nameof(tariffPerUnit), "Tariff cannot be negative.");

        if (closingReading < openingReading)
            throw new ArgumentException(
                "Closing reading cannot be lower than the opening reading.");

        var consumption = Math.Round(
            closingReading - openingReading,
            2, MidpointRounding.AwayFromZero);

        var amount = Math.Round(
            consumption * tariffPerUnit,
            2, MidpointRounding.AwayFromZero);

        return new BillCalculation(
            openingReading, closingReading,
            consumption, tariffPerUnit, amount);
    }
}
