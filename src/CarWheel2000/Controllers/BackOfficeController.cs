using System.Security.Claims;
using CarWheel2000.Legacy;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

// One controller still serves the support console, warehouse console, exports and JSON calls.
// Access checks grew action-by-action after the original all-powerful "Staff" role was removed.
[Authorize(Roles = "Support,Warehouse")]
public sealed class BackOfficeController : Controller
{
    private string Operator => User.Identity?.Name ?? "unknown";
    private string Role => User.FindFirstValue(ClaimTypes.Role) ?? "unknown";

    [HttpGet("/backoffice")]
    public IActionResult Index(bool refresh = false)
    {
        var model = NewPage("Operations console", "dashboard");
        model.Summary = ServiceLocator.BackOffice.Dashboard(refresh);
        model.Rows = ServiceLocator.BackOffice.ListCases(null, Role == "Warehouse" ? "warehouse" : null);
        model.SecondaryRows = ServiceLocator.BackOffice.RecentAudit(null, 12);
        return View("Console", model);
    }

    [HttpGet("/api/backoffice/dashboard")]
    public IActionResult ApiDashboard(bool refresh = false)
        => Ok(ToObject(ServiceLocator.BackOffice.Dashboard(refresh)));

    [Authorize(Roles = "Support")]
    [HttpGet("/backoffice/orders")]
    public IActionResult Orders(string? q, string? status, int take = 50, bool includeLines = true)
    {
        var model = NewPage("Order workbench", "orders");
        model.Query = q ?? "";
        model.Status = status ?? "";
        model.Rows = ServiceLocator.BackOffice.SearchOrders(q, status, take, includeLines);
        model.Summary = ServiceLocator.BackOffice.Dashboard();
        return View("Console", model);
    }

    [Authorize(Roles = "Support")]
    [HttpGet("/api/backoffice/orders")]
    public IActionResult ApiOrders(string? q, string? status, int take = 50, bool includeLines = false)
        => Ok(ServiceLocator.BackOffice.SearchOrders(q, status, take, includeLines).Select(ToObject));

    [Authorize(Roles = "Support")]
    [HttpGet("/backoffice/orders/{id}/dossier")]
    public IActionResult OrderDossier(string id)
    {
        var dossier = ServiceLocator.BackOffice.BuildOrderDossier(id);
        if (dossier == null) return NotFound();
        var model = NewPage("Order dossier " + id, "dossier");
        model.Summary = dossier;
        model.Rows = ReadBagList(dossier, "Lines");
        model.SecondaryRows = ReadBagList(dossier, "Payments")
            .Concat(ReadBagList(dossier, "Notifications"))
            .Concat(ReadBagList(dossier, "Shipments"))
            .ToList();
        model.Messages = dossier["Warnings"] as List<string> ?? [];
        model.Reference = id;
        return View("Console", model);
    }

    [Authorize(Roles = "Support")]
    [HttpGet("/api/backoffice/orders/{id}/dossier")]
    public IActionResult ApiOrderDossier(string id)
    {
        var dossier = ServiceLocator.BackOffice.BuildOrderDossier(id);
        return dossier == null ? NotFound(new { error = "Order was not found." }) : Ok(ToObjectDeep(dossier));
    }

    [Authorize(Roles = "Support")]
    [HttpGet("/backoffice/orders/export")]
    public IActionResult ExportOrders(DateTime? from, DateTime? to)
    {
        var start = from?.ToUniversalTime() ?? DateTime.UtcNow.AddDays(-30);
        var end = to?.ToUniversalTime() ?? DateTime.UtcNow.AddDays(1);
        if (end <= start) return BadRequest("The end date must be after the start date.");
        return File(System.Text.Encoding.UTF8.GetBytes(ServiceLocator.BackOffice.ExportOrderLedger(start, end)), "text/csv", $"orders-{start:yyyyMMdd}-{end:yyyyMMdd}.csv");
    }

