using CarWheel2000.Legacy;

namespace CarWheel2000.Inventory;

public sealed class StockMovementWriter(LegacyDatabase database)
{
    public void Record(string sku, int warehouseId, string type, int quantity, string reference, string actor)
    {
        LegacySql.Run(database, "INSERT INTO StockMovements(WheelSku,WarehouseId,MovementType,Quantity,Reference,CreatedUtc,Operator) VALUES($sku,$warehouse,$type,$quantity,$reference,$now,$actor)",
            ("$sku", sku), ("$warehouse", warehouseId), ("$type", type), ("$quantity", quantity), ("$reference", reference), ("$now", DateTime.UtcNow.ToString("O")), ("$actor", actor));
    }
}
