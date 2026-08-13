using CarWheel2000.Legacy;
using CarWheel2000.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

[Authorize(Roles = "Support")]
public sealed class DiagnosticsController : Controller
{
    [HttpGet("/support/system")]
    public IActionResult Index() => View(new LegacySystemInfoVm
    {
        DatabasePath = ServiceLocator.Database.DatabasePath,
        CatalogCacheAgeSeconds = CatalogCache.AgeSeconds,
        NotificationQueueDepth = ServiceLocator.Notifications.QueueDepth,
        ReservationThreadAlive = ServiceLocator.Sweeper.IsAlive,
        NotificationThreadAlive = ServiceLocator.Notifications.IsAlive,
        Flags = ServiceLocator.Flags.All()
    });

    [HttpGet("/api/support/system")]
    public IActionResult Api() => Ok(new
    {
        catalogCacheAgeSeconds = CatalogCache.AgeSeconds,
        notificationQueueDepth = ServiceLocator.Notifications.QueueDepth,
        threads = new { reservations = ServiceLocator.Sweeper.IsAlive, notifications = ServiceLocator.Notifications.IsAlive, reports = ServiceLocator.DailyReports.IsAlive, supplier = ServiceLocator.SupplierPolling.IsAlive },
        flags = ServiceLocator.Flags.All()
    });
}
