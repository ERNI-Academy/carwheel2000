namespace CarWheel2000.Models;

public sealed class FeatureFlagVm
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public DateTime ChangedUtc { get; set; }
    public string Comment { get; set; } = "";
}

public sealed class LegacySystemInfoVm
{
    public string DatabasePath { get; set; } = "";
    public int CatalogCacheAgeSeconds { get; set; }
    public int NotificationQueueDepth { get; set; }
    public bool ReservationThreadAlive { get; set; }
    public bool NotificationThreadAlive { get; set; }
    public IReadOnlyList<FeatureFlagVm> Flags { get; set; } = [];
}

public sealed class AvailabilityV1
{
    public string PartNo { get; set; } = "";
    public int Qty { get; set; }
    public string Depot { get; set; } = "";
    public string Result { get; set; } = "OK";
}

public sealed record AvailabilityV2(string Sku, int WarehouseId, int OnHand, int Reserved, int Available, DateTime LastUpdatedUtc);
