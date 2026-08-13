using CarWheel2000.Integrations;
using CarWheel2000.Pricing;
using Xunit;

namespace CarWheel2000.Tests;

public sealed class PricingRulesTests
{
    [Theory]
    [InlineData("08001", 2100)]
    [InlineData("35001", 700)]
    [InlineData("AD500", 450)]
    public void Legacy_tax_table_uses_postcode_prefix(string postcode, int expected)
        => Assert.Equal(expected, new LegacyTaxRules().RateBasisPoints(postcode));

    [Fact]
    public void Shipping_desk_groups_four_wheels_per_set()
    {
        var shipping = new LegacyShippingDesk();
        var four = shipping.GetQuote("08001", 4);
        var five = shipping.GetQuote("08001", 5);
        Assert.Equal(four.AmountCents * 2, five.AmountCents);
    }

    [Fact]
    public void V2_engine_taxes_before_discount()
    {
        var result = new PriceEngineV2().Calculate(10_000, 4, 10, 2100, 1_000);
        Assert.Equal(40_000, result.SubtotalCents);
        Assert.Equal(8_400, result.TaxCents);
        Assert.Equal(4_840, result.DiscountCents);
        Assert.Equal(44_560, result.TotalCents);
    }
}