    [Authorize(Roles = "Warehouse")]
    [HttpGet("/backoffice/stock")]
    public IActionResult Stock(string? q, int? warehouseId, bool problems = false)
    {
        var model = NewPage("Stock reconciliation", "stock");
        model.Query = q ?? "";
        model.WarehouseId = warehouseId;
        model.OnlyProblems = problems;
        model.Rows = ServiceLocator.BackOffice.FindStock(q, warehouseId, problems);
        model.Summary = ServiceLocator.BackOffice.Dashboard();
        return View("Console", model);
    }

    [Authorize(Roles = "Warehouse")]
    [HttpGet("/api/backoffice/stock")]
    public IActionResult ApiStock(string? q, int? warehouseId, bool problems = false, int take = 200)
        => Ok(ServiceLocator.BackOffice.FindStock(q, warehouseId, problems, take).Select(ToObject));

    [Authorize(Roles = "Warehouse")]
    [HttpGet("/backoffice/stock/export/{warehouseId:int}")]
    public IActionResult ExportStock(int warehouseId)
        => File(System.Text.Encoding.UTF8.GetBytes(ServiceLocator.BackOffice.ExportStockLedger(warehouseId)), "text/csv", $"stock-{warehouseId}-{DateTime.UtcNow:yyyyMMdd}.csv");

    [Authorize(Roles = "Warehouse")]
    [HttpGet("/backoffice/transfers")]
    public IActionResult Transfers(string? status)
    {
        var model = NewPage("Warehouse transfers", "transfers");
        model.Status = status ?? "";
        model.Rows = ServiceLocator.BackOffice.ListTransfers(status);
        model.Summary = ServiceLocator.BackOffice.Dashboard();
        return View("Console", model);
    }

    [Authorize(Roles = "Warehouse")]
    [HttpGet("/backoffice/transfers/{id}")]
    public IActionResult Transfer(string id)
    {
        var transfer = ServiceLocator.BackOffice.GetTransfer(id);
        if (transfer == null) return NotFound();
        var model = NewPage("Transfer " + id, "transfer");
        model.Reference = id;
        model.Summary = transfer;
        model.Rows = ReadBagList(transfer, "Lines");
        return View("Console", model);
    }

    [Authorize(Roles = "Warehouse")]
    [HttpGet("/api/backoffice/transfers")]
    public IActionResult ApiTransfers(string? status)
        => Ok(ServiceLocator.BackOffice.ListTransfers(status).Select(ToObject));

    [Authorize(Roles = "Warehouse")]
    [ValidateAntiForgeryToken]
    [HttpPost("/backoffice/transfers/create")]
    public IActionResult CreateTransfer(TransferCreateRequest request)
    {
        var result = ServiceLocator.BackOffice.CreateTransfer(request.FromWarehouseId, request.ToWarehouseId, request.Sku, request.Quantity, Operator, request.Notes);
        Flash(result);
        return result.Ok ? RedirectToAction(nameof(Transfer), new { id = result.Id }) : RedirectToAction(nameof(Transfers));
    }

    [Authorize(Roles = "Warehouse")]
    [HttpPost("/api/backoffice/transfers")]
    public IActionResult ApiCreateTransfer([FromBody] TransferCreateRequest request)
    {
        var result = ServiceLocator.BackOffice.CreateTransfer(request.FromWarehouseId, request.ToWarehouseId, request.Sku, request.Quantity, Operator, request.Notes);
        return OperationResponse(result, result.Ok ? 201 : 400);
    }

    [Authorize(Roles = "Warehouse")]
    [ValidateAntiForgeryToken]
    [HttpPost("/backoffice/transfers/{id}/lines")]
    public IActionResult AddTransferLine(string id, TransferLineRequest request)
    {
        var result = ServiceLocator.BackOffice.AddTransferLine(id, request.Sku, request.Quantity);
        Flash(result);
        return RedirectToAction(nameof(Transfer), new { id });
    }

