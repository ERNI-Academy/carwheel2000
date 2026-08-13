using CarWheel2000.Legacy;
using CarWheel2000.Models;

namespace CarWheel2000.Suppliers;

public sealed class SupplierSnapshotRepository(LegacyDatabase database)
{
    public void Save(string sku, int warehouseId, int available, string source)
    {
        LegacySql.Run(database, "INSERT INTO SupplierSnapshots(WheelSku,WarehouseId,AvailableUnits,CapturedUtc,Source) VALUES($sku,$warehouse,$available,$now,$source)",
            ("$sku", sku), ("$warehouse", warehouseId), ("$available", available), ("$now", DateTime.UtcNow.ToString("O")), ("$source", source));
    }

    public IReadOnlyList<SupplierSnapshotVm> Recent(int take = 100)
    {
        var limit = Math.Clamp(take, 1, 500);
        return LegacySql.Rows(database, $"SELECT s.Id,s.WheelSku,s.WarehouseId,w.Name,s.AvailableUnits,s.CapturedUtc,s.Source FROM SupplierSnapshots s JOIN Warehouses w ON w.Id=s.WarehouseId ORDER BY s.CapturedUtc DESC LIMIT {limit}")
            .Select(x => new SupplierSnapshotVm { Id = x.Number("Id"), Sku = x.Text("WheelSku"), WarehouseId = x.Number("WarehouseId"), Warehouse = x.Text("Name"), AvailableUnits = x.Number("AvailableUnits"), CapturedUtc = DateTime.Parse(x.Text("CapturedUtc")), Source = x.Text("Source") }).ToList();
    }
}
