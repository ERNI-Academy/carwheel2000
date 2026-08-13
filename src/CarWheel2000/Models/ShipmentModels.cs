namespace CarWheel2000.Models;

public sealed class ShipmentVm
{
    public int Id { get; set; }
    public string OrderId { get; set; } = "";
    public string Carrier { get; set; } = "";
    public string TrackingCode { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime EstimatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class TrackingEventVm
{
    public string Kind { get; set; } = "";
    public string Description { get; set; } = "";
    public DateTime OccurredUtc { get; set; }
    public string Source { get; set; } = "";
}

public sealed class OrderTimelineVm
{
    public string OrderId { get; set; } = "";
    public List<TrackingEventVm> Events { get; set; } = [];
}

public sealed class TrackingPageVm
{
    public string OrderId { get; set; } = "";
    public ShipmentVm? Shipment { get; set; }
    public OrderTimelineVm Timeline { get; set; } = new();
}