    [Authorize(Roles = "Warehouse")]
    [ValidateAntiForgeryToken]
    [HttpPost("/backoffice/transfers/{id}/dispatch")]
    public IActionResult DispatchTransfer(string id)
    {
        var result = ServiceLocator.BackOffice.DispatchTransfer(id, Operator);
        Flash(result);
        return RedirectToAction(nameof(Transfer), new { id });
    }

    [Authorize(Roles = "Warehouse")]
    [HttpPost("/api/backoffice/transfers/{id}/dispatch")]
    public IActionResult ApiDispatchTransfer(string id)
    {
        var result = ServiceLocator.BackOffice.DispatchTransfer(id, Operator);
        return OperationResponse(result);
    }

    [Authorize(Roles = "Warehouse")]
    [ValidateAntiForgeryToken]
    [HttpPost("/backoffice/transfers/{id}/receive")]
    public IActionResult ReceiveTransfer(string id)
    {
        var result = ServiceLocator.BackOffice.ReceiveTransfer(id, Operator);
        Flash(result);
        return RedirectToAction(nameof(Transfer), new { id });
    }

    [Authorize(Roles = "Warehouse")]
    [HttpPost("/api/backoffice/transfers/{id}/receive")]
    public IActionResult ApiReceiveTransfer(string id)
    {
        var result = ServiceLocator.BackOffice.ReceiveTransfer(id, Operator);
        return OperationResponse(result);
    }

    [Authorize(Roles = "Warehouse")]
    [ValidateAntiForgeryToken]
    [HttpPost("/backoffice/transfers/{id}/cancel")]
    public IActionResult CancelTransfer(string id, string reason)
    {
        var result = ServiceLocator.BackOffice.CancelTransfer(id, Operator, reason ?? "No reason entered");
        Flash(result);
        return RedirectToAction(nameof(Transfer), new { id });
    }

    [Authorize(Roles = "Warehouse")]
    [HttpGet("/backoffice/purchase-orders")]
    public IActionResult PurchaseOrders(string? status)
    {
        var model = NewPage("Purchase orders", "purchase-orders");
        model.Status = status ?? "";
        model.Rows = ServiceLocator.BackOffice.ListPurchaseOrders(status);
        model.Summary = ServiceLocator.BackOffice.Dashboard();
        return View("Console", model);
    }

    [Authorize(Roles = "Warehouse")]
    [HttpGet("/backoffice/purchase-orders/{id}")]
    public IActionResult PurchaseOrder(string id)
    {
        var purchaseOrder = ServiceLocator.BackOffice.GetPurchaseOrder(id);
        if (purchaseOrder == null) return NotFound();
        var model = NewPage("Purchase order " + id, "purchase-order");
        model.Reference = id;
        model.Summary = purchaseOrder;
        model.Rows = ReadBagList(purchaseOrder, "Lines");
        return View("Console", model);
    }

    [Authorize(Roles = "Warehouse")]
    [HttpGet("/api/backoffice/purchase-orders")]
    public IActionResult ApiPurchaseOrders(string? status)
        => Ok(ServiceLocator.BackOffice.ListPurchaseOrders(status).Select(ToObject));

    [Authorize(Roles = "Warehouse")]
    [ValidateAntiForgeryToken]
    [HttpPost("/backoffice/purchase-orders/create")]
    public IActionResult CreatePurchaseOrder(PurchaseOrderCreateRequest request)
    {
        var result = ServiceLocator.BackOffice.CreatePurchaseOrder(request.SupplierCode, request.WarehouseId, request.Sku, request.Quantity, request.UnitCostCents, Operator, request.Notes);
        Flash(result);
        return result.Ok ? RedirectToAction(nameof(PurchaseOrder), new { id = result.Id }) : RedirectToAction(nameof(PurchaseOrders));
    }

    [Authorize(Roles = "Warehouse")]
    [HttpPost("/api/backoffice/purchase-orders")]
    public IActionResult ApiCreatePurchaseOrder([FromBody] PurchaseOrderCreateRequest request)
    {
        var result = ServiceLocator.BackOffice.CreatePurchaseOrder(request.SupplierCode, request.WarehouseId, request.Sku, request.Quantity, request.UnitCostCents, Operator, request.Notes);
        return OperationResponse(result, result.Ok ? 201 : 400);
    }

