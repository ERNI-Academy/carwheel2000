#!/usr/bin/env python3
"""Generate the regional operations estate.

The generated files are committed source code. They originate from a conversion
programme in which country- and department-specific scripts were translated to C#
independently. Run this script only when changing the shared module source shape.
"""

from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "src" / "CarWheel2000" / "RegionalModules" / "Generated"

REGIONS = [
    ("ESN", "Spain North"),
    ("ESC", "Spain Central"),
    ("ESE", "Spain East"),
    ("ESS", "Spain South"),
    ("PRT", "Portugal"),
    ("FRS", "France South"),
    ("BNL", "Benelux"),
    ("DACH", "DACH"),
    ("ITA", "Italy"),
    ("NRD", "Nordics"),
    ("UKI", "UK and Ireland"),
    ("EXP", "Export Markets"),
]

AREAS = [
    ("DCR", "DealerCredit", "Dealer credit desk"),
    ("REP", "Replenishment", "Store replenishment"),
    ("SCL", "SupplierClaims", "Supplier claims"),
    ("PRO", "PriceOverrides", "Price overrides"),
    ("FLC", "FleetContracts", "Fleet contracts"),
    ("CUS", "CustomsManifests", "Customs manifests"),
    ("RTI", "ReturnsInspection", "Returns inspection"),
    ("ALB", "AllocationBoard", "Allocation board"),
    ("COM", "SalesCommission", "Sales commission"),
    ("WAR", "WarrantyRecovery", "Warranty recovery"),
    ("DEB", "DealerBonuses", "Dealer bonus settlement"),
    ("FRG", "FreightRecovery", "Freight recovery"),
]

OPERATIONS = [
    ("create", "Create record", "Staff", False, "Create a new local work record using regional defaults."),
    ("import-batch", "Import batch", "Warehouse", False, "Emulate the fixed-width overnight file importer."),
    ("validate", "Validate", "Staff", False, "Run the old mandatory-field and amount checks."),
    ("approve", "Approve", "Support", False, "Approve the latest or selected record."),
    ("reject", "Reject", "Support", True, "Reject the record without undoing earlier side effects."),
    ("hold", "Place on hold", "Staff", False, "Move work to the regional hold queue."),
    ("release-hold", "Release hold", "Staff", False, "Return held work to validated state."),
    ("allocate-stock", "Allocate stock", "Warehouse", True, "Reserve inventory using this module's copied availability rule."),
    ("attach-sku", "Attach SKU", "Warehouse", False, "Replace the SKU stored on the selected work record."),
    ("adjust-quantity", "Adjust quantity", "Warehouse", True, "Overwrite quantity without replaying allocation."),
    ("recalculate", "Recalculate", "Staff", False, "Recalculate amount from the current wheel list price."),
    ("apply-fee", "Apply regional fee", "Support", False, "Add the hard-coded regional administration fee."),
    ("apply-discount", "Apply discount", "Support", False, "Apply the regional integer percentage discount."),
    ("split", "Split record", "Staff", True, "Copy part of the quantity into another record."),
    ("merge", "Merge records", "Staff", True, "Merge the last two compatible records."),
    ("escalate", "Escalate", "Support", False, "Move work to the escalation queue and append a note."),
    ("settle", "Settle", "Support", True, "Mark the financial work as settled."),
    ("close", "Close", "Staff", True, "Close the selected record."),
    ("reopen", "Reopen", "Support", True, "Reopen closed work without restoring linked state."),
    ("cancel", "Cancel", "Support", True, "Cancel work; stock allocations are not reversed."),
    ("add-note", "Append note", "Staff", False, "Append operator text to the pipe-delimited payload."),
    ("change-owner", "Change owner", "Staff", False, "Overwrite the record operator field."),
    ("set-setting", "Set local setting", "Support", True, "Change a module-specific untyped setting."),
    ("reconcile", "Reconcile totals", "Staff", False, "Compare module totals with journal totals."),
    ("snapshot-stock", "Snapshot low stock", "Warehouse", False, "Copy a low-stock row into this module's work table."),
    ("purge-preview", "Preview purge", "Support", False, "Count old closed rows using the local retention setting."),
]

TRANSITIONS = [
    ("Validate", "VALIDATED", "VALIDATE", "Records marked validated."),
    ("Approve", "APPROVED", "APPROVE", "Records approved."),
    ("Reject", "REJECTED", "REJECT", "Records rejected."),
    ("Hold", "HOLD", "HOLD", "Records placed on hold."),
    ("ReleaseHold", "VALIDATED", "RELEASE_HOLD", "Held records released."),
    ("Escalate", "ESCALATED", "ESCALATE", "Records escalated."),
    ("Settle", "SETTLED", "SETTLE", "Records settled."),
    ("Close", "CLOSED", "CLOSE", "Records closed."),
    ("Reopen", "OPEN", "REOPEN", "Records reopened."),
    ("Cancel", "CANCELLED", "CANCEL", "Records cancelled."),
]


def descriptors():
    lines = []
    for code, caption, role, dangerous, hint in OPERATIONS:
        lines.append(
            f'        new("{code}", "{caption}", "{role}", {str(dangerous).lower()}, "{hint}"),'
        )
    return "\n".join(lines)


