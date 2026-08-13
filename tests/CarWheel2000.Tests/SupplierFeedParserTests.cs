using CarWheel2000.Suppliers;
using Xunit;

namespace CarWheel2000.Tests;

public sealed class SupplierFeedParserTests
{
    [Fact]
    public void Parser_accepts_semicolon_feed_and_decimal_comma()
    {
        var rows = new SupplierFeedParser().Parse("PART;DEPOT;AVAILABLE;DEALER_PRICE\nCW-17-007;BCN;12;119,95\n");
        var row = Assert.Single(rows);
        Assert.Equal("CW-17-007", row.SupplierSku);
        Assert.Equal(119.95m, row.DealerPrice);
    }

    [Fact]
    public void Parser_preserves_separators_inside_quotes()
    {
        var rows = new SupplierFeedParser().Parse("PART;DEPOT;AVAILABLE;DEALER_PRICE\n\"CW;SPECIAL\";MAD;2;99.00\n");
        Assert.Equal("CW;SPECIAL", Assert.Single(rows).SupplierSku);
    }

    [Fact]
    public void Parser_rejects_unrecognized_header()
        => Assert.Throws<FormatException>(() => new SupplierFeedParser().Parse("sku,count\nA,1"));
}
