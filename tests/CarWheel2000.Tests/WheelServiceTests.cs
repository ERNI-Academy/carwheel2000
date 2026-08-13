using CarWheel2000.Models;
using CarWheel2000.Services;
using Xunit;

namespace CarWheel2000.Tests;

public sealed class WheelServiceTests
{
    [Fact]
    public void FindSaleable_removes_out_of_stock_wheels()
    {
        var service = new WheelService(new MemoryWheelRepository([
            new CatalogItem { Sku = "A", Brand = "Apex", Model = "One", Available = 3, PriceCents = 20000 },
            new CatalogItem { Sku = "B", Brand = "Boreal", Model = "Two", Available = 0, PriceCents = 10000 }
        ]));

        Assert.Equal("A", Assert.Single(service.FindSaleable(null)).Sku);
    }

    [Fact]
    public void FindSaleable_filters_text_without_case_sensitivity()
    {
        var service = new WheelService(new MemoryWheelRepository([
            new CatalogItem { Sku = "A", Brand = "Apex", Model = "Heritage", Available = 2, PriceCents = 18000 },
            new CatalogItem { Sku = "B", Brand = "Delta", Model = "Tour", Available = 2, PriceCents = 17000 }
        ]));

        Assert.Equal("A", Assert.Single(service.FindSaleable("apex")).Sku);
    }

    [Theory]
    [InlineData(10, 3, 7)]
    [InlineData(2, 4, 0)]
    public void StockManager_never_reports_negative_availability(int onHand, int reserved, int expected)
        => Assert.Equal(expected, new StockManagerV2().CalculateAvailable(onHand, reserved));

    private sealed class MemoryWheelRepository(IReadOnlyList<CatalogItem> rows) : IWheelRepository
    {
        public IReadOnlyList<CatalogItem> All() => rows;
    }
}
