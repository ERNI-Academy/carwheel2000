using CarWheel2000.Legacy;
using CarWheel2000.Models;

namespace CarWheel2000.Inventory;

public sealed class LegacyAvailabilityReader(LegacyDatabase database)
{
    public IReadOnlyList<AvailabilityV1> ReadV1(string sku)
        => LegacySql.Rows(database, "SELECT s.WheelSku,w.Code,s.OnHand FROM Stock s JOIN Warehouses w ON w.Id=s.WarehouseId WHERE s.WheelSku=$sku", ("$sku", sku))
            .Select(x => new AvailabilityV1 { PartNo = x.Text("WheelSku"), Depot = x.Text("Code"), Qty = x.Number("OnHand") }).ToList();

    public IReadOnlyList<AvailabilityV2> ReadV2(string sku)
        => LegacySql.Rows(database, "SELECT WheelSku,WarehouseId,OnHand,Reserved,LastUpdatedUtc FROM Stock WHERE WheelSku=$sku", ("$sku", sku))
            .Select(x => new AvailabilityV2(x.Text("WheelSku"), x.Number("WarehouseId"), x.Number("OnHand"), x.Number("Reserved"), x.Number("OnHand") - x.Number("Reserved"), DateTime.Parse(x.Text("LastUpdatedUtc")))).ToList();
}
