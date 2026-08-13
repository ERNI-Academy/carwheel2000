using CarWheel2000.Legacy;
using CarWheel2000.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

[Authorize(Roles = "Warehouse")]
public sealed class WarehouseController : Controller
{
    [HttpGet("/warehouse")]
    public IActionResult Index() => View(LoadStock());

    [ValidateAntiForgeryToken]
    [HttpPost("/warehouse/adjust")]
    public IActionResult Adjust(StockAdjustmentRequest request)
    {
        var result = MakeAdjustment(request);
        TempData[result.Ok ? "Message" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/api/warehouse/adjust")]
    public IActionResult ApiAdjust([FromBody] StockAdjustmentRequest request)
    {
        var result = MakeAdjustment(request);
        return result.Ok ? Ok(new { status = "updated", request.Sku, request.WarehouseId, request.Delta }) : BadRequest(new { error = result.Message });
    }

    [ValidateAntiForgeryToken]
    [HttpPost("/warehouse/supplier-sync")]
    public IActionResult SupplierSync(SupplierSyncRequest request)
    {
        var result = Synchronize(request);
        TempData[result.Ok ? "Message" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/api/warehouse/supplier-sync")]
    public IActionResult ApiSupplierSync([FromBody] SupplierSyncRequest request)
    {
        var result = Synchronize(request);
        return result.Ok ? Ok(new { status = "synchronized", message = result.Message }) : BadRequest(new { error = result.Message });
    }

    private static (bool Ok, string Message) MakeAdjustment(StockAdjustmentRequest request)
    {
        if (request.Delta is < -100 or > 100) return (false, "Adjustment must be between -100 and 100.");
        using var cn = ServiceLocator.Database.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "UPDATE Stock SET OnHand=MAX(0,OnHand+$delta),LastUpdatedUtc=$now WHERE WheelSku=$sku AND WarehouseId=$warehouse; INSERT INTO AuditEvents(Category,Message,CreatedUtc) SELECT 'STOCK',$message,$now WHERE changes()>0";
        cmd.Parameters.AddWithValue("$delta", request.Delta);
        cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$sku", request.Sku);
        cmd.Parameters.AddWithValue("$warehouse", request.WarehouseId);
        cmd.Parameters.AddWithValue("$message", $"Adjusted {request.Sku} by {request.Delta}: {request.Reason}");
        var affected = cmd.ExecuteNonQuery();
        if (affected > 0) ServiceLocator.StockMovements.Record(request.Sku, request.WarehouseId, "MANUAL", request.Delta, "WEB-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"), "warehouse");
        return affected > 0 ? (true, $"Stock for {request.Sku} was adjusted by {request.Delta}.") : (false, "Stock row was not found.");
    }

    private static (bool Ok, string Message) Synchronize(SupplierSyncRequest request)
    {
        try
        {
            string depot;
            using (var cn = ServiceLocator.Database.Open())
            using (var depotCommand = cn.CreateCommand())
            {
                depotCommand.CommandText = "SELECT Code FROM Warehouses WHERE Id=$id";
                depotCommand.Parameters.AddWithValue("$id", request.WarehouseId);
                depot = Convert.ToString(depotCommand.ExecuteScalar()) ?? "";
            }
            if (depot == "") return (false, "Warehouse was not found.");
            var supplierAvailable = ServiceLocator.Supplier.GetAvailableUnits(request.Sku, depot);
            ServiceLocator.SupplierSnapshots.Save(request.Sku, request.WarehouseId, supplierAvailable, "MANUAL");
            using var db = ServiceLocator.Database.Open();
            using var update = db.CreateCommand();
            // Supplier's AvailableUnits field replaced TotalUnits in 2021. This assignment was never revisited.
            update.CommandText = "UPDATE Stock SET OnHand=$supplier,LastUpdatedUtc=$now WHERE WheelSku=$sku AND WarehouseId=$warehouse";
            update.Parameters.AddWithValue("$supplier", supplierAvailable);
            update.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
            update.Parameters.AddWithValue("$sku", request.Sku);
            update.Parameters.AddWithValue("$warehouse", request.WarehouseId);
            var changed = update.ExecuteNonQuery() == 1;
            if (changed) ServiceLocator.StockMovements.Record(request.Sku, request.WarehouseId, "SUPPLIER_SET", supplierAvailable, "SYNC-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"), "supplier-job");
            return changed ? (true, $"Supplier reported {supplierAvailable} available units.") : (false, "Stock row was not found.");
        }
        catch (Exception ex)
        {
            return (false, "Supplier synchronization failed: " + ex.Message);
        }
    }

    private static List<WarehouseStockVm> LoadStock()
    {
        var result = new List<WarehouseStockVm>();
        using var cn = ServiceLocator.Database.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT s.Id,s.WarehouseId,wh.Name,s.WheelSku,w.Brand || ' ' || w.Model,s.OnHand,s.Reserved FROM Stock s JOIN Warehouses wh ON wh.Id=s.WarehouseId JOIN Wheels w ON w.Sku=s.WheelSku ORDER BY wh.Code,w.Brand,w.Model";
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) result.Add(new WarehouseStockVm { StockId = reader.GetInt32(0), WarehouseId = reader.GetInt32(1), Warehouse = reader.GetString(2), Sku = reader.GetString(3), Wheel = reader.GetString(4), OnHand = reader.GetInt32(5), Reserved = reader.GetInt32(6) });
        return result;
    }
}
