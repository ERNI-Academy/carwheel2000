using System.Security.Claims;
using CarWheel2000.Legacy;
using CarWheel2000.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

[Authorize]
public sealed class ReservationsController : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [Authorize(Roles = "Customer")]
    [HttpGet("/reservations")]
    public IActionResult Index() => View(LoadForUser(UserId));

    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    [HttpPost("/reservations/create")]
    public IActionResult Create(CreateReservationRequest request)
    {
        var result = MakeReservation(UserId, request);
        TempData[result.Ok ? "Message" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Customer")]
    [HttpPost("/api/reservations")]
    public IActionResult ApiCreate([FromBody] CreateReservationRequest request)
    {
        var result = MakeReservation(UserId, request);
        return result.Ok ? Created($"/reservations", new { reservationId = result.Id, status = "ACTIVE", expiresAt = result.ExpiresUtc, totalCents = result.TotalCents }) : BadRequest(new { error = result.Message });
    }

    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    [HttpPost("/reservations/{id}/cancel")]
    public IActionResult Cancel(string id)
    {
        var result = CancelReservation(id, UserId);
        TempData[result.Ok ? "Message" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = "Customer")]
    [HttpPost("/api/reservations/{id}/cancel")]
    public IActionResult ApiCancel(string id)
    {
        var result = CancelReservation(id, UserId);
        return result.Ok ? Ok(new { reservationId = id, status = "CANCELLED" }) : BadRequest(new { error = result.Message });
    }

    private static (bool Ok, string Message, string? Id, DateTime? ExpiresUtc, long TotalCents) MakeReservation(int userId, CreateReservationRequest request)
    {
        if (request.Quantity is < 1 or > 8 || string.IsNullOrWhiteSpace(request.Sku)) return (false, "Choose between one and eight wheels.", null, null, 0);
        using var cn = ServiceLocator.Database.Open();
        using var tx = cn.BeginTransaction();
        long price;
        int available;
        using (var lookup = cn.CreateCommand())
        {
            lookup.Transaction = tx;
            lookup.CommandText = "SELECT w.PriceCents,s.OnHand-s.Reserved FROM Wheels w JOIN Stock s ON s.WheelSku=w.Sku WHERE w.Sku=$sku AND s.WarehouseId=$warehouse";
            lookup.Parameters.AddWithValue("$sku", request.Sku);
            lookup.Parameters.AddWithValue("$warehouse", request.WarehouseId);
            using var reader = lookup.ExecuteReader();
            if (!reader.Read()) return (false, "That wheel or warehouse was not found.", null, null, 0);
            price = reader.GetInt64(0);
            available = reader.GetInt32(1);
        }
        if (available < request.Quantity) return (false, $"Only {available} units are currently available.", null, null, 0);

        var id = "RES-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        var now = DateTime.UtcNow;
        var expires = now.AddSeconds(ServiceLocator.ReservationTtlSeconds);
        using (var insert = cn.CreateCommand())
        {
            insert.Transaction = tx;
            insert.CommandText = "INSERT INTO Reservations(Id,UserId,WarehouseId,Status,CreatedUtc,ExpiresUtc,TotalCents) VALUES($id,$user,$warehouse,'ACTIVE',$now,$expires,$total); INSERT INTO ReservationLines(ReservationId,WheelSku,Quantity,UnitPriceCents) VALUES($id,$sku,$qty,$price); UPDATE Stock SET Reserved=Reserved+$qty,LastUpdatedUtc=$now WHERE WheelSku=$sku AND WarehouseId=$warehouse; INSERT INTO AuditEvents(Category,Message,CreatedUtc) VALUES('RESERVATION',$message,$now)";
            insert.Parameters.AddWithValue("$id", id);
            insert.Parameters.AddWithValue("$user", userId);
            insert.Parameters.AddWithValue("$warehouse", request.WarehouseId);
            insert.Parameters.AddWithValue("$now", now.ToString("O"));
            insert.Parameters.AddWithValue("$expires", expires.ToString("O"));
            insert.Parameters.AddWithValue("$total", price * request.Quantity);
            insert.Parameters.AddWithValue("$sku", request.Sku);
            insert.Parameters.AddWithValue("$qty", request.Quantity);
            insert.Parameters.AddWithValue("$price", price);
            insert.Parameters.AddWithValue("$message", $"{id} created for user {userId}");
            insert.ExecuteNonQuery();
        }
        tx.Commit();
        return (true, $"Reservation {id} created.", id, expires, price * request.Quantity);
    }

    private static (bool Ok, string Message) CancelReservation(string id, int userId)
    {
        using var cn = ServiceLocator.Database.Open();
        using var tx = cn.BeginTransaction();
        int warehouse;
        string status;
        using (var lookup = cn.CreateCommand())
        {
            lookup.Transaction = tx;
            lookup.CommandText = "SELECT WarehouseId,Status FROM Reservations WHERE Id=$id AND UserId=$user";
            lookup.Parameters.AddWithValue("$id", id);
            lookup.Parameters.AddWithValue("$user", userId);
            using var reader = lookup.ExecuteReader();
            if (!reader.Read()) return (false, "Reservation was not found.");
            warehouse = reader.GetInt32(0);
            status = reader.GetString(1);
        }
        if (status is "COMPLETED" or "CANCELLED" or "EXPIRED") return (false, $"Reservation is already {status.ToLowerInvariant()}.");

        using var command = cn.CreateCommand();
        command.Transaction = tx;
        command.CommandText = "UPDATE Reservations SET Status='CANCELLED' WHERE Id=$id; UPDATE Stock SET Reserved=MAX(0,Reserved-(SELECT Quantity FROM ReservationLines WHERE ReservationId=$id AND WheelSku=Stock.WheelSku)),LastUpdatedUtc=$now WHERE WarehouseId=$warehouse AND EXISTS(SELECT 1 FROM ReservationLines WHERE ReservationId=$id AND WheelSku=Stock.WheelSku)";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$warehouse", warehouse);
        command.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
        command.ExecuteNonQuery();
        tx.Commit();
        return (true, $"Reservation {id} was cancelled.");
    }

    private static List<ReservationVm> LoadForUser(int userId)
    {
        var result = new List<ReservationVm>();
        using var cn = ServiceLocator.Database.Open();
        using var command = cn.CreateCommand();
        command.CommandText = "SELECT r.Id,r.Status,r.CreatedUtc,r.ExpiresUtc,r.TotalCents,r.WarehouseId,w.Name FROM Reservations r JOIN Warehouses w ON w.Id=r.WarehouseId WHERE r.UserId=$user ORDER BY r.CreatedUtc DESC";
        command.Parameters.AddWithValue("$user", userId);
        using (var reader = command.ExecuteReader())
            while (reader.Read()) result.Add(new ReservationVm { Id = reader.GetString(0), Status = reader.GetString(1), CreatedUtc = DateTime.Parse(reader.GetString(2)), ExpiresUtc = DateTime.Parse(reader.GetString(3)), TotalCents = reader.GetInt64(4), WarehouseId = reader.GetInt32(5), Warehouse = reader.GetString(6) });
        foreach (var reservation in result)
        {
            using var lines = cn.CreateCommand();
            lines.CommandText = "SELECT l.WheelSku,w.Brand || ' ' || w.Model,l.Quantity,l.UnitPriceCents FROM ReservationLines l JOIN Wheels w ON w.Sku=l.WheelSku WHERE l.ReservationId=$id";
            lines.Parameters.AddWithValue("$id", reservation.Id);
            using var reader = lines.ExecuteReader();
            while (reader.Read()) reservation.Lines.Add(new ReservationLineVm { Sku = reader.GetString(0), Name = reader.GetString(1), Quantity = reader.GetInt32(2), UnitPriceCents = reader.GetInt64(3) });
        }
        return result;
    }
}