def switch_cases():
    mapping = {
        "create": "CreateRecord",
        "import-batch": "ImportBatch",
        "validate": "Validate",
        "approve": "Approve",
        "reject": "Reject",
        "hold": "Hold",
        "release-hold": "ReleaseHold",
        "allocate-stock": "AllocateStock",
        "attach-sku": "AttachSku",
        "adjust-quantity": "AdjustQuantity",
        "recalculate": "Recalculate",
        "apply-fee": "ApplyFee",
        "apply-discount": "ApplyDiscount",
        "split": "Split",
        "merge": "Merge",
        "escalate": "Escalate",
        "settle": "Settle",
        "close": "Close",
        "reopen": "Reopen",
        "cancel": "Cancel",
        "add-note": "AddNote",
        "change-owner": "ChangeOwner",
        "set-setting": "SetSetting",
        "reconcile": "Reconcile",
        "snapshot-stock": "SnapshotStock",
        "purge-preview": "PurgePreview",
    }
    return "\n".join(f'            "{code}" => {method}(input, operatorName),' for code, method in mapping.items())


def transition_methods():
    blocks = []
    for method, status, event, message in TRANSITIONS:
        blocks.append(
            f'''    private LegacyDataBag {method}(IReadOnlyDictionary<string, string?> input, string operatorName)
    {{
        var id = TargetId(input);
        if (id == 0) return Answer("ERROR", 0, "No work record exists for this module.", 0);
        var before = Convert.ToString(LegacySql.One(_database,
            "SELECT Status FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module",
            ("$id", id), ("$module", Code))) ?? "MISSING";
        var note = Text(input, "note", "{event.lower()} through regional workstation");
        var affected = LegacySql.Run(_database, """
            UPDATE LegacyModuleRecords SET Status='{status}',Payload=Payload || '|{event}:' || $note,UpdatedUtc=$now,Operator=$operator
            WHERE Id=$id AND ModuleCode=$module;
            INSERT INTO LegacyModuleEvents(ModuleCode,RecordId,EventType,OldStatus,NewStatus,AmountCents,Quantity,Message,CreatedUtc,Operator)
            SELECT $module,$id,'{event}',$before,'{status}',AmountCents,Quantity,$note,$now,$operator
            FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module;
            """, ("$id", id), ("$module", Code), ("$before", before), ("$note", note),
            ("$now", DateTime.UtcNow.ToString("O")), ("$operator", operatorName));
        _lastOperation = "{event}";
        _lastOperationUtc = DateTime.UtcNow;
        _audit.Write("regional-{event.lower()}", Code + " record " + id + " by " + operatorName);
        return Answer("OK", Math.Max(0, affected / 2), "{message}", id);
    }}'''
        )
    return "\n\n".join(blocks)


