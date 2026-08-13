using CarWheel2000.Legacy;
using CarWheel2000.Reporting;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

[Authorize(Roles = "Support,Warehouse")]
public sealed class ReportsController : Controller
{
    [HttpGet("/reports")]
    public IActionResult Index() => View(ServiceLocator.OperationsReports.Dashboard());

    [ValidateAntiForgeryToken]
    [HttpPost("/reports/generate")]
    public IActionResult Generate(string? date)
    {
        var parsed = DateOnly.TryParse(date, out var value) ? value : DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
        ServiceLocator.ReportBuilder.Generate(parsed);
        TempData["Message"] = $"Operations report for {parsed:yyyy-MM-dd} generated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("/api/reports/operations")]
    public IActionResult ApiDashboard() => Ok(ServiceLocator.OperationsReports.Dashboard());

    [HttpGet("/api/warehouse/low-stock")]
    public IActionResult LowStock() => Ok(ServiceLocator.OperationsReports.LowStock());

    [HttpGet("/reports/low-stock.csv")]
    public IActionResult DownloadLowStock() => File(new LegacyCsvExporter().StockAlerts(ServiceLocator.OperationsReports.LowStock()), "text/csv", "carwheel-low-stock.csv");
}
