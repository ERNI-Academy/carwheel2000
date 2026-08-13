using CarWheel2000.Models;

namespace CarWheel2000.Integrations;

public sealed class LegacyFulfillmentDesk
{
    public ShipmentVm Book(string orderId, string postcode, int packageCount)
    {
        Thread.Sleep(240);
        var carrier = postcode.StartsWith("08") ? "DepotVan" : "IberiaParcel";
        var normalized = orderId.Replace("ORD-", "");
        return new ShipmentVm
        {
            OrderId = orderId,
            Carrier = carrier,
            TrackingCode = carrier == "DepotVan" ? $"DV-{normalized}" : $"IP-{DateTime.UtcNow:yyMMdd}-{normalized}",
            Status = packageCount > 2 ? "AWAITING_PALLETS" : "BOOKED",
            EstimatedUtc = DateTime.UtcNow.AddDays(carrier == "DepotVan" ? 2 : 4),
            UpdatedUtc = DateTime.UtcNow
        };
    }
}
