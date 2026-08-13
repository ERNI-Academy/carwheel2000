using CarWheel2000.Legacy;
using CarWheel2000.Models;

namespace CarWheel2000.Orders;

public sealed class OrderTimelineBuilder(LegacyDatabase database)
{
    public OrderTimelineVm Build(string orderId)
    {
        var timeline = new OrderTimelineVm { OrderId = orderId };
        foreach (var row in LegacySql.Rows(database, "SELECT CreatedUtc,Status,PaymentReference FROM Orders WHERE Id=$id", ("$id", orderId)))
            timeline.Events.Add(new TrackingEventVm { Kind = "ORDER", Description = $"Order stored as {row.Text("Status")} ({row.Text("PaymentReference")})", OccurredUtc = DateTime.Parse(row.Text("CreatedUtc")), Source = "Orders" });
        foreach (var row in LegacySql.Rows(database, "SELECT CreatedUtc,Status,Reference FROM PaymentAttempts WHERE OrderId=$id", ("$id", orderId)))
            timeline.Events.Add(new TrackingEventVm { Kind = "PAYMENT", Description = $"Payment {row.Text("Status")} · {row.Text("Reference")}", OccurredUtc = DateTime.Parse(row.Text("CreatedUtc")), Source = "PaymentAttempts" });
        foreach (var row in LegacySql.Rows(database, "SELECT UpdatedUtc,Status,LastError FROM Notifications WHERE OrderId=$id", ("$id", orderId)))
            timeline.Events.Add(new TrackingEventVm { Kind = "NOTIFICATION", Description = row.Text("Status") + (row.Has("LastError") ? " · " + row.Text("LastError") : ""), OccurredUtc = DateTime.Parse(row.Text("UpdatedUtc")), Source = "Notifications" });
        foreach (var row in LegacySql.Rows(database, "SELECT UpdatedUtc,Status,TrackingCode FROM Shipments WHERE OrderId=$id", ("$id", orderId)))
            timeline.Events.Add(new TrackingEventVm { Kind = "SHIPMENT", Description = $"{row.Text("Status")} · {row.Text("TrackingCode")}", OccurredUtc = DateTime.Parse(row.Text("UpdatedUtc")), Source = "Shipments" });
        foreach (var row in LegacySql.Rows(database, "SELECT CreatedUtc,Visibility,Note FROM SupportNotes WHERE OrderId=$id", ("$id", orderId)))
            timeline.Events.Add(new TrackingEventVm { Kind = "SUPPORT", Description = $"{row.Text("Visibility")}: {row.Text("Note")}", OccurredUtc = DateTime.Parse(row.Text("CreatedUtc")), Source = "SupportNotes" });
        timeline.Events = timeline.Events.OrderBy(x => x.OccurredUtc).ToList();
        return timeline;
    }
}