    [Authorize(Roles = "Warehouse")]
    [ValidateAntiForgeryToken]
    [HttpPost("/backoffice/purchase-orders/{id}/lines")]
    public IActionResult AddPurchaseOrderLine(string id, PurchaseOrderLineRequest request)
    {
        var result = ServiceLocator.BackOffice.AddPurchaseOrderLine(id, request.Sku, request.Quantity, request.UnitCostCents);
        Flash(result);
        return RedirectToAction(nameof(PurchaseOrder), new { id });
    }

    [Authorize(Roles = "Warehouse")]
    [ValidateAntiForgeryToken]
    [HttpPost("/backoffice/purchase-orders/{id}/receive")]
    public IActionResult ReceivePurchaseOrderLine(string id, PurchaseOrderReceiptRequest request)
    {
        var result = ServiceLocator.BackOffice.ReceivePurchaseOrderLine(id, request.LineId, request.Quantity, Operator);
        Flash(result);
        return RedirectToAction(nameof(PurchaseOrder), new { id });
    }

    [Authorize(Roles = "Warehouse")]
    [HttpPost("/api/backoffice/purchase-orders/{id}/receive")]
    public IActionResult ApiReceivePurchaseOrderLine(string id, [FromBody] PurchaseOrderReceiptRequest request)
    {
        var result = ServiceLocator.BackOffice.ReceivePurchaseOrderLine(id, request.LineId, request.Quantity, Operator);
        return OperationResponse(result);
    }

    [Authorize(Roles = "Warehouse")]
    [HttpGet("/backoffice/cycle-counts")]
    public IActionResult CycleCounts(int? warehouseId, string? status)
    {
        var model = NewPage("Cycle counts", "cycle-counts");
        model.WarehouseId = warehouseId;
        model.Status = status ?? "";
        model.Rows = ServiceLocator.BackOffice.ListCycleCounts(warehouseId, status);
        model.Summary = ServiceLocator.BackOffice.Dashboard();
        return View("Console", model);
    }

    [Authorize(Roles = "Warehouse")]
    [ValidateAntiForgeryToken]
    [HttpPost("/backoffice/cycle-counts")]
    public IActionResult PostCycleCount(CycleCountRequest request)
    {
        var result = ServiceLocator.BackOffice.PostCycleCount(request.WarehouseId, request.Sku, request.CountedQty, Operator, request.Comment, request.AutoAdjust);
        Flash(result);
        return RedirectToAction(nameof(CycleCounts), new { warehouseId = request.WarehouseId });
    }

    [Authorize(Roles = "Warehouse")]
    [HttpPost("/api/backoffice/cycle-counts")]
    public IActionResult ApiPostCycleCount([FromBody] CycleCountRequest request)
    {
        var result = ServiceLocator.BackOffice.PostCycleCount(request.WarehouseId, request.Sku, request.CountedQty, Operator, request.Comment, request.AutoAdjust);
        return OperationResponse(result, result.Ok ? 201 : 400);
    }

    [Authorize(Roles = "Support")]
    [HttpGet("/backoffice/cases")]
    public IActionResult Cases(string? status, string? owner)
    {
        var model = NewPage("Operations cases", "cases");
        model.Status = status ?? "";
        model.Query = owner ?? "";
        model.Rows = ServiceLocator.BackOffice.ListCases(status, owner);
        model.Summary = ServiceLocator.BackOffice.Dashboard();
        return View("Console", model);
    }

    [Authorize(Roles = "Support")]
    [HttpGet("/backoffice/cases/{id}")]
    public IActionResult Case(string id)
    {
        var item = ServiceLocator.BackOffice.GetCase(id);
        if (item == null) return NotFound();
        var model = NewPage("Case " + id, "case");
        model.Reference = id;
        model.Summary = item;
        model.Rows = ReadBagList(item, "Notes");
        return View("Console", model);
    }

