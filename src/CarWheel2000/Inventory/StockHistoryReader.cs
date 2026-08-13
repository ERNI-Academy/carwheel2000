using CarWheel2000.Legacy;
using CarWheel2000.Models;

namespace CarWheel2000.Inventory;

public sealed class StockHistoryReader(LegacyDatabase database)
{
    public IReadOnlyList<StockMovementVm> Recent(string? sku, int take = 100)
    {
        var where = string.IsNullOrWhiteSpace(sku) ? "" : " WHERE m.WheelSku=$sku";
        var rows = LegacySql.Rows(database, $"SELECT m.Id,m.WheelSku,w.Name,m.MovementType,m.Quantity,m.Reference,m.CreatedUtc,m.Operator FROM StockMovements m JOIN Warehouses w ON w.Id=m.WarehouseId{where} ORDER BY m.CreatedUtc DESC LIMIT {Math.Clamp(take, 1, 500)}", ("$sku", sku));
        return rows.Select(x => new StockMovementVm { Id = x.Number("Id"), Sku = x.Text("WheelSku"), Warehouse = x.Text("Name"), MovementType = x.Text("MovementType"), Quantity = x.Number("Quantity"), Reference = x.Text("Reference"), CreatedUtc = DateTime.Parse(x.Text("CreatedUtc")), Operator = x.Text("Operator") }).ToList();
    }
}
