using CarWheel2000.Legacy;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

public sealed class CatalogController : Controller
{
    [HttpGet("/catalog")]
    public IActionResult Index(string? q, string? make, int? diameter)
    {
        ViewBag.Query = q;
        ViewBag.Make = make;
        ViewBag.Diameter = diameter;
        return View(ServiceLocator.Catalog.Search(q, make, diameter));
    }

    [HttpGet("/catalog/{sku}")]
    public IActionResult Details(string sku)
    {
        var wheel = ServiceLocator.Catalog.Find(sku);
        return wheel == null ? NotFound() : View(wheel);
    }

    [HttpGet("/api/catalog")]
    public IActionResult ApiCatalog(string? q, string? make, int? diameter)
    {
        var items = ServiceLocator.Catalog.Search(q, make, diameter);
        return Ok(new { count = items.Count, generatedAt = DateTime.UtcNow, items });
    }

    [HttpGet("/api/stock/{sku}")]
    public IActionResult Stock(string sku)
    {
        var rows = new List<object>();
        using var cn = ServiceLocator.Database.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT s.WarehouseId,w.Name,s.OnHand,s.Reserved,s.LastUpdatedUtc FROM Stock s JOIN Warehouses w ON w.Id=s.WarehouseId WHERE s.WheelSku=$sku ORDER BY s.WarehouseId";
        cmd.Parameters.AddWithValue("$sku", sku);
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) rows.Add(new { warehouseId = reader.GetInt32(0), warehouse = reader.GetString(1), onHand = reader.GetInt32(2), reserved = reader.GetInt32(3), available = reader.GetInt32(2) - reader.GetInt32(3), lastUpdatedUtc = reader.GetString(4) });
        return rows.Count == 0 ? NotFound(new { error = "Unknown wheel" }) : Ok(new { sku, warehouses = rows });
    }
}