    [Authorize(Roles = "Support")]
    [HttpGet("/api/backoffice/cases")]
    public IActionResult ApiCases(string? status, string? owner)
        => Ok(ServiceLocator.BackOffice.ListCases(status, owner).Select(ToObject));

    [Authorize(Roles = "Support")]
    [ValidateAntiForgeryToken]
    [HttpPost("/backoffice/cases/create")]
    public IActionResult CreateCase(CaseCreateRequest request)
    {
        var result = ServiceLocator.BackOffice.CreateCase(request.CaseType, request.Reference, request.Priority, request.Owner, request.Summary, Operator);
        Flash(result);
        return result.Ok ? RedirectToAction(nameof(Case), new { id = result.Id }) : RedirectToAction(nameof(Cases));
    }

    [Authorize(Roles = "Support")]
    [HttpPost("/api/backoffice/cases")]
    public IActionResult ApiCreateCase([FromBody] CaseCreateRequest request)
    {
        var result = ServiceLocator.BackOffice.CreateCase(request.CaseType, request.Reference, request.Priority, request.Owner, request.Summary, Operator);
        return OperationResponse(result, result.Ok ? 201 : 400);
    }

    [Authorize(Roles = "Support")]
    [ValidateAntiForgeryToken]
    [HttpPost("/backoffice/cases/{id}/notes")]
    public IActionResult AddCaseNote(string id, string body)
    {
        var result = ServiceLocator.BackOffice.AddCaseNote(id, Operator, body);
        Flash(result);
        return RedirectToAction(nameof(Case), new { id });
    }

    [Authorize(Roles = "Support")]
    [ValidateAntiForgeryToken]
    [HttpPost("/backoffice/cases/{id}/state")]
    public IActionResult ChangeCaseState(string id, string state, string owner)
    {
        var result = ServiceLocator.BackOffice.ChangeCaseState(id, state, owner, Operator);
        Flash(result);
        return RedirectToAction(nameof(Case), new { id });
    }

    [Authorize(Roles = "Support")]
    [HttpPost("/api/backoffice/cases/{id}/state")]
    public IActionResult ApiChangeCaseState(string id, [FromBody] CaseStateRequest request)
    {
        var result = ServiceLocator.BackOffice.ChangeCaseState(id, request.State, request.Owner, Operator);
        return OperationResponse(result);
    }

    [Authorize(Roles = "Support")]
    [HttpGet("/backoffice/diagnostics")]
    public IActionResult Diagnostics()
    {
        var model = NewPage("Legacy diagnostics", "diagnostics");
        model.Rows = ServiceLocator.BackOffice.DatabaseDiagnostics();
        model.SecondaryRows = ServiceLocator.Database.ReadLegacyJobs();
        model.Summary = ServiceLocator.BackOffice.Dashboard(true);
        return View("Console", model);
    }

    [Authorize(Roles = "Support")]
    [HttpGet("/backoffice/diagnostics/snapshot.txt")]
    public IActionResult DownloadSnapshot()
        => File(System.Text.Encoding.UTF8.GetBytes(ServiceLocator.Database.BuildTextSnapshot()), "text/plain", $"carwheel-snapshot-{DateTime.UtcNow:yyyyMMddHHmmss}.txt");

    [Authorize(Roles = "Support")]
    [ValidateAntiForgeryToken]
    [HttpPost("/backoffice/nightly-close")]
    public IActionResult NightlyClose(bool dryRun = true)
    {
        var result = ServiceLocator.BackOffice.RunNightlyClose(dryRun, Operator);
        TempData["Message"] = dryRun ? "Nightly close preview completed." : "Nightly close executed.";
        var model = NewPage("Nightly close result", "nightly-close");
        model.Summary = result;
        model.Rows = ServiceLocator.Database.ReadLegacyJobs();
        return View("Console", model);
    }

