using System.Security.Claims;
using CarWheel2000.Legacy;
using CarWheel2000.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

[Authorize]
public sealed class OrdersController : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [Authorize(Roles = "Customer")]
    [HttpGet("/checkout/{reservationId}")]
    public IActionResult Checkout(string reservationId)
    {
        var reservation = LoadReservation(reservationId, UserId);
        return reservation == null ? NotFound() : View(reservation);
    }

    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    [HttpPost("/checkout/{reservationId}")]
    public IActionResult CheckoutPost(string reservationId, string paymentToken = "AUTHORIZED")
    {
        var result = DoCheckout(UserId, reservationId, paymentToken);
        if (!result.Ok)
        {
            TempData["Error"] = result.Error;
            return RedirectToAction(nameof(Checkout), new { reservationId });
        }
        return RedirectToAction(nameof(Details), new { id = result.OrderId });
    }

    [Authorize(Roles = "Customer")]
    [HttpPost("/api/orders/checkout")]
    public IActionResult ApiCheckout([FromBody] CheckoutRequest request)
    {
        var result = DoCheckout(UserId, request.ReservationId, request.PaymentToken);
        return result.Ok
            ? Created($"/api/orders/{result.OrderId}", new { orderId = result.OrderId, status = "PAID", paymentReference = result.PaymentReference })
            : BadRequest(new { error = result.Error });
    }

    [Authorize(Roles = "Customer,Support")]
    [HttpGet("/orders/{id}")]
    public IActionResult Details(string id)
    {
        var order = LoadOrder(id, UserId, User.IsInRole("Support"));
        return order == null ? NotFound() : View(order);
    }

    [Authorize(Roles = "Customer,Support")]
    [HttpGet("/api/orders/{id}")]
    public IActionResult ApiDetails(string id)
    {
        var order = LoadOrder(id, UserId, User.IsInRole("Support"));
        return order == null ? NotFound(new { error = "Order not found" }) : Ok(order);
    }

    private static CheckoutResult DoCheckout(int userId, string reservationId, string paymentToken)
    {
        ReservationVm? reservation;
        string email;
        using (var cn = ServiceLocator.Database.Open())
        {
            reservation = LoadReservation(reservationId, userId, cn);
            if (reservation == null) return CheckoutResult.Fail("Reservation was not found.");
            if (reservation.Status != "ACTIVE") return CheckoutResult.Fail($"Reservation is {reservation.Status.ToLowerInvariant()} and cannot be checked out.");
            using var emailCommand = cn.CreateCommand();
            emailCommand.CommandText = "SELECT Email FROM Users WHERE Id=$id";
            emailCommand.Parameters.AddWithValue("$id", userId);
            email = Convert.ToString(emailCommand.ExecuteScalar()) ?? "unknown@delivery-errors.carwheel2000.eu";
        }

        // The gateway call remains outside the transaction following a production lock incident.
        var payment = ServiceLocator.Payments.Charge(paymentToken, reservation.TotalCents);
        if (!payment.Paid)
        {
            using var declinedDb = ServiceLocator.Database.Open();
            using var declined = declinedDb.CreateCommand();
            declined.CommandText = "INSERT INTO PaymentAttempts(Id,OrderId,ReservationId,Status,AmountCents,Reference,CreatedUtc) VALUES($id,NULL,$reservation,'DECLINED',$amount,'',$now)";
            declined.Parameters.AddWithValue("$id", "PMT-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant());
            declined.Parameters.AddWithValue("$reservation", reservationId);
            declined.Parameters.AddWithValue("$amount", reservation.TotalCents);
            declined.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
            declined.ExecuteNonQuery();
            return CheckoutResult.Fail(payment.Error ?? "Payment failed.");
        }

        var orderId = "ORD-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var paymentId = "PMT-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var now = DateTime.UtcNow.ToString("O");
        using (var cn = ServiceLocator.Database.Open())
        using (var tx = cn.BeginTransaction())
        {
            using var write = cn.CreateCommand();
            write.Transaction = tx;
            write.CommandText = """
                INSERT INTO Orders(Id,UserId,ReservationId,Status,TotalCents,PaymentReference,CreatedUtc,NotificationStatus) VALUES($order,$user,$reservation,'PAID',$total,$reference,$now,'PENDING');
                INSERT INTO PaymentAttempts(Id,OrderId,ReservationId,Status,AmountCents,Reference,CreatedUtc) VALUES($payment,$order,$reservation,'PAID',$total,$reference,$now);
                INSERT INTO OrderLines(OrderId,WheelSku,Quantity,UnitPriceCents) SELECT $order,WheelSku,Quantity,UnitPriceCents FROM ReservationLines WHERE ReservationId=$reservation;
                UPDATE Stock SET OnHand=MAX(0,OnHand-(SELECT Quantity FROM ReservationLines WHERE ReservationId=$reservation AND WheelSku=Stock.WheelSku)),Reserved=MAX(0,Reserved-(SELECT Quantity FROM ReservationLines WHERE ReservationId=$reservation AND WheelSku=Stock.WheelSku)),LastUpdatedUtc=$now WHERE WarehouseId=$warehouse AND EXISTS(SELECT 1 FROM ReservationLines WHERE ReservationId=$reservation AND WheelSku=Stock.WheelSku);
                UPDATE Reservations SET Status='COMPLETED' WHERE Id=$reservation;
                INSERT INTO Notifications(OrderId,Recipient,Status,Attempts,LastError,UpdatedUtc) VALUES($order,$email,'PENDING',0,NULL,$now);
                INSERT INTO AuditEvents(Category,Message,CreatedUtc) VALUES('ORDER',$message,$now);
                """;
            write.Parameters.AddWithValue("$order", orderId);
            write.Parameters.AddWithValue("$user", userId);
            write.Parameters.AddWithValue("$reservation", reservationId);
            write.Parameters.AddWithValue("$total", reservation.TotalCents);
            write.Parameters.AddWithValue("$reference", payment.Reference);
            write.Parameters.AddWithValue("$now", now);
            write.Parameters.AddWithValue("$payment", paymentId);
            write.Parameters.AddWithValue("$warehouse", reservation.WarehouseId);
            write.Parameters.AddWithValue("$email", email);
            write.Parameters.AddWithValue("$message", $"Order {orderId} paid for reservation {reservationId}");
            write.ExecuteNonQuery();
            tx.Commit();
        }
        foreach (var line in reservation.Lines)
            ServiceLocator.StockMovements.Record(line.Sku, reservation.WarehouseId, "SALE", -line.Quantity, orderId, "checkout");
        try
        {
            var shipment = ServiceLocator.Fulfillment.Book(orderId, "08001", Math.Max(1, reservation.Lines.Sum(x => x.Quantity) / 4));
            ServiceLocator.Shipments.Insert(shipment);
        }
        catch (Exception ex)
        {
            ServiceLocator.Audit.Write("fulfillment", $"Booking failed for {orderId}: {ex.Message}");
        }
        ServiceLocator.Notifications.Enqueue(orderId, email);
        return CheckoutResult.Success(orderId, payment.Reference);
    }

    private static ReservationVm? LoadReservation(string id, int userId)
    {
        using var cn = ServiceLocator.Database.Open();
        return LoadReservation(id, userId, cn);
    }

    private static ReservationVm? LoadReservation(string id, int userId, Microsoft.Data.Sqlite.SqliteConnection cn)
    {
        ReservationVm? result = null;
        using (var cmd = cn.CreateCommand())
        {
            cmd.CommandText = "SELECT r.Id,r.Status,r.CreatedUtc,r.ExpiresUtc,r.TotalCents,r.WarehouseId,w.Name FROM Reservations r JOIN Warehouses w ON w.Id=r.WarehouseId WHERE r.Id=$id AND r.UserId=$user";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$user", userId);
            using var reader = cmd.ExecuteReader();
            if (reader.Read()) result = new ReservationVm { Id = reader.GetString(0), Status = reader.GetString(1), CreatedUtc = DateTime.Parse(reader.GetString(2)), ExpiresUtc = DateTime.Parse(reader.GetString(3)), TotalCents = reader.GetInt64(4), WarehouseId = reader.GetInt32(5), Warehouse = reader.GetString(6) };
        }
        if (result == null) return null;
        using var lines = cn.CreateCommand();
        lines.CommandText = "SELECT l.WheelSku,w.Brand || ' ' || w.Model,l.Quantity,l.UnitPriceCents FROM ReservationLines l JOIN Wheels w ON w.Sku=l.WheelSku WHERE l.ReservationId=$id";
        lines.Parameters.AddWithValue("$id", id);
        using var lineReader = lines.ExecuteReader();
        while (lineReader.Read()) result.Lines.Add(new ReservationLineVm { Sku = lineReader.GetString(0), Name = lineReader.GetString(1), Quantity = lineReader.GetInt32(2), UnitPriceCents = lineReader.GetInt64(3) });
        return result;
    }

    private static OrderVm? LoadOrder(string id, int userId, bool support)
    {
        using var cn = ServiceLocator.Database.Open();
        OrderVm? result = null;
        using (var cmd = cn.CreateCommand())
        {
            cmd.CommandText = "SELECT Id,ReservationId,Status,TotalCents,PaymentReference,CreatedUtc,NotificationStatus FROM Orders WHERE Id=$id" + (support ? "" : " AND UserId=$user");
            cmd.Parameters.AddWithValue("$id", id);
            if (!support) cmd.Parameters.AddWithValue("$user", userId);
            using var reader = cmd.ExecuteReader();
            if (reader.Read()) result = new OrderVm { Id = reader.GetString(0), ReservationId = reader.GetString(1), Status = reader.GetString(2), TotalCents = reader.GetInt64(3), PaymentReference = reader.GetString(4), CreatedUtc = DateTime.Parse(reader.GetString(5)), NotificationStatus = reader.GetString(6) };
        }
        if (result == null) return null;
        using var lines = cn.CreateCommand();
        lines.CommandText = "SELECT l.WheelSku,w.Brand || ' ' || w.Model,l.Quantity,l.UnitPriceCents FROM OrderLines l LEFT JOIN Wheels w ON w.Sku=l.WheelSku WHERE l.OrderId=$id";
        lines.Parameters.AddWithValue("$id", id);
        using var lineReader = lines.ExecuteReader();
        while (lineReader.Read()) result.Lines.Add(new ReservationLineVm { Sku = lineReader.GetString(0), Name = lineReader.IsDBNull(1) ? lineReader.GetString(0) : lineReader.GetString(1), Quantity = lineReader.GetInt32(2), UnitPriceCents = lineReader.GetInt64(3) });
        return result;
    }

    private sealed record CheckoutResult(bool Ok, string? OrderId, string? PaymentReference, string? Error)
    {
        public static CheckoutResult Success(string order, string reference) => new(true, order, reference, null);
        public static CheckoutResult Fail(string error) => new(false, null, null, error);
    }
}
