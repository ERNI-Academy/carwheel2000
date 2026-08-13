namespace CarWheel2000.Models;

public sealed class SupplierSnapshotVm
{
    public int Id { get; set; }
    public string Sku { get; set; } = "";
    public int WarehouseId { get; set; }
    public string Warehouse { get; set; } = "";
    public int AvailableUnits { get; set; }
    public DateTime CapturedUtc { get; set; }
    public string Source { get; set; } = "";
}

public sealed class SupplierFeedRow
{
    public string SupplierSku { get; set; } = "";
    public string DepotCode { get; set; } = "";
    public int AvailableUnits { get; set; }
    public decimal DealerPrice { get; set; }
    public string RawLine { get; set; } = "";
}

public sealed class StockMovementVm
{
    public int Id { get; set; }
    public string Sku { get; set; } = "";
    public string Warehouse { get; set; } = "";
    public string MovementType { get; set; } = "";
    public int Quantity { get; set; }
    public string Reference { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public string Operator { get; set; } = "";
}

public sealed class WarehouseHistoryPageVm
{
    public IReadOnlyList<SupplierSnapshotVm> SupplierSnapshots { get; set; } = [];
    public IReadOnlyList<StockMovementVm> StockMovements { get; set; } = [];
}