    [Authorize(Roles = "Support")]
    [HttpPost("/api/backoffice/nightly-close")]
    public IActionResult ApiNightlyClose([FromQuery] bool dryRun = true)
        => Ok(ToObject(ServiceLocator.BackOffice.RunNightlyClose(dryRun, Operator)));

    private BackOfficePageVm NewPage(string title, string mode) => new()
    {
        Title = title,
        Mode = mode,
        Operator = Operator,
        Role = Role,
        GeneratedUtc = DateTime.UtcNow
    };

    private void Flash(LegacyBackOfficeManager.OperationResult result)
        => TempData[result.Ok ? "Message" : "Error"] = result.Message;

    private IActionResult OperationResponse(LegacyBackOfficeManager.OperationResult result, int successStatus = 200)
        => result.Ok ? StatusCode(successStatus, new { id = result.Id, message = result.Message }) : BadRequest(new { error = result.Message });

    private static List<LegacyDataBag> ReadBagList(LegacyDataBag bag, string key)
        => bag[key] as List<LegacyDataBag> ?? [];

    private static Dictionary<string, object?> ToObject(LegacyDataBag bag)
        => bag.ToDictionary(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, object?> ToObjectDeep(LegacyDataBag bag)
    {
        var result = new Dictionary<string, object?>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in bag)
        {
            result[pair.Key] = pair.Value switch
            {
                LegacyDataBag child => ToObjectDeep(child),
                List<LegacyDataBag> list => list.Select(ToObjectDeep).ToList(),
                _ => pair.Value
            };
        }
        return result;
    }

    public sealed class BackOfficePageVm
    {
        public string Title { get; set; } = "";
        public string Mode { get; set; } = "";
        public string Operator { get; set; } = "";
        public string Role { get; set; } = "";
        public string Query { get; set; } = "";
        public string Status { get; set; } = "";
        public string Reference { get; set; } = "";
        public int? WarehouseId { get; set; }
        public bool OnlyProblems { get; set; }
        public DateTime GeneratedUtc { get; set; }
        public LegacyDataBag? Summary { get; set; }
        public List<LegacyDataBag> Rows { get; set; } = [];
        public List<LegacyDataBag> SecondaryRows { get; set; } = [];
        public List<string> Messages { get; set; } = [];
    }

    public sealed class TransferCreateRequest
    {
        public int FromWarehouseId { get; set; }
        public int ToWarehouseId { get; set; }
        public string Sku { get; set; } = "";
        public int Quantity { get; set; }
        public string Notes { get; set; } = "";
    }

    public sealed class TransferLineRequest
    {
        public string Sku { get; set; } = "";
        public int Quantity { get; set; }
    }

    public sealed class PurchaseOrderCreateRequest
    {
        public string SupplierCode { get; set; } = "";
        public int WarehouseId { get; set; }
        public string Sku { get; set; } = "";
        public int Quantity { get; set; }
        public long UnitCostCents { get; set; }
        public string Notes { get; set; } = "";
    }

    public sealed class PurchaseOrderLineRequest
    {
        public string Sku { get; set; } = "";
        public int Quantity { get; set; }
        public long UnitCostCents { get; set; }
    }

    public sealed class PurchaseOrderReceiptRequest
    {
        public int LineId { get; set; }
        public int Quantity { get; set; }
    }

    public sealed class CycleCountRequest
    {
        public int WarehouseId { get; set; }
        public string Sku { get; set; } = "";
        public int CountedQty { get; set; }
        public string Comment { get; set; } = "";
        public bool AutoAdjust { get; set; }
    }

    public sealed class CaseCreateRequest
    {
        public string CaseType { get; set; } = "OTHER";
        public string Reference { get; set; } = "";
        public string Priority { get; set; } = "NORMAL";
        public string Owner { get; set; } = "support";
        public string Summary { get; set; } = "";
    }

    public sealed class CaseStateRequest
    {
        public string State { get; set; } = "OPEN";
        public string Owner { get; set; } = "support";
    }
}