TEMPLATE = r'''// <auto-generated>
// Generated by tools/generate_regional_modules.py.
// This committed repetition represents independently converted regional scripts.
// </auto-generated>
#nullable enable
using System.Text;
using CarWheel2000.Legacy;

namespace CarWheel2000.RegionalModules.Generated;

public sealed class __CLASS__ : ILegacyRegionalModule
{
    private readonly LegacyDatabase _database;
    private readonly LegacyAudit _audit;
    private readonly int _moduleNumber = __NUMBER__;
    private readonly int _regionalFeeCents = __FEE__;
    private readonly int _discountPercent = __DISCOUNT__;
    private readonly int _retentionDays = __RETENTION__;
    private static readonly object WorkGate = new();
    private static readonly Dictionary<string, long> RememberedTotals = new(StringComparer.OrdinalIgnoreCase);
    private static string _lastOperation = "NEVER";
    private static DateTime _lastOperationUtc = DateTime.MinValue;
    private const string DefaultSku = "__SKU__";
    private const int DefaultWarehouse = __WAREHOUSE__;

    public __CLASS__(LegacyDatabase database, LegacyAudit audit)
    {
        _database = database;
        _audit = audit;
    }

    public string Code => "__CODE__";
    public string Name => "__NAME__";
    public string Region => "__REGION__";
    public string BusinessArea => "__AREA__";
    public int Revision => __REVISION__;

    public IReadOnlyList<LegacyOperationDescriptor> Operations { get; } = new List<LegacyOperationDescriptor>
    {
__DESCRIPTORS__
    };

    public LegacyDataBag Dashboard()
    {
        var result = new LegacyDataBag();
        var statuses = LegacySql.Rows(_database, """
            SELECT Status,COUNT(*) Records,COALESCE(SUM(AmountCents),0) AmountCents,COALESCE(SUM(Quantity),0) Quantity
            FROM LegacyModuleRecords WHERE ModuleCode=$module GROUP BY Status ORDER BY Status
            """, ("$module", Code));
        var totalRecords = statuses.Sum(x => x.Number("Records"));
        var totalAmount = statuses.Sum(x => x.Long("AmountCents"));
        var totalQuantity = statuses.Sum(x => x.Number("Quantity"));
        var openRecords = statuses.Where(x => x.Text("Status") is not "CLOSED" and not "CANCELLED" and not "SETTLED").Sum(x => x.Number("Records"));
        var errorRecords = statuses.Where(x => x.Text("Status") is "ERROR" or "REJECTED" or "ESCALATED").Sum(x => x.Number("Records"));
        var runs = Convert.ToInt32(LegacySql.One(_database,
            "SELECT COUNT(*) FROM LegacyModuleRuns WHERE ModuleCode=$module", ("$module", Code)) ?? 0);
        var events = Convert.ToInt32(LegacySql.One(_database,
            "SELECT COUNT(*) FROM LegacyModuleEvents WHERE ModuleCode=$module", ("$module", Code)) ?? 0);
        var settings = Convert.ToInt32(LegacySql.One(_database,
            "SELECT COUNT(*) FROM LegacyModuleSettings WHERE ModuleCode=$module", ("$module", Code)) ?? 0);
        result.Put("Code", Code);
        result.Put("Revision", Revision);
        result.Put("Records", totalRecords);
        result.Put("Open", openRecords);
        result.Put("Errors", errorRecords);
        result.Put("AmountCents", totalAmount);
        result.Put("Quantity", totalQuantity);
        result.Put("Runs", runs);
        result.Put("Events", events);
        result.Put("Settings", settings);
        result.Put("FeeCents", _regionalFeeCents);
        result.Put("DiscountPercent", _discountPercent);
        result.Put("RetentionDays", _retentionDays);
        result.Put("DefaultWarehouse", DefaultWarehouse);
        result.Put("LastOperation", _lastOperation);
        result.Put("LastOperationUtc", _lastOperationUtc == DateTime.MinValue ? "never" : _lastOperationUtc.ToString("O"));
        result.Put("StatusBuckets", statuses);
        RememberedTotals[Code] = totalAmount;
        return result;
    }

    public List<LegacyDataBag> Search(string? term, string? status, int take)
    {
        term = (term ?? "").Trim();
        status = (status ?? "").Trim().ToUpperInvariant();
        take = Math.Clamp(take, 1, 500);
        return LegacySql.Rows(_database, """
            SELECT Id,ModuleCode,RecordType,ExternalRef,Status,AmountCents,Quantity,WarehouseId,Sku,CustomerEmail,
                   Payload,CreatedUtc,UpdatedUtc,Operator
            FROM LegacyModuleRecords
            WHERE ModuleCode=$module
              AND ($term='' OR ExternalRef LIKE '%' || $term || '%' OR Sku LIKE '%' || $term || '%' OR CustomerEmail LIKE '%' || $term || '%' OR Payload LIKE '%' || $term || '%')
              AND ($status='' OR Status=$status)
            ORDER BY UpdatedUtc DESC,Id DESC LIMIT $take
            """, ("$module", Code), ("$term", term), ("$status", status), ("$take", take));
    }

    public LegacyDataBag Execute(string operation, IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        operation = (operation ?? "").Trim().ToLowerInvariant();
        return operation switch
        {
__SWITCH__
            _ => throw new InvalidOperationException("Unknown regional operation: " + operation)
        };
    }

    public string Export(string? status)
    {
        var rows = Search(null, status, 500);
        var csv = new StringBuilder("Module,Id,Type,ExternalRef,Status,AmountCents,Quantity,Warehouse,Sku,Customer,UpdatedUtc,Operator,Payload\r\n");
        foreach (var row in rows)
        {
            csv.Append(Csv(Code)).Append(',');
            csv.Append(row.Number("Id")).Append(',');
            csv.Append(Csv(row.Text("RecordType"))).Append(',');
            csv.Append(Csv(row.Text("ExternalRef"))).Append(',');
            csv.Append(Csv(row.Text("Status"))).Append(',');
            csv.Append(row.Long("AmountCents")).Append(',');
            csv.Append(row.Number("Quantity")).Append(',');
            csv.Append(row.Number("WarehouseId")).Append(',');
            csv.Append(Csv(row.Text("Sku"))).Append(',');
            csv.Append(Csv(row.Text("CustomerEmail"))).Append(',');
            csv.Append(Csv(row.Text("UpdatedUtc"))).Append(',');
            csv.Append(Csv(row.Text("Operator"))).Append(',');
            csv.Append(Csv(row.Text("Payload"))).Append("\r\n");
        }
        return csv.ToString();
    }

    private LegacyDataBag CreateRecord(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var reference = Text(input, "reference", Code + "-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss"));
        var sku = Text(input, "sku", DefaultSku).ToUpperInvariant();
        var warehouse = Number(input, "warehouseId", DefaultWarehouse);
        var quantity = Math.Clamp(Number(input, "quantity", 1), 1, 9999);
        var amount = Math.Max(0, Long(input, "amountCents", 10000 + _moduleNumber * 17));
        var customer = Text(input, "customerEmail", "regional-customer@carwheel2000.eu");
        var note = Text(input, "note", "Created in converted module revision " + Revision);
        var now = DateTime.UtcNow.ToString("O");
        var affected = LegacySql.Run(_database, """
            INSERT INTO LegacyModuleRecords(ModuleCode,RecordType,ExternalRef,Status,AmountCents,Quantity,WarehouseId,Sku,CustomerEmail,Payload,CreatedUtc,UpdatedUtc,Operator)
            VALUES($module,$type,$reference,'OPEN',$amount,$quantity,$warehouse,$sku,$customer,$payload,$now,$now,$operator)
            """, ("$module", Code), ("$type", BusinessArea), ("$reference", reference),
            ("$amount", amount), ("$quantity", quantity), ("$warehouse", warehouse), ("$sku", sku),
            ("$customer", customer), ("$payload", note), ("$now", now), ("$operator", operatorName));
        var id = Convert.ToInt32(LegacySql.One(_database,
            "SELECT COALESCE(MAX(Id),0) FROM LegacyModuleRecords WHERE ModuleCode=$module",
            ("$module", Code)) ?? 0);
        LegacySql.Run(_database, """
            INSERT INTO LegacyModuleEvents(ModuleCode,RecordId,EventType,OldStatus,NewStatus,AmountCents,Quantity,Message,CreatedUtc,Operator)
            VALUES($module,$id,'CREATE','','OPEN',$amount,$quantity,$message,$now,$operator)
            """, ("$module", Code), ("$id", id), ("$amount", amount), ("$quantity", quantity),
            ("$message", note), ("$now", now), ("$operator", operatorName));
        _lastOperation = "CREATE";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer("OK", affected, "Regional work record created.", id);
    }

    private LegacyDataBag ImportBatch(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var baseReference = Text(input, "reference", "BATCH-" + DateTime.UtcNow.ToString("yyyyMMddHHmm"));
        var sku = Text(input, "sku", DefaultSku).ToUpperInvariant();
        var warehouse = Number(input, "warehouseId", DefaultWarehouse);
        var quantity = Math.Clamp(Number(input, "quantity", 4), 1, 100);
        var amount = Math.Max(0, Long(input, "amountCents", 25000));
        var imported = 0;
        for (var line = 1; line <= 5; line++)
        {
            var now = DateTime.UtcNow.AddMilliseconds(line).ToString("O");
            imported += LegacySql.Run(_database, """
                INSERT INTO LegacyModuleRecords(ModuleCode,RecordType,ExternalRef,Status,AmountCents,Quantity,WarehouseId,Sku,CustomerEmail,Payload,CreatedUtc,UpdatedUtc,Operator)
                VALUES($module,'IMPORT',$reference,'IMPORTED',$amount,$quantity,$warehouse,$sku,'batch@carwheel2000.eu',$payload,$now,$now,$operator)
                """, ("$module", Code), ("$reference", baseReference + "-" + line.ToString("00")),
                ("$amount", amount + line * _moduleNumber), ("$quantity", quantity), ("$warehouse", warehouse),
                ("$sku", sku), ("$payload", "fixed-width-line=" + line + "|source=REGIONAL.DAT"),
                ("$now", now), ("$operator", operatorName));
        }
        _lastOperation = "IMPORT_BATCH";
        _lastOperationUtc = DateTime.UtcNow;
        _audit.Write("regional-import", Code + " imported " + imported + " rows by " + operatorName);
        return Answer("OK", imported, "Fixed-width batch imported.", TargetId(input));
    }

__TRANSITIONS__

    private LegacyDataBag AllocateStock(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var id = TargetId(input);
        if (id == 0) return Answer("ERROR", 0, "No record is available to allocate.", 0);
        var row = LegacySql.Rows(_database,
            "SELECT Sku,WarehouseId,Quantity,Status,AmountCents FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module",
            ("$id", id), ("$module", Code)).FirstOrDefault();
        if (row == null) return Answer("ERROR", 0, "Selected record was not found.", id);
        var sku = row.Text("Sku", DefaultSku);
        var warehouse = row.Number("WarehouseId", DefaultWarehouse);
        var quantity = Math.Max(1, row.Number("Quantity", 1));
        var available = Convert.ToInt32(LegacySql.One(_database,
            "SELECT COALESCE(MAX(OnHand-Reserved),0) FROM Stock WHERE WheelSku=$sku AND WarehouseId=$warehouse",
            ("$sku", sku), ("$warehouse", warehouse)) ?? 0);
        if (available < quantity) return Answer("ERROR", 0, "Regional allocation says insufficient stock: " + available, id);
        var now = DateTime.UtcNow.ToString("O");
        var affected = LegacySql.Run(_database, """
            UPDATE Stock SET Reserved=Reserved+$quantity,LastUpdatedUtc=$now WHERE WheelSku=$sku AND WarehouseId=$warehouse;
            UPDATE LegacyModuleRecords SET Status='ALLOCATED',UpdatedUtc=$now,Operator=$operator WHERE Id=$id AND ModuleCode=$module;
            INSERT INTO LegacyModuleEvents(ModuleCode,RecordId,EventType,OldStatus,NewStatus,AmountCents,Quantity,Message,CreatedUtc,Operator)
            VALUES($module,$id,'ALLOCATE',$before,'ALLOCATED',$amount,$quantity,$message,$now,$operator);
            """, ("$quantity", quantity), ("$now", now), ("$sku", sku), ("$warehouse", warehouse),
            ("$operator", operatorName), ("$id", id), ("$module", Code), ("$before", row.Text("Status")),
            ("$amount", row.Long("AmountCents")), ("$message", "Allocated by copied regional rule"));
        _lastOperation = "ALLOCATE";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer("OK", affected, "Stock allocated. Cancellation does not automatically release it.", id);
    }

    private LegacyDataBag AttachSku(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var id = TargetId(input);
        var sku = Text(input, "sku", DefaultSku).ToUpperInvariant();
        var exists = Convert.ToInt32(LegacySql.One(_database,
            "SELECT COUNT(*) FROM Wheels WHERE Sku=$sku", ("$sku", sku)) ?? 0);
        if (exists == 0) return Answer("ERROR", 0, "Wheel SKU does not exist.", id);
        var before = Convert.ToString(LegacySql.One(_database,
            "SELECT Sku FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module", ("$id", id), ("$module", Code))) ?? "";
        var affected = LegacySql.Run(_database, """
            UPDATE LegacyModuleRecords SET Sku=$sku,Payload=Payload || '|SKU:' || $before || '->' || $sku,UpdatedUtc=$now,Operator=$operator
            WHERE Id=$id AND ModuleCode=$module;
            INSERT INTO LegacyModuleEvents(ModuleCode,RecordId,EventType,OldStatus,NewStatus,AmountCents,Quantity,Message,CreatedUtc,Operator)
            SELECT $module,$id,'ATTACH_SKU',Status,Status,AmountCents,Quantity,$message,$now,$operator FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module;
            """, ("$sku", sku), ("$before", before), ("$now", DateTime.UtcNow.ToString("O")),
            ("$operator", operatorName), ("$id", id), ("$module", Code), ("$message", "SKU changed from " + before + " to " + sku));
        _lastOperation = "ATTACH_SKU";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer("OK", Math.Max(0, affected / 2), "SKU attached to record.", id);
    }

    private LegacyDataBag AdjustQuantity(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var id = TargetId(input);
        var quantity = Math.Clamp(Number(input, "quantity", 1), 0, 9999);
        var before = Convert.ToInt32(LegacySql.One(_database,
            "SELECT COALESCE(Quantity,0) FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module", ("$id", id), ("$module", Code)) ?? 0);
        var affected = LegacySql.Run(_database, """
            UPDATE LegacyModuleRecords SET Quantity=$quantity,Payload=Payload || '|QTY:' || $before || '->' || $quantity,UpdatedUtc=$now,Operator=$operator WHERE Id=$id AND ModuleCode=$module;
            INSERT INTO LegacyModuleEvents(ModuleCode,RecordId,EventType,OldStatus,NewStatus,AmountCents,Quantity,Message,CreatedUtc,Operator)
            SELECT $module,$id,'ADJUST_QUANTITY',Status,Status,AmountCents,$quantity,$message,$now,$operator FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module;
            """, ("$quantity", quantity), ("$before", before), ("$now", DateTime.UtcNow.ToString("O")),
            ("$operator", operatorName), ("$id", id), ("$module", Code), ("$message", "Quantity overwritten without replaying allocation"));
        _lastOperation = "ADJUST_QUANTITY";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer("OK", Math.Max(0, affected / 2), "Quantity overwritten.", id);
    }

    private LegacyDataBag Recalculate(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var id = TargetId(input);
        var row = LegacySql.Rows(_database,
            "SELECT Sku,Quantity,AmountCents,Status FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module",
            ("$id", id), ("$module", Code)).FirstOrDefault();
        if (row == null) return Answer("ERROR", 0, "No record is available to recalculate.", id);
        var listPrice = Convert.ToInt64(LegacySql.One(_database,
            "SELECT COALESCE(PriceCents,0) FROM Wheels WHERE Sku=$sku", ("$sku", row.Text("Sku", DefaultSku))) ?? 0L);
        var newAmount = listPrice * Math.Max(1, row.Number("Quantity"));
        newAmount += _regionalFeeCents;
        newAmount -= newAmount * _discountPercent / 100;
        var now = DateTime.UtcNow.ToString("O");
        var affected = LegacySql.Run(_database, """
            UPDATE LegacyModuleRecords SET AmountCents=$amount,Payload=Payload || '|RECALC:' || $old || '->' || $amount,UpdatedUtc=$now,Operator=$operator WHERE Id=$id AND ModuleCode=$module;
            INSERT INTO LegacyModuleEvents(ModuleCode,RecordId,EventType,OldStatus,NewStatus,AmountCents,Quantity,Message,CreatedUtc,Operator)
            VALUES($module,$id,'RECALCULATE',$status,$status,$amount,$quantity,'List price plus local fee less local discount',$now,$operator);
            """, ("$amount", newAmount), ("$old", row.Long("AmountCents")), ("$now", now), ("$operator", operatorName),
            ("$id", id), ("$module", Code), ("$status", row.Text("Status")), ("$quantity", row.Number("Quantity")));
        RememberedTotals[Code] = newAmount;
        _lastOperation = "RECALCULATE";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer("OK", Math.Max(0, affected / 2), "Amount recalculated using regional formula.", id).Put("AmountCents", newAmount);
    }

    private LegacyDataBag ApplyFee(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var id = TargetId(input);
        var fee = Math.Max(0, Long(input, "amountCents", _regionalFeeCents));
        var now = DateTime.UtcNow.ToString("O");
        var affected = LegacySql.Run(_database, """
            UPDATE LegacyModuleRecords SET AmountCents=AmountCents+$fee,Payload=Payload || '|FEE:' || $fee,UpdatedUtc=$now,Operator=$operator WHERE Id=$id AND ModuleCode=$module;
            INSERT INTO LegacyModuleEvents(ModuleCode,RecordId,EventType,OldStatus,NewStatus,AmountCents,Quantity,Message,CreatedUtc,Operator)
            SELECT $module,$id,'APPLY_FEE',Status,Status,AmountCents,Quantity,'Regional fee applied',$now,$operator FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module;
            """, ("$fee", fee), ("$now", now), ("$operator", operatorName), ("$id", id), ("$module", Code));
        _lastOperation = "APPLY_FEE";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer("OK", Math.Max(0, affected / 2), "Regional fee applied.", id).Put("FeeCents", fee);
    }

    private LegacyDataBag ApplyDiscount(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var id = TargetId(input);
        var percent = Math.Clamp(Number(input, "quantity", _discountPercent), 0, 80);
        var oldAmount = Convert.ToInt64(LegacySql.One(_database,
            "SELECT COALESCE(AmountCents,0) FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module", ("$id", id), ("$module", Code)) ?? 0L);
        var discount = oldAmount * percent / 100;
        var now = DateTime.UtcNow.ToString("O");
        var affected = LegacySql.Run(_database, """
            UPDATE LegacyModuleRecords SET AmountCents=MAX(0,AmountCents-$discount),Payload=Payload || '|DISCOUNT:' || $percent || '%',UpdatedUtc=$now,Operator=$operator WHERE Id=$id AND ModuleCode=$module;
            INSERT INTO LegacyModuleEvents(ModuleCode,RecordId,EventType,OldStatus,NewStatus,AmountCents,Quantity,Message,CreatedUtc,Operator)
            SELECT $module,$id,'APPLY_DISCOUNT',Status,Status,AmountCents,Quantity,$message,$now,$operator FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module;
            """, ("$discount", discount), ("$percent", percent), ("$now", now), ("$operator", operatorName),
            ("$id", id), ("$module", Code), ("$message", "Integer discount " + percent + "%"));
        _lastOperation = "APPLY_DISCOUNT";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer("OK", Math.Max(0, affected / 2), "Regional discount applied.", id).Put("DiscountCents", discount);
    }

    private LegacyDataBag Split(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var id = TargetId(input);
        var source = LegacySql.Rows(_database, "SELECT * FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module", ("$id", id), ("$module", Code)).FirstOrDefault();
        if (source == null) return Answer("ERROR", 0, "Source record was not found.", id);
        var splitQuantity = Math.Clamp(Number(input, "quantity", 1), 1, Math.Max(1, source.Number("Quantity") - 1));
        if (source.Number("Quantity") < 2) return Answer("ERROR", 0, "Quantity is too small to split.", id);
        var splitAmount = source.Long("AmountCents") * splitQuantity / source.Number("Quantity");
        var now = DateTime.UtcNow.ToString("O");
        LegacySql.Run(_database, "UPDATE LegacyModuleRecords SET Quantity=Quantity-$qty,AmountCents=AmountCents-$amount,UpdatedUtc=$now,Operator=$operator WHERE Id=$id AND ModuleCode=$module",
            ("$qty", splitQuantity), ("$amount", splitAmount), ("$now", now), ("$operator", operatorName), ("$id", id), ("$module", Code));
        LegacySql.Run(_database, """
            INSERT INTO LegacyModuleRecords(ModuleCode,RecordType,ExternalRef,Status,AmountCents,Quantity,WarehouseId,Sku,CustomerEmail,Payload,CreatedUtc,UpdatedUtc,Operator)
            VALUES($module,$type,$reference,'OPEN',$amount,$quantity,$warehouse,$sku,$customer,$payload,$now,$now,$operator)
            """, ("$module", Code), ("$type", source.Text("RecordType")), ("$reference", source.Text("ExternalRef") + "-SPLIT"),
            ("$amount", splitAmount), ("$quantity", splitQuantity), ("$warehouse", source.Number("WarehouseId")),
            ("$sku", source.Text("Sku")), ("$customer", source.Text("CustomerEmail")), ("$payload", source.Text("Payload") + "|SPLIT_FROM:" + id),
            ("$now", now), ("$operator", operatorName));
        var newId = Convert.ToInt32(LegacySql.One(_database, "SELECT MAX(Id) FROM LegacyModuleRecords WHERE ModuleCode=$module", ("$module", Code)) ?? 0);
        AddEvent(newId, "SPLIT", source.Text("Status"), "OPEN", splitAmount, splitQuantity, "Split from " + id, operatorName);
        _lastOperation = "SPLIT";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer("OK", 2, "Record split into a second work item.", newId).Put("SourceId", id);
    }

    private LegacyDataBag Merge(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var candidates = LegacySql.Rows(_database, "SELECT Id,Status,AmountCents,Quantity,Sku FROM LegacyModuleRecords WHERE ModuleCode=$module AND Status NOT IN ('CLOSED','CANCELLED') ORDER BY Id DESC LIMIT 2", ("$module", Code));
        if (candidates.Count < 2) return Answer("ERROR", 0, "Two open records are required for merge.", 0);
        var target = candidates[0];
        var source = candidates[1];
        if (!target.Text("Sku").Equals(source.Text("Sku"), StringComparison.OrdinalIgnoreCase)) return Answer("ERROR", 0, "Only records with the same SKU can merge.", target.Number("Id"));
        var now = DateTime.UtcNow.ToString("O");
        var affected = LegacySql.Run(_database, """
            UPDATE LegacyModuleRecords SET AmountCents=AmountCents+$amount,Quantity=Quantity+$quantity,Payload=Payload || '|MERGED:' || $source,UpdatedUtc=$now,Operator=$operator WHERE Id=$target AND ModuleCode=$module;
            UPDATE LegacyModuleRecords SET Status='MERGED',Payload=Payload || '|MERGED_INTO:' || $target,UpdatedUtc=$now,Operator=$operator WHERE Id=$source AND ModuleCode=$module;
            """, ("$amount", source.Long("AmountCents")), ("$quantity", source.Number("Quantity")), ("$source", source.Number("Id")),
            ("$now", now), ("$operator", operatorName), ("$target", target.Number("Id")), ("$module", Code));
        AddEvent(target.Number("Id"), "MERGE", target.Text("Status"), target.Text("Status"), source.Long("AmountCents"), source.Number("Quantity"), "Merged source " + source.Number("Id"), operatorName);
        _lastOperation = "MERGE";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer("OK", affected, "Last two compatible records merged.", target.Number("Id")).Put("MergedId", source.Number("Id"));
    }

    private LegacyDataBag AddNote(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var id = TargetId(input);
        var note = Text(input, "note", "No note entered").Replace("|", "/");
        var now = DateTime.UtcNow.ToString("O");
        var affected = LegacySql.Run(_database, """
            UPDATE LegacyModuleRecords SET Payload=Payload || '|NOTE[' || $operator || ']:' || $note,UpdatedUtc=$now,Operator=$operator WHERE Id=$id AND ModuleCode=$module;
            INSERT INTO LegacyModuleEvents(ModuleCode,RecordId,EventType,OldStatus,NewStatus,AmountCents,Quantity,Message,CreatedUtc,Operator)
            SELECT $module,$id,'NOTE',Status,Status,AmountCents,Quantity,$note,$now,$operator FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module;
            """, ("$operator", operatorName), ("$note", note), ("$now", now), ("$id", id), ("$module", Code));
        _lastOperation = "ADD_NOTE";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer("OK", Math.Max(0, affected / 2), "Note appended to pipe-delimited payload.", id);
    }

    private LegacyDataBag ChangeOwner(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var id = TargetId(input);
        var owner = Text(input, "note", operatorName).Trim().ToLowerInvariant();
        if (owner.Length == 0) owner = "unassigned";
        var previous = Convert.ToString(LegacySql.One(_database,
            "SELECT Operator FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module", ("$id", id), ("$module", Code))) ?? "";
        var affected = LegacySql.Run(_database, """
            UPDATE LegacyModuleRecords SET Operator=$owner,Payload=Payload || '|OWNER:' || $previous || '->' || $owner,UpdatedUtc=$now WHERE Id=$id AND ModuleCode=$module;
            INSERT INTO LegacyModuleEvents(ModuleCode,RecordId,EventType,OldStatus,NewStatus,AmountCents,Quantity,Message,CreatedUtc,Operator)
            SELECT $module,$id,'OWNER',Status,Status,AmountCents,Quantity,$message,$now,$actor FROM LegacyModuleRecords WHERE Id=$id AND ModuleCode=$module;
            """, ("$owner", owner), ("$previous", previous), ("$now", DateTime.UtcNow.ToString("O")),
            ("$id", id), ("$module", Code), ("$message", "Owner " + previous + " -> " + owner), ("$actor", operatorName));
        _lastOperation = "CHANGE_OWNER";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer("OK", Math.Max(0, affected / 2), "Record owner overwritten.", id).Put("Owner", owner);
    }

    private LegacyDataBag SetSetting(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var key = Text(input, "reference", "LocalThreshold").Replace(" ", "");
        var value = Text(input, "note", Long(input, "amountCents", _regionalFeeCents).ToString());
        var comment = "Changed through " + Code + " converted workstation";
        var affected = LegacySql.Run(_database, """
            INSERT INTO LegacyModuleSettings(ModuleCode,SettingKey,SettingValue,ChangedUtc,ChangedBy,Comment)
            VALUES($module,$key,$value,$now,$operator,$comment)
            ON CONFLICT(ModuleCode,SettingKey) DO UPDATE SET SettingValue=$value,ChangedUtc=$now,ChangedBy=$operator,Comment=$comment
            """, ("$module", Code), ("$key", key), ("$value", value), ("$now", DateTime.UtcNow.ToString("O")),
            ("$operator", operatorName), ("$comment", comment));
        _lastOperation = "SET_SETTING";
        _lastOperationUtc = DateTime.UtcNow;
        _audit.Write("regional-setting", Code + "/" + key + "=" + value + " by " + operatorName);
        return Answer("OK", affected, "Untyped local setting saved.", 0).Put("Key", key).Put("Value", value);
    }

    private LegacyDataBag Reconcile(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var current = Convert.ToInt64(LegacySql.One(_database,
            "SELECT COALESCE(SUM(AmountCents),0) FROM LegacyModuleRecords WHERE ModuleCode=$module AND Status NOT IN ('CANCELLED','MERGED')",
            ("$module", Code)) ?? 0L);
        var journal = Convert.ToInt64(LegacySql.One(_database,
            "SELECT COALESCE(SUM(AmountCents),0) FROM LegacyModuleEvents WHERE ModuleCode=$module AND EventType IN ('CREATE','APPLY_FEE','RECALCULATE')",
            ("$module", Code)) ?? 0L);
        var remembered = RememberedTotals.TryGetValue(Code, out var value) ? value : 0L;
        var variance = current - journal;
        var note = "current=" + current + "|journal=" + journal + "|remembered=" + remembered + "|variance=" + variance;
        LegacySql.Run(_database, """
            INSERT INTO LegacyModuleRuns(ModuleCode,Operation,Operator,StartedUtc,CompletedUtc,Status,Affected,Message)
            VALUES($module,'INNER_RECONCILE',$operator,$now,$now,$status,0,$message)
            """, ("$module", Code), ("$operator", operatorName), ("$now", DateTime.UtcNow.ToString("O")),
            ("$status", variance == 0 ? "OK" : "WARN"), ("$message", note));
        _lastOperation = "RECONCILE";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer(variance == 0 ? "OK" : "WARN", 0, note, 0)
            .Put("CurrentCents", current).Put("JournalCents", journal).Put("RememberedCents", remembered).Put("VarianceCents", variance);
    }

    private LegacyDataBag SnapshotStock(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var warehouse = Number(input, "warehouseId", DefaultWarehouse);
        var stock = LegacySql.Rows(_database, """
            SELECT s.WheelSku,s.OnHand,s.Reserved,s.OnHand-s.Reserved Available,w.PriceCents
            FROM Stock s JOIN Wheels w ON w.Sku=s.WheelSku WHERE s.WarehouseId=$warehouse
            ORDER BY s.OnHand-s.Reserved,s.WheelSku LIMIT 5
            """, ("$warehouse", warehouse));
        var inserted = 0;
        foreach (var row in stock)
        {
            var now = DateTime.UtcNow.ToString("O");
            inserted += LegacySql.Run(_database, """
                INSERT INTO LegacyModuleRecords(ModuleCode,RecordType,ExternalRef,Status,AmountCents,Quantity,WarehouseId,Sku,CustomerEmail,Payload,CreatedUtc,UpdatedUtc,Operator)
                VALUES($module,'STOCK_SNAPSHOT',$reference,'SNAPSHOT',$amount,$quantity,$warehouse,$sku,'warehouse@carwheel2000.eu',$payload,$now,$now,$operator)
                """, ("$module", Code), ("$reference", "STOCK-" + warehouse + "-" + row.Text("WheelSku") + "-" + DateTime.UtcNow.ToString("yyyyMMdd")),
                ("$amount", row.Long("PriceCents") * row.Number("Available")), ("$quantity", row.Number("Available")),
                ("$warehouse", warehouse), ("$sku", row.Text("WheelSku")),
                ("$payload", "onhand=" + row.Number("OnHand") + "|reserved=" + row.Number("Reserved")),
                ("$now", now), ("$operator", operatorName));
        }
        _lastOperation = "SNAPSHOT_STOCK";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer("OK", inserted, "Lowest-availability stock rows copied into module records.", TargetId(input));
    }

    private LegacyDataBag PurgePreview(IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var days = Math.Clamp(Number(input, "quantity", _retentionDays), 1, 3650);
        var cutoff = DateTime.UtcNow.AddDays(-days).ToString("O");
        var candidates = Convert.ToInt32(LegacySql.One(_database, """
            SELECT COUNT(*) FROM LegacyModuleRecords
            WHERE ModuleCode=$module AND Status IN ('CLOSED','CANCELLED','REJECTED','MERGED') AND UpdatedUtc<$cutoff
            """, ("$module", Code), ("$cutoff", cutoff)) ?? 0);
        var cents = Convert.ToInt64(LegacySql.One(_database, """
            SELECT COALESCE(SUM(AmountCents),0) FROM LegacyModuleRecords
            WHERE ModuleCode=$module AND Status IN ('CLOSED','CANCELLED','REJECTED','MERGED') AND UpdatedUtc<$cutoff
            """, ("$module", Code), ("$cutoff", cutoff)) ?? 0L);
        var message = candidates + " records / " + cents + " cents would be permanently removed after " + days + " days.";
        LegacySql.Run(_database, """
            INSERT INTO LegacyModuleRuns(ModuleCode,Operation,Operator,StartedUtc,CompletedUtc,Status,Affected,Message)
            VALUES($module,'PURGE_PREVIEW',$operator,$now,$now,'DRY_RUN',$affected,$message)
            """, ("$module", Code), ("$operator", operatorName), ("$now", DateTime.UtcNow.ToString("O")),
            ("$affected", candidates), ("$message", message));
        _lastOperation = "PURGE_PREVIEW";
        _lastOperationUtc = DateTime.UtcNow;
        return Answer("DRY_RUN", candidates, message, 0).Put("CutoffUtc", cutoff).Put("AmountCents", cents);
    }

    private int TargetId(IReadOnlyDictionary<string, string?> input)
    {
        var explicitId = Number(input, "id", 0);
        if (explicitId > 0) return explicitId;
        var reference = Text(input, "reference", "");
        if (reference.Length > 0)
        {
            var byReference = Convert.ToInt32(LegacySql.One(_database,
                "SELECT COALESCE(MAX(Id),0) FROM LegacyModuleRecords WHERE ModuleCode=$module AND ExternalRef=$reference",
                ("$module", Code), ("$reference", reference)) ?? 0);
            if (byReference > 0) return byReference;
        }
        return Convert.ToInt32(LegacySql.One(_database,
            "SELECT COALESCE(MAX(Id),0) FROM LegacyModuleRecords WHERE ModuleCode=$module",
            ("$module", Code)) ?? 0);
    }

    private void AddEvent(int id, string eventType, string oldStatus, string newStatus, long amount, int quantity, string message, string operatorName)
    {
        LegacySql.Run(_database, """
            INSERT INTO LegacyModuleEvents(ModuleCode,RecordId,EventType,OldStatus,NewStatus,AmountCents,Quantity,Message,CreatedUtc,Operator)
            VALUES($module,$id,$event,$old,$new,$amount,$quantity,$message,$now,$operator)
            """, ("$module", Code), ("$id", id), ("$event", eventType), ("$old", oldStatus), ("$new", newStatus),
            ("$amount", amount), ("$quantity", quantity), ("$message", message), ("$now", DateTime.UtcNow.ToString("O")), ("$operator", operatorName));
    }

    private static LegacyDataBag Answer(string status, int affected, string message, int id)
    {
        return new LegacyDataBag()
            .Put("Status", status)
            .Put("Affected", affected)
            .Put("Message", message)
            .Put("RecordId", id)
            .Put("CompletedUtc", DateTime.UtcNow.ToString("O"));
    }

    private static string Text(IReadOnlyDictionary<string, string?> input, string key, string fallback)
    {
        return input.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value.Trim() : fallback;
    }

    private static int Number(IReadOnlyDictionary<string, string?> input, string key, int fallback)
    {
        return input.TryGetValue(key, out var value) && int.TryParse(value, out var parsed) ? parsed : fallback;
    }

    private static long Long(IReadOnlyDictionary<string, string?> input, string key, long fallback)
    {
        return input.TryGetValue(key, out var value) && long.TryParse(value, out var parsed) ? parsed : fallback;
    }

    private static string Csv(string value)
    {
        return "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";
    }
}
'''


