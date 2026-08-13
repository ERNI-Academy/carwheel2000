namespace CarWheel2000.Pricing;

public sealed class LegacyTaxRules
{
    public int RateBasisPoints(string postcode)
    {
        var prefix = (postcode ?? "").Trim().ToUpperInvariant();
        if (prefix.StartsWith("35") || prefix.StartsWith("38")) return 700;
        if (prefix.StartsWith("51") || prefix.StartsWith("52")) return 400;
        if (prefix.StartsWith("AD")) return 450;
        return 2100;
    }

    public long Calculate(long taxableCents, string postcode)
        => (long)Math.Round(taxableCents * (RateBasisPoints(postcode) / 10_000m), MidpointRounding.AwayFromZero);
}
