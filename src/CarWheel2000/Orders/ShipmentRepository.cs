using CarWheel2000.Legacy;
using CarWheel2000.Models;

namespace CarWheel2000.Orders;

public sealed class ShipmentRepository(LegacyDatabase database)
{
    public void Insert(ShipmentVm shipment)
    {
        LegacySql.Run(database, "INSERT INTO Shipments(OrderId,Carrier,TrackingCode,Status,EstimatedUtc,UpdatedUtc) VALUES($order,$carrier,$tracking,$status,$estimated,$updated)",
            ("$order", shipment.OrderId), ("$carrier", shipment.Carrier), ("$tracking", shipment.TrackingCode), ("$status", shipment.Status), ("$estimated", shipment.EstimatedUtc.ToString("O")), ("$updated", shipment.UpdatedUtc.ToString("O")));
    }

    public ShipmentVm? ForOrder(string orderId)
    {
        var row = LegacySql.Rows(database, "SELECT Id,OrderId,Carrier,TrackingCode,Status,EstimatedUtc,UpdatedUtc FROM Shipments WHERE OrderId=$order ORDER BY Id DESC LIMIT 1", ("$order", orderId)).SingleOrDefault();
        return row == null ? null : new ShipmentVm { Id = row.Number("Id"), OrderId = row.Text("OrderId"), Carrier = row.Text("Carrier"), TrackingCode = row.Text("TrackingCode"), Status = row.Text("Status"), EstimatedUtc = DateTime.Parse(row.Text("EstimatedUtc")), UpdatedUtc = DateTime.Parse(row.Text("UpdatedUtc")) };
    }
}