def generate():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    for old in OUTPUT.glob("RegionalModule_*.cs"):
        old.unlink()

    number = 0
    for region_index, (region_code, region_name) in enumerate(REGIONS, start=1):
        for area_index, (area_code, area_type, area_name) in enumerate(AREAS, start=1):
            number += 1
            class_name = f"RegionalModule_{region_code}_{area_type}_{number:03d}"
            module_code = f"{region_code}-{area_code}-{number:03d}"
            code = TEMPLATE
            replacements = {
                "__CLASS__": class_name,
                "__NUMBER__": str(number),
                "__FEE__": str(175 + region_index * 43 + area_index * 19),
                "__DISCOUNT__": str(2 + ((region_index + area_index) % 13)),
                "__RETENTION__": str(90 + ((region_index * area_index) % 8) * 30),
                "__SKU__": f"CW-{16 + (number % 5)}-{1 + (number % 24):03d}",
                "__WAREHOUSE__": str(1 + (number % 3)),
                "__CODE__": module_code,
                "__NAME__": f"{region_name} {area_name}",
                "__REGION__": region_name,
                "__AREA__": area_name,
                "__REVISION__": str(1 + ((region_index * 3 + area_index) % 9)),
                "__DESCRIPTORS__": descriptors(),
                "__SWITCH__": switch_cases(),
                "__TRANSITIONS__": transition_methods(),
            }
            for key, value in replacements.items():
                code = code.replace(key, value)
            (OUTPUT / f"RegionalModule_{region_code}_{area_type}_{number:03d}.cs").write_text(code, encoding="utf-8")

    print(f"generated {number} regional modules in {OUTPUT}")


if __name__ == "__main__":
    generate()
