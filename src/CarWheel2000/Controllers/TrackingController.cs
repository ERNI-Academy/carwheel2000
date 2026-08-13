using System.Security.Claims;
using CarWheel2000.Legacy;
using CarWheel2000.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

[Authorize(Roles = "Customer,Support")]
public sealed class TrackingController : Controller
{
    [HttpGet("/tracking/{orderId}")]
    public IActionResult Index(string orderId)
    {
        if (!CanSee(orderId)) return NotFound();
        return View(new TrackingPageVm { OrderId = orderId, Shipment = ServiceLocator.Shipments.ForOrder(orderId), Timeline = ServiceLocator.Timeline.Build(orderId) });
    }

    [HttpGet("/api/orders/{orderId}/tracking")]
    public IActionResult Api(string orderId)
    {
        if (!CanSee(orderId)) return NotFound(new { error = "Order not found" });
        return Ok(new { shipment = ServiceLocator.Shipments.ForOrder(orderId), timeline = ServiceLocator.Timeline.Build(orderId) });
    }

    private bool CanSee(string orderId)
    {
        if (User.IsInRole("Support")) return Convert.ToInt32(LegacySql.One(ServiceLocator.Database, "SELECT COUNT(*) FROM Orders WHERE Id=$id", ("$id", orderId))) == 1;
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        return Convert.ToInt32(LegacySql.One(ServiceLocator.Database, "SELECT COUNT(*) FROM Orders WHERE Id=$id AND UserId=$user", ("$id", orderId), ("$user", userId))) == 1;
    }
}
