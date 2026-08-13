using CarWheel2000.Models;

namespace CarWheel2000.Integrations;

public sealed class LegacyShippingDesk
{
    private static readonly Dictionary<string, long> ZoneRates = new()
    {
        ["LOCAL"] = 1299,
        ["PENINSULA"] = 1899,
        ["ISLAND"] = 4999,
        ["INTERNATIONAL"] = 7499
    };

    public ShippingQuote GetQuote(string postcode, int wheelCount)
    {
        Thread.Sleep(180);
        var normalized = (postcode ?? "").Replace(" ", "").ToUpperInvariant();
        var zone = normalized.StartsWith("08") || normalized.StartsWith("28") || normalized.StartsWith("46") ? "LOCAL"
            : normalized.StartsWith("35") || normalized.StartsWith("38") ? "ISLAND"
            : normalized.Length == 5 && normalized.All(char.IsDigit) ? "PENINSULA"
            : "INTERNATIONAL";
        var sets = (int)Math.Ceiling(wheelCount / 4m);
        return new ShippingQuote(zone == "LOCAL" ? "DepotVan" : "IberiaParcel", ZoneRates[zone] * Math.Max(1, sets), zone == "LOCAL" ? 2 : zone == "ISLAND" ? 7 : 4, zone);
    }
}
