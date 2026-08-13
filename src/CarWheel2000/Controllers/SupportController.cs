using CarWheel2000.Legacy;
using CarWheel2000.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

[Authorize(Roles = "Support")]
public sealed class SupportController : Controller
{
    [HttpGet("/support")]
    public IActionResult Index() => View(LoadOrders());

    [ValidateAntiForgeryToken]
    [HttpPost("/support/orders/{id}/retry-notification")]
    public IActionResult Retry(string id)
    {
        var result = QueueRetry(id);
        TempData[result.Ok ? "Message" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/api/support/orders/{id}/retry-notification")]
    public IActionResult ApiRetry(string id)
    {
        var result = QueueRetry(id);
        return result.Ok ? Accepted(new { orderId = id, notificationStatus = "PENDING" }) : NotFound(new { error = result.Message });
    }

    private static (bool Ok, string Message) QueueRetry(string orderId)
    {
        using var cn = ServiceLocator.Database.Open();
        using var recipient = cn.CreateCommand();
        recipient.CommandText = "SELECT Recipient FROM Notifications WHERE OrderId=$id ORDER BY Id DESC LIMIT 1";
        recipient.Parameters.AddWithValue("$id", orderId);
        var address = Convert.ToString(recipient.ExecuteScalar());
        if (string.IsNullOrWhiteSpace(address)) return (false, "No notification record was found.");
        using var insert = cn.CreateCommand();
        insert.CommandText = "INSERT INTO Notifications(OrderId,Recipient,Status,Attempts,LastError,UpdatedUtc) VALUES($id,$to,'PENDING',0,NULL,$now); UPDATE Orders SET NotificationStatus='PENDING' WHERE Id=$id";
        insert.Parameters.AddWithValue("$id", orderId);
        insert.Parameters.AddWithValue("$to", address);
        insert.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
        insert.ExecuteNonQuery();
        ServiceLocator.Notifications.Enqueue(orderId, address);
        return (true, $"Notification for {orderId} was queued.");
    }

    private static List<SupportOrderVm> LoadOrders()
    {
        var result = new List<SupportOrderVm>();
        using var cn = ServiceLocator.Database.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            SELECT o.Id,u.DisplayName,u.Email,o.Status,o.NotificationStatus,
                   COALESCE((SELECT Status FROM PaymentAttempts p WHERE p.OrderId=o.Id ORDER BY p.CreatedUtc DESC LIMIT 1),'UNKNOWN'),o.CreatedUtc
            FROM Orders o JOIN Users u ON u.Id=o.UserId ORDER BY o.CreatedUtc DESC
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) result.Add(new SupportOrderVm { Id = reader.GetString(0), Customer = reader.GetString(1), CustomerEmail = reader.GetString(2), Status = reader.GetString(3), NotificationStatus = reader.GetString(4), PaymentStatus = reader.GetString(5), CreatedUtc = DateTime.Parse(reader.GetString(6)) });
        return result;
    }
}
