namespace E_Recharge.Helpers;

/// <summary>Wallet thresholds, transaction labels and the monthly tiered tariff calculation.</summary>
public static class WalletHelper
{
    public const decimal WarningThreshold = 50m;
    public const decimal DisconnectionThreshold = 0m;

    public const string StatusNormal = "Normal";
    public const string StatusWarning = "Warning";
    public const string StatusDisconnection = "Disconnection";

    public const string TypeTopUp = "TopUp";
    public const string TypeCharge = "Charge";

    public const string SourceOnline = "Online";
    public const string SourceCash = "Cash";
    public const string SourceMeterReading = "MeterReading";

    /// <summary>Balance below ₹50 = Warning; at ₹0 or below = Disconnection.</summary>
    public static string GetBalanceStatus(decimal balance)
        => balance <= DisconnectionThreshold ? StatusDisconnection
         : balance < WarningThreshold ? StatusWarning
         : StatusNormal;

    /// <summary>
    /// Charges units consumed at the tiered tariff, using the customer's cumulative units for the
    /// calendar month so the tiers reset each month:
    /// first 100 units @ ₹3, units 101-300 @ ₹5, above 300 @ ₹7.
    /// </summary>
    public static decimal CalculateCharge(decimal monthlyUnitsBefore, decimal unitsConsumed)
    {
        if (unitsConsumed <= 0) return 0m;

        decimal charge = CalculateTieredCharge(monthlyUnitsBefore + unitsConsumed)
                       - CalculateTieredCharge(monthlyUnitsBefore);
        return decimal.Round(charge, 2, MidpointRounding.AwayFromZero);
    }

    private static decimal CalculateTieredCharge(decimal units)
    {
        if (units <= 0) return 0m;

        decimal charge = 0m;

        decimal firstTierUnits = Math.Min(units, 100m);
        charge += firstTierUnits * 3m;

        if (units > 100m)
        {
            decimal secondTierUnits = Math.Min(units, 300m) - 100m;
            charge += secondTierUnits * 5m;
        }

        if (units > 300m)
            charge += (units - 300m) * 7m;

        return charge;
    }
}
