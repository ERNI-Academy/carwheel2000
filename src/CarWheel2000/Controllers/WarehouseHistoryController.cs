using CarWheel2000.Legacy;
using CarWheel2000.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

[Authorize(Roles = "Warehouse")]
public sealed class WarehouseHistoryController : Controller
{
    [HttpGet("/warehouse/history")]
    public IActionResult Index(string? sku) => View(new WarehouseHistoryPageVm
    {
        SupplierSnapshots = ServiceLocator.SupplierSnapshots.Recent(),
        StockMovements = ServiceLocator.StockHistory.Recent(sku)
    });

    [HttpGet("/api/warehouse/supplier-history")]
    public IActionResult SupplierHistory(int take = 100) => Ok(ServiceLocator.SupplierSnapshots.Recent(take));

    [HttpGet("/api/warehouse/stock-movements")]
    public IActionResult Movements(string? sku, int take = 100) => Ok(ServiceLocator.StockHistory.Recent(sku, take));
}
