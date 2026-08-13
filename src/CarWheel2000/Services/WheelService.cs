using CarWheel2000.Models;

namespace CarWheel2000.Services;

public interface IWheelRepository
{
    IReadOnlyList<CatalogItem> All();
}

public sealed class WheelService(IWheelRepository repository)
{
    public IReadOnlyList<CatalogItem> FindSaleable(string? text) => repository.All()
        .Where(x => x.Available > 0 && (string.IsNullOrWhiteSpace(text) || (x.Brand + x.Model).Contains(text, StringComparison.OrdinalIgnoreCase)))
        .OrderBy(x => x.PriceCents)
        .ToList();
}

public sealed class StockManagerV2
{
    public int CalculateAvailable(int onHand, int reserved) => Math.Max(0, onHand - reserved);
}
