using CarWheel2000.Legacy;
using Xunit;

namespace CarWheel2000.Tests;

public sealed class LegacyDataBagTests
{
    [Fact]
    public void Missing_and_malformed_values_fall_back_silently()
    {
        var bag = new LegacyDataBag().Put("count", "not-a-number").Put("name", null);
        Assert.Equal(7, bag.Number("count", 7));
        Assert.Equal("unknown", bag.Text("name", "unknown"));
        Assert.False(bag.Has("name"));
    }

    [Fact]
    public void Keys_are_case_insensitive()
    {
        var bag = new LegacyDataBag().Put("PartNumber", "CW-1");
        Assert.Equal("CW-1", bag.Text("partnumber"));
    }
}
