using System.Text;
using CarWheel2000.Inventory;
using Microsoft.Data.Sqlite;

namespace CarWheel2000.Legacy;

// This is the surviving business layer from three generations of the back-office UI.
// It returns property bags because the WebForms screens, nightly jobs and
// current MVC controllers never agreed on a shared model. Do not use as a design example.
public sealed class LegacyBackOfficeManager
{
    private readonly LegacyDatabase _database;
    private readonly LegacyAudit _audit;
    private readonly StockMovementWriter _movements;
    private static readonly object NumberGate = new();
    private static readonly Dictionary<string, object?> LastDashboard = new(StringComparer.OrdinalIgnoreCase);
    private static DateTime _lastDashboardUtc = DateTime.MinValue;
    private const string Open = "OPEN";
    private const string Received = "RECEIVED";

    public LegacyBackOfficeManager(LegacyDatabase database, LegacyAudit audit, StockMovementWriter movements)
    {
        _database = database;
        _audit = audit;
        _movements = movements;
    }

    public LegacyDataBag Dashboard(bool forceRefresh = false)
    {
        // The old dashboard cache is process-wide and has no tenant or role dimension.
        if (!forceRefresh && DateTime.UtcNow - _lastDashboardUtc < TimeSpan.FromSeconds(20) && LastDashboard.Count > 0)
        {
            var cached = new LegacyDataBag();
            foreach (var pair in LastDashboard) cached[pair.Key] = pair.Value;
            cached["Cache"] = "HIT";
            return cached;
        }

        using var db = _database.Open();
        var result = new LegacyDataBag();
        result["OpenOrders"] = Scalar(db, "SELECT COUNT(*) FROM Orders WHERE Status NOT IN ('CANCELLED','SHIPPED','REFUNDED')");
        result["OpenReservations"] = Scalar(db, "SELECT COUNT(*) FROM Reservations WHERE Status='ACTIVE'");
        result["FailedNotifications"] = Scalar(db, "SELECT COUNT(*) FROM Notifications WHERE Status='FAILED'");
        result["LowStockRows"] = Scalar(db, "SELECT COUNT(*) FROM Stock WHERE OnHand-Reserved<=3");
        result["OpenCases"] = Scalar(db, "SELECT COUNT(*) FROM BackOfficeCases WHERE Status NOT IN ('CLOSED','CANCELLED')");
        result["OpenTransfers"] = Scalar(db, "SELECT COUNT(*) FROM WarehouseTransfers WHERE Status NOT IN ('RECEIVED','CANCELLED')");
        result["OpenPurchaseOrders"] = Scalar(db, "SELECT COUNT(*) FROM PurchaseOrders WHERE Status NOT IN ('RECEIVED','CANCELLED','CLOSED')");
        result["RevenueThirtyDays"] = ScalarLong(db, "SELECT COALESCE(SUM(TotalCents),0) FROM Orders WHERE CreatedUtc >= $date AND Status<>'CANCELLED'", ("$date", DateTime.UtcNow.AddDays(-30).ToString("O")));
        result["StockValue"] = ScalarLong(db, "SELECT COALESCE(SUM(s.OnHand*w.PriceCents),0) FROM Stock s JOIN Wheels w ON w.Sku=s.WheelSku");
        result["LastActivity"] = _database.LastBusinessActivityUtc()?.ToString("O") ?? "never";
        result["DatabaseBytes"] = _database.DatabaseFileSize();
        result["GeneratedUtc"] = DateTime.UtcNow.ToString("O");
        result["Cache"] = "MISS";

        LastDashboard.Clear();
        foreach (var pair in result) LastDashboard[pair.Key] = pair.Value;
        _lastDashboardUtc = DateTime.UtcNow;
        return result;
    }

    public List<LegacyDataBag> SearchOrders(string? term, string? status, int take, bool includeLines)
    {
        term = (term ?? "").Trim();
        status = (status ?? "").Trim().ToUpperInvariant();
        take = Math.Clamp(take, 1, 200);
        var sql = """
            SELECT o.Id,o.ReservationId,o.Status,o.TotalCents,o.PaymentReference,o.CreatedUtc,o.NotificationStatus,
                   u.DisplayName,u.Email,
                   (SELECT COUNT(*) FROM PaymentAttempts p WHERE p.OrderId=o.Id) PaymentAttempts,
                   (SELECT COUNT(*) FROM Notifications n WHERE n.OrderId=o.Id) Notifications,
                   (SELECT COUNT(*) FROM SupportNotes sn WHERE sn.OrderId=o.Id) Notes
            FROM Orders o JOIN Users u ON u.Id=o.UserId
            WHERE ($term='' OR o.Id LIKE '%' || $term || '%' OR o.ReservationId LIKE '%' || $term || '%' OR u.Email LIKE '%' || $term || '%' OR o.PaymentReference LIKE '%' || $term || '%')
              AND ($status='' OR o.Status=$status)
            ORDER BY o.CreatedUtc DESC LIMIT $take
            """;
        var rows = LegacySql.Rows(_database, sql, ("$term", term), ("$status", status), ("$take", take));
        if (!includeLines) return rows;
        foreach (var row in rows)
        {
            var lines = LegacySql.Rows(_database,
                "SELECT l.WheelSku,l.Quantity,l.UnitPriceCents,w.Brand,w.Model FROM OrderLines l LEFT JOIN Wheels w ON w.Sku=l.WheelSku WHERE l.OrderId=$id ORDER BY l.Id",
                ("$id", row.Text("Id")));
            row["LineCount"] = lines.Count;
            row["LineText"] = string.Join(", ", lines.Select(x => $"{x.Text("WheelSku")} x{x.Number("Quantity")}"));
        }
        return rows;
    }

    public LegacyDataBag? BuildOrderDossier(string orderId)
    {
        var rows = LegacySql.Rows(_database, """
            SELECT o.Id,o.UserId,o.ReservationId,o.Status,o.TotalCents,o.PaymentReference,o.CreatedUtc,o.NotificationStatus,
                   u.UserName,u.DisplayName,u.Email,r.Status ReservationStatus,r.ExpiresUtc,w.Name Warehouse
            FROM Orders o JOIN Users u ON u.Id=o.UserId
            LEFT JOIN Reservations r ON r.Id=o.ReservationId
            LEFT JOIN Warehouses w ON w.Id=r.WarehouseId
            WHERE o.Id=$id
            """, ("$id", orderId));
        if (rows.Count == 0) return null;
        var dossier = rows[0];
        var lines = LegacySql.Rows(_database, "SELECT l.WheelSku,w.Brand,w.Model,l.Quantity,l.UnitPriceCents,(l.Quantity*l.UnitPriceCents) LineTotal FROM OrderLines l LEFT JOIN Wheels w ON w.Sku=l.WheelSku WHERE l.OrderId=$id ORDER BY l.Id", ("$id", orderId));
        var payments = LegacySql.Rows(_database, "SELECT Id,Status,AmountCents,Reference,CreatedUtc FROM PaymentAttempts WHERE OrderId=$id OR ReservationId=$reservation ORDER BY CreatedUtc", ("$id", orderId), ("$reservation", dossier.Text("ReservationId")));
        var notifications = LegacySql.Rows(_database, "SELECT Id,Recipient,Status,Attempts,LastError,UpdatedUtc FROM Notifications WHERE OrderId=$id ORDER BY Id", ("$id", orderId));
        var shipments = LegacySql.Rows(_database, "SELECT Carrier,TrackingCode,Status,EstimatedUtc,UpdatedUtc FROM Shipments WHERE OrderId=$id ORDER BY Id", ("$id", orderId));
        var notes = LegacySql.Rows(_database, "SELECT n.Id,u.DisplayName,n.Note,n.Visibility,n.CreatedUtc FROM SupportNotes n JOIN Users u ON u.Id=n.UserId WHERE n.OrderId=$id ORDER BY n.CreatedUtc", ("$id", orderId));
        var returns = LegacySql.Rows(_database, "SELECT Id,Reason,Status,RefundCents,CreatedUtc,UpdatedUtc FROM Returns WHERE OrderId=$id ORDER BY CreatedUtc", ("$id", orderId));
        dossier["Lines"] = lines;
        dossier["Payments"] = payments;
        dossier["Notifications"] = notifications;
        dossier["Shipments"] = shipments;
        dossier["Notes"] = notes;
        dossier["Returns"] = returns;
        dossier["PaidCents"] = payments.Where(x => x.Text("Status") == "PAID").Sum(x => x.Long("AmountCents"));
        dossier["LineCents"] = lines.Sum(x => x.Long("LineTotal"));
        dossier["Warnings"] = BuildOrderWarnings(dossier, payments, notifications, shipments);
        return dossier;
    }

    public List<string> BuildOrderWarnings(LegacyDataBag order, List<LegacyDataBag> payments, List<LegacyDataBag> notifications, List<LegacyDataBag> shipments)
    {
        var warnings = new List<string>();
        var paid = payments.Where(x => x.Text("Status") == "PAID").Sum(x => x.Long("AmountCents"));
        if (paid == 0) warnings.Add("No successful payment is attached to this order.");
        if (paid > order.Long("TotalCents")) warnings.Add("Successful payments exceed the order total.");
        if (payments.Count(x => x.Text("Status") == "PAID") > 1) warnings.Add("More than one successful payment attempt exists.");
        if (order.Text("NotificationStatus") == "FAILED" || notifications.Any(x => x.Text("Status") == "FAILED")) warnings.Add("Customer notification failed.");
        if (order.Text("Status") == "EMAIL_ERROR" && paid > 0) warnings.Add("Order status contains a communication state even though payment succeeded.");
        if (order.Text("Status") == "SHIPPED" && shipments.Count == 0) warnings.Add("Order says shipped but has no shipment row.");
        if (order.Text("ReservationStatus") == "ACTIVE") warnings.Add("Order exists while its reservation is still active.");
        return warnings;
    }

    public List<LegacyDataBag> FindStock(string? sku, int? warehouseId, bool onlyProblems, int take = 200)
    {
        return LegacySql.Rows(_database, """
            SELECT s.Id,s.WheelSku,w.Brand,w.Model,s.WarehouseId,wh.Code,wh.Name,s.OnHand,s.Reserved,
                   s.OnHand-s.Reserved Available,s.LastUpdatedUtc,
                   (SELECT ss.AvailableUnits FROM SupplierSnapshots ss WHERE ss.WheelSku=s.WheelSku AND ss.WarehouseId=s.WarehouseId ORDER BY ss.CapturedUtc DESC LIMIT 1) SupplierAvailable,
                   (SELECT ss.CapturedUtc FROM SupplierSnapshots ss WHERE ss.WheelSku=s.WheelSku AND ss.WarehouseId=s.WarehouseId ORDER BY ss.CapturedUtc DESC LIMIT 1) SupplierCaptured
            FROM Stock s JOIN Wheels w ON w.Sku=s.WheelSku JOIN Warehouses wh ON wh.Id=s.WarehouseId
            WHERE ($sku='' OR s.WheelSku LIKE '%' || $sku || '%' OR w.Brand LIKE '%' || $sku || '%' OR w.Model LIKE '%' || $sku || '%')
              AND ($warehouse=0 OR s.WarehouseId=$warehouse)
              AND ($problems=0 OR s.OnHand-s.Reserved<=3 OR s.Reserved>s.OnHand OR ABS((s.OnHand-s.Reserved)-COALESCE((SELECT ss.AvailableUnits FROM SupplierSnapshots ss WHERE ss.WheelSku=s.WheelSku AND ss.WarehouseId=s.WarehouseId ORDER BY ss.CapturedUtc DESC LIMIT 1),s.OnHand-s.Reserved))>=3)
            ORDER BY wh.Code,s.OnHand-s.Reserved,w.Brand,w.Model LIMIT $take
            """, ("$sku", (sku ?? "").Trim()), ("$warehouse", warehouseId ?? 0), ("$problems", onlyProblems ? 1 : 0), ("$take", Math.Clamp(take, 1, 500)));
    }

    public List<LegacyDataBag> ListTransfers(string? status = null)
    {
        return LegacySql.Rows(_database, """
            SELECT t.Id,t.Status,t.CreatedUtc,t.DispatchedUtc,t.CompletedUtc,t.Operator,t.Notes,
                   fw.Code FromCode,fw.Name FromWarehouse,tw.Code ToCode,tw.Name ToWarehouse,
                   COUNT(l.Id) Lines,COALESCE(SUM(l.Quantity),0) Units
            FROM WarehouseTransfers t
            JOIN Warehouses fw ON fw.Id=t.FromWarehouseId JOIN Warehouses tw ON tw.Id=t.ToWarehouseId
            LEFT JOIN WarehouseTransferLines l ON l.TransferId=t.Id
            WHERE ($status='' OR t.Status=$status)
            GROUP BY t.Id ORDER BY t.CreatedUtc DESC
            """, ("$status", (status ?? "").Trim().ToUpperInvariant()));
    }

    public LegacyDataBag? GetTransfer(string transferId)
    {
        var rows = LegacySql.Rows(_database, """
            SELECT t.Id,t.FromWarehouseId,t.ToWarehouseId,t.Status,t.CreatedUtc,t.DispatchedUtc,t.CompletedUtc,t.Operator,t.Notes,
                   fw.Code FromCode,fw.Name FromWarehouse,tw.Code ToCode,tw.Name ToWarehouse
            FROM WarehouseTransfers t JOIN Warehouses fw ON fw.Id=t.FromWarehouseId JOIN Warehouses tw ON tw.Id=t.ToWarehouseId WHERE t.Id=$id
            """, ("$id", transferId));
        if (rows.Count == 0) return null;
        rows[0]["Lines"] = LegacySql.Rows(_database, "SELECT l.Id,l.WheelSku,w.Brand,w.Model,l.Quantity,s.OnHand,s.Reserved,s.OnHand-s.Reserved Available FROM WarehouseTransferLines l JOIN WarehouseTransfers t ON t.Id=l.TransferId JOIN Wheels w ON w.Sku=l.WheelSku LEFT JOIN Stock s ON s.WheelSku=l.WheelSku AND s.WarehouseId=t.FromWarehouseId WHERE l.TransferId=$id ORDER BY l.Id", ("$id", transferId));
        return rows[0];
    }

    public OperationResult CreateTransfer(int fromWarehouse, int toWarehouse, string sku, int quantity, string operatorName, string notes)
    {
        if (fromWarehouse == toWarehouse) return OperationResult.Fail("Source and destination must differ.");
        if (quantity is < 1 or > 100) return OperationResult.Fail("Quantity must be between 1 and 100.");
        using var db = _database.Open();
        var available = Scalar(db, "SELECT OnHand-Reserved FROM Stock WHERE WheelSku=$sku AND WarehouseId=$warehouse", ("$sku", sku), ("$warehouse", fromWarehouse));
        if (available < quantity) return OperationResult.Fail($"Only {available} units are available at the source warehouse.");
        if (Scalar(db, "SELECT COUNT(*) FROM Warehouses WHERE Id=$id", ("$id", toWarehouse)) == 0) return OperationResult.Fail("Destination warehouse was not found.");
        var id = NextNumber(db, "TRN", "WarehouseTransfers", 5);
        using var transaction = db.BeginTransaction();
        Run(db, transaction, "INSERT INTO WarehouseTransfers(Id,FromWarehouseId,ToWarehouseId,Status,CreatedUtc,DispatchedUtc,CompletedUtc,Operator,Notes) VALUES($id,$from,$to,'DRAFT',$now,NULL,NULL,$operator,$notes)",
            ("$id", id), ("$from", fromWarehouse), ("$to", toWarehouse), ("$now", DateTime.UtcNow.ToString("O")), ("$operator", operatorName), ("$notes", notes ?? ""));
        Run(db, transaction, "INSERT INTO WarehouseTransferLines(TransferId,WheelSku,Quantity) VALUES($id,$sku,$qty)", ("$id", id), ("$sku", sku), ("$qty", quantity));
        Run(db, transaction, "INSERT INTO AuditEvents(Category,Message,CreatedUtc) VALUES('TRANSFER',$message,$now)", ("$message", $"{operatorName} created {id}: {quantity} x {sku}"), ("$now", DateTime.UtcNow.ToString("O")));
        transaction.Commit();
        InvalidateDashboard();
        return OperationResult.Success(id, "Transfer draft created.");
    }

    public OperationResult AddTransferLine(string transferId, string sku, int quantity)
    {
        if (quantity is < 1 or > 100) return OperationResult.Fail("Quantity must be between 1 and 100.");
        using var db = _database.Open();
        using var transaction = db.BeginTransaction();
        var header = ReadOne(db, transaction, "SELECT FromWarehouseId,Status FROM WarehouseTransfers WHERE Id=$id", ("$id", transferId));
        if (header == null) return OperationResult.Fail("Transfer was not found.");
        if (header.Text("Status") != "DRAFT") return OperationResult.Fail("Lines can only be added to a draft transfer.");
        var available = Scalar(db, transaction, "SELECT OnHand-Reserved FROM Stock WHERE WheelSku=$sku AND WarehouseId=$warehouse", ("$sku", sku), ("$warehouse", header.Number("FromWarehouseId")));
        var already = Scalar(db, transaction, "SELECT COALESCE(SUM(Quantity),0) FROM WarehouseTransferLines WHERE TransferId=$id AND WheelSku=$sku", ("$id", transferId), ("$sku", sku));
        if (available < quantity + already) return OperationResult.Fail($"Transfer lines would exceed available stock ({available}).");
        Run(db, transaction, "INSERT INTO WarehouseTransferLines(TransferId,WheelSku,Quantity) VALUES($id,$sku,$qty)", ("$id", transferId), ("$sku", sku), ("$qty", quantity));
        transaction.Commit();
        return OperationResult.Success(transferId, "Line added.");
    }

    public OperationResult DispatchTransfer(string transferId, string operatorName)
    {
        using var db = _database.Open();
        using var transaction = db.BeginTransaction();
        var header = ReadOne(db, transaction, "SELECT FromWarehouseId,ToWarehouseId,Status FROM WarehouseTransfers WHERE Id=$id", ("$id", transferId));
        if (header == null) return OperationResult.Fail("Transfer was not found.");
        if (header.Text("Status") != "DRAFT") return OperationResult.Fail($"Transfer is {header.Text("Status")} and cannot be dispatched.");
        var lines = ReadRows(db, transaction, "SELECT WheelSku,Quantity FROM WarehouseTransferLines WHERE TransferId=$id", ("$id", transferId));
        if (lines.Count == 0) return OperationResult.Fail("A transfer must contain at least one line.");
        foreach (var line in lines)
        {
            var available = Scalar(db, transaction, "SELECT OnHand-Reserved FROM Stock WHERE WheelSku=$sku AND WarehouseId=$warehouse", ("$sku", line.Text("WheelSku")), ("$warehouse", header.Number("FromWarehouseId")));
            if (available < line.Number("Quantity")) return OperationResult.Fail($"Insufficient stock for {line.Text("WheelSku")}.");
        }
        var now = DateTime.UtcNow.ToString("O");
        foreach (var line in lines)
        {
            Run(db, transaction, "UPDATE Stock SET OnHand=OnHand-$qty,LastUpdatedUtc=$now WHERE WheelSku=$sku AND WarehouseId=$warehouse",
                ("$qty", line.Number("Quantity")), ("$now", now), ("$sku", line.Text("WheelSku")), ("$warehouse", header.Number("FromWarehouseId")));
        }
        Run(db, transaction, "UPDATE WarehouseTransfers SET Status='IN_TRANSIT',DispatchedUtc=$now,Operator=$operator WHERE Id=$id", ("$now", now), ("$operator", operatorName), ("$id", transferId));
        transaction.Commit();
        foreach (var line in lines) _movements.Record(line.Text("WheelSku"), header.Number("FromWarehouseId"), "TRANSFER_OUT", -line.Number("Quantity"), transferId, operatorName);
        _audit.Write("transfer", $"{transferId} dispatched by {operatorName}");
        InvalidateDashboard();
        return OperationResult.Success(transferId, "Transfer dispatched.");
    }

    public OperationResult ReceiveTransfer(string transferId, string operatorName)
    {
        using var db = _database.Open();
        using var transaction = db.BeginTransaction();
        var header = ReadOne(db, transaction, "SELECT FromWarehouseId,ToWarehouseId,Status FROM WarehouseTransfers WHERE Id=$id", ("$id", transferId));
        if (header == null) return OperationResult.Fail("Transfer was not found.");
        if (header.Text("Status") != "IN_TRANSIT") return OperationResult.Fail("Only an in-transit transfer can be received.");
        var lines = ReadRows(db, transaction, "SELECT WheelSku,Quantity FROM WarehouseTransferLines WHERE TransferId=$id", ("$id", transferId));
        var now = DateTime.UtcNow.ToString("O");
        foreach (var line in lines)
        {
            Run(db, transaction, "INSERT INTO Stock(WheelSku,WarehouseId,OnHand,Reserved,LastUpdatedUtc) VALUES($sku,$warehouse,$qty,0,$now) ON CONFLICT(WheelSku,WarehouseId) DO UPDATE SET OnHand=OnHand+$qty,LastUpdatedUtc=$now",
                ("$sku", line.Text("WheelSku")), ("$warehouse", header.Number("ToWarehouseId")), ("$qty", line.Number("Quantity")), ("$now", now));
        }
        Run(db, transaction, "UPDATE WarehouseTransfers SET Status='RECEIVED',CompletedUtc=$now,Operator=$operator WHERE Id=$id", ("$now", now), ("$operator", operatorName), ("$id", transferId));
        transaction.Commit();
        foreach (var line in lines) _movements.Record(line.Text("WheelSku"), header.Number("ToWarehouseId"), "TRANSFER_IN", line.Number("Quantity"), transferId, operatorName);
        _audit.Write("transfer", $"{transferId} received by {operatorName}");
        InvalidateDashboard();
        return OperationResult.Success(transferId, "Transfer received.");
    }

    public OperationResult CancelTransfer(string transferId, string operatorName, string reason)
    {
        var changed = LegacySql.Run(_database, "UPDATE WarehouseTransfers SET Status='CANCELLED',CompletedUtc=$now,Operator=$operator,Notes=Notes || ' | CANCEL: ' || $reason WHERE Id=$id AND Status='DRAFT'",
            ("$now", DateTime.UtcNow.ToString("O")), ("$operator", operatorName), ("$reason", reason), ("$id", transferId));
        if (changed == 0) return OperationResult.Fail("Only a draft transfer can be cancelled.");
        _audit.Write("transfer", $"{transferId} cancelled: {reason}");
        InvalidateDashboard();
        return OperationResult.Success(transferId, "Transfer cancelled.");
    }

    public List<LegacyDataBag> ListPurchaseOrders(string? status = null)
    {
        return LegacySql.Rows(_database, """
            SELECT p.Id,p.SupplierCode,p.Status,p.ExpectedUtc,p.CreatedUtc,p.ReceivedUtc,p.Operator,p.Notes,w.Code Warehouse,
                   COUNT(l.Id) Lines,COALESCE(SUM(l.OrderedQty),0) Ordered,COALESCE(SUM(l.ReceivedQty),0) Received,
                   COALESCE(SUM(l.OrderedQty*l.UnitCostCents),0) CostCents
            FROM PurchaseOrders p JOIN Warehouses w ON w.Id=p.WarehouseId LEFT JOIN PurchaseOrderLines l ON l.PurchaseOrderId=p.Id
            WHERE ($status='' OR p.Status=$status) GROUP BY p.Id ORDER BY p.CreatedUtc DESC
            """, ("$status", (status ?? "").Trim().ToUpperInvariant()));
    }

    public LegacyDataBag? GetPurchaseOrder(string purchaseOrderId)
    {
        var rows = LegacySql.Rows(_database, "SELECT p.*,w.Code WarehouseCode,w.Name WarehouseName FROM PurchaseOrders p JOIN Warehouses w ON w.Id=p.WarehouseId WHERE p.Id=$id", ("$id", purchaseOrderId));
        if (rows.Count == 0) return null;
        rows[0]["Lines"] = LegacySql.Rows(_database, "SELECT l.Id,l.WheelSku,w.Brand,w.Model,l.OrderedQty,l.ReceivedQty,l.UnitCostCents,(l.OrderedQty*l.UnitCostCents) LineCost FROM PurchaseOrderLines l JOIN Wheels w ON w.Sku=l.WheelSku WHERE l.PurchaseOrderId=$id ORDER BY l.Id", ("$id", purchaseOrderId));
        return rows[0];
    }

    public OperationResult CreatePurchaseOrder(string supplier, int warehouseId, string sku, int quantity, long unitCostCents, string operatorName, string notes)
    {
        supplier = (supplier ?? "").Trim().ToUpperInvariant();
        if (supplier.Length < 2) return OperationResult.Fail("Supplier code is required.");
        if (quantity is < 1 or > 500) return OperationResult.Fail("Quantity must be between 1 and 500.");
        if (unitCostCents is < 100 or > 1_000_000) return OperationResult.Fail("Unit cost is outside the accepted range.");
        using var db = _database.Open();
        if (Scalar(db, "SELECT COUNT(*) FROM Wheels WHERE Sku=$sku", ("$sku", sku)) == 0) return OperationResult.Fail("Wheel was not found.");
        if (Scalar(db, "SELECT COUNT(*) FROM Warehouses WHERE Id=$id", ("$id", warehouseId)) == 0) return OperationResult.Fail("Warehouse was not found.");
        var id = NextNumber(db, "PO-2000", "PurchaseOrders", 4);
        using var transaction = db.BeginTransaction();
        Run(db, transaction, "INSERT INTO PurchaseOrders(Id,SupplierCode,WarehouseId,Status,ExpectedUtc,CreatedUtc,ReceivedUtc,Operator,Notes) VALUES($id,$supplier,$warehouse,'OPEN',$expected,$now,NULL,$operator,$notes)",
            ("$id", id), ("$supplier", supplier), ("$warehouse", warehouseId), ("$expected", DateTime.UtcNow.AddDays(7).ToString("O")), ("$now", DateTime.UtcNow.ToString("O")), ("$operator", operatorName), ("$notes", notes ?? ""));
        Run(db, transaction, "INSERT INTO PurchaseOrderLines(PurchaseOrderId,WheelSku,OrderedQty,ReceivedQty,UnitCostCents) VALUES($id,$sku,$qty,0,$cost)",
            ("$id", id), ("$sku", sku), ("$qty", quantity), ("$cost", unitCostCents));
        transaction.Commit();
        _audit.Write("purchase-order", $"{operatorName} created {id} for {quantity} x {sku}");
        InvalidateDashboard();
        return OperationResult.Success(id, "Purchase order created.");
    }

    public OperationResult AddPurchaseOrderLine(string purchaseOrderId, string sku, int quantity, long unitCostCents)
    {
        if (quantity is < 1 or > 500) return OperationResult.Fail("Quantity must be between 1 and 500.");
        using var db = _database.Open();
        if (Scalar(db, "SELECT COUNT(*) FROM PurchaseOrders WHERE Id=$id AND Status IN ('OPEN','PART_RECEIVED')", ("$id", purchaseOrderId)) == 0) return OperationResult.Fail("Purchase order is not open.");
        using var command = db.CreateCommand();
        command.CommandText = "INSERT INTO PurchaseOrderLines(PurchaseOrderId,WheelSku,OrderedQty,ReceivedQty,UnitCostCents) VALUES($id,$sku,$qty,0,$cost)";
        command.Parameters.AddWithValue("$id", purchaseOrderId);
        command.Parameters.AddWithValue("$sku", sku);
        command.Parameters.AddWithValue("$qty", quantity);
        command.Parameters.AddWithValue("$cost", unitCostCents);
        try { command.ExecuteNonQuery(); }
        catch (SqliteException ex) { return OperationResult.Fail("Line could not be added: " + ex.Message); }
        return OperationResult.Success(purchaseOrderId, "Purchase-order line added.");
    }

    public OperationResult ReceivePurchaseOrderLine(string purchaseOrderId, int lineId, int quantity, string operatorName)
    {
        if (quantity is < 1 or > 500) return OperationResult.Fail("Receipt quantity must be between 1 and 500.");
        using var db = _database.Open();
        using var transaction = db.BeginTransaction();
        var line = ReadOne(db, transaction, "SELECT p.WarehouseId,p.Status,l.WheelSku,l.OrderedQty,l.ReceivedQty FROM PurchaseOrderLines l JOIN PurchaseOrders p ON p.Id=l.PurchaseOrderId WHERE p.Id=$po AND l.Id=$line", ("$po", purchaseOrderId), ("$line", lineId));
        if (line == null) return OperationResult.Fail("Purchase-order line was not found.");
        if (line.Text("Status") is "CANCELLED" or "CLOSED" or "RECEIVED") return OperationResult.Fail("Purchase order cannot receive more stock.");
        if (line.Number("ReceivedQty") + quantity > line.Number("OrderedQty")) return OperationResult.Fail("Receipt exceeds the ordered quantity.");
        var now = DateTime.UtcNow.ToString("O");
        Run(db, transaction, "UPDATE PurchaseOrderLines SET ReceivedQty=ReceivedQty+$qty WHERE Id=$line", ("$qty", quantity), ("$line", lineId));
        Run(db, transaction, "INSERT INTO Stock(WheelSku,WarehouseId,OnHand,Reserved,LastUpdatedUtc) VALUES($sku,$warehouse,$qty,0,$now) ON CONFLICT(WheelSku,WarehouseId) DO UPDATE SET OnHand=OnHand+$qty,LastUpdatedUtc=$now",
            ("$sku", line.Text("WheelSku")), ("$warehouse", line.Number("WarehouseId")), ("$qty", quantity), ("$now", now));
        var remaining = Scalar(db, transaction, "SELECT COALESCE(SUM(OrderedQty-ReceivedQty),0) FROM PurchaseOrderLines WHERE PurchaseOrderId=$id", ("$id", purchaseOrderId));
        Run(db, transaction, "UPDATE PurchaseOrders SET Status=$status,ReceivedUtc=CASE WHEN $status='RECEIVED' THEN $now ELSE ReceivedUtc END,Operator=$operator WHERE Id=$id",
            ("$status", remaining == 0 ? "RECEIVED" : "PART_RECEIVED"), ("$now", now), ("$operator", operatorName), ("$id", purchaseOrderId));
        transaction.Commit();
        _movements.Record(line.Text("WheelSku"), line.Number("WarehouseId"), "PURCHASE_RECEIPT", quantity, purchaseOrderId, operatorName);
        _audit.Write("purchase-order", $"{operatorName} received {quantity} x {line.Text("WheelSku")} against {purchaseOrderId}");
        InvalidateDashboard();
        return OperationResult.Success(purchaseOrderId, remaining == 0 ? "Purchase order fully received." : "Partial receipt posted.");
    }

    public List<LegacyDataBag> ListCycleCounts(int? warehouseId = null, string? status = null)
    {
        return LegacySql.Rows(_database, """
            SELECT c.Id,c.WarehouseId,wh.Code Warehouse,c.WheelSku,w.Brand,w.Model,c.ExpectedQty,c.CountedQty,
                   c.CountedQty-c.ExpectedQty Variance,c.Status,c.CountedUtc,c.Operator,c.Comment
            FROM CycleCounts c JOIN Warehouses wh ON wh.Id=c.WarehouseId JOIN Wheels w ON w.Sku=c.WheelSku
            WHERE ($warehouse=0 OR c.WarehouseId=$warehouse) AND ($status='' OR c.Status=$status)
            ORDER BY c.CountedUtc DESC
            """, ("$warehouse", warehouseId ?? 0), ("$status", (status ?? "").Trim().ToUpperInvariant()));
    }

    public OperationResult PostCycleCount(int warehouseId, string sku, int countedQty, string operatorName, string comment, bool autoAdjust)
    {
        if (countedQty is < 0 or > 10_000) return OperationResult.Fail("Counted quantity is invalid.");
        using var db = _database.Open();
        using var transaction = db.BeginTransaction();
        var expected = Scalar(db, transaction, "SELECT OnHand FROM Stock WHERE WarehouseId=$warehouse AND WheelSku=$sku", ("$warehouse", warehouseId), ("$sku", sku));
        if (Scalar(db, transaction, "SELECT COUNT(*) FROM Stock WHERE WarehouseId=$warehouse AND WheelSku=$sku", ("$warehouse", warehouseId), ("$sku", sku)) == 0) return OperationResult.Fail("Stock row was not found.");
        var id = NextNumber(db, transaction, "CNT", "CycleCounts", 5);
        var status = autoAdjust ? "POSTED" : "REVIEW";
        Run(db, transaction, "INSERT INTO CycleCounts(Id,WarehouseId,WheelSku,ExpectedQty,CountedQty,Status,CountedUtc,Operator,Comment) VALUES($id,$warehouse,$sku,$expected,$counted,$status,$now,$operator,$comment)",
            ("$id", id), ("$warehouse", warehouseId), ("$sku", sku), ("$expected", expected), ("$counted", countedQty), ("$status", status), ("$now", DateTime.UtcNow.ToString("O")), ("$operator", operatorName), ("$comment", comment ?? ""));
        if (autoAdjust) Run(db, transaction, "UPDATE Stock SET OnHand=$counted,LastUpdatedUtc=$now WHERE WarehouseId=$warehouse AND WheelSku=$sku", ("$counted", countedQty), ("$now", DateTime.UtcNow.ToString("O")), ("$warehouse", warehouseId), ("$sku", sku));
        transaction.Commit();
        if (autoAdjust && countedQty != expected) _movements.Record(sku, warehouseId, "CYCLE_COUNT", countedQty - expected, id, operatorName);
        _audit.Write("cycle-count", $"{id}: expected {expected}, counted {countedQty}, autoAdjust={autoAdjust}");
        return OperationResult.Success(id, autoAdjust ? "Count posted and stock adjusted." : "Count saved for review.");
    }

    public List<LegacyDataBag> ListCases(string? status = null, string? owner = null)
    {
        return LegacySql.Rows(_database, """
            SELECT c.Id,c.CaseType,c.Reference,c.Status,c.Priority,c.Owner,c.Summary,c.CreatedUtc,c.UpdatedUtc,
                   (SELECT COUNT(*) FROM BackOfficeCaseNotes n WHERE n.CaseId=c.Id) Notes
            FROM BackOfficeCases c
            WHERE ($status='' OR c.Status=$status) AND ($owner='' OR c.Owner=$owner)
            ORDER BY CASE c.Priority WHEN 'URGENT' THEN 0 WHEN 'HIGH' THEN 1 WHEN 'NORMAL' THEN 2 ELSE 3 END,c.UpdatedUtc DESC
            """, ("$status", (status ?? "").Trim().ToUpperInvariant()), ("$owner", (owner ?? "").Trim().ToLowerInvariant()));
    }

    public LegacyDataBag? GetCase(string caseId)
    {
        var cases = LegacySql.Rows(_database, "SELECT * FROM BackOfficeCases WHERE Id=$id", ("$id", caseId));
        if (cases.Count == 0) return null;
        cases[0]["Notes"] = LegacySql.Rows(_database, "SELECT Id,Author,Body,CreatedUtc FROM BackOfficeCaseNotes WHERE CaseId=$id ORDER BY CreatedUtc", ("$id", caseId));
        if (cases[0].Text("CaseType") == "ORDER") cases[0]["Dossier"] = BuildOrderDossier(cases[0].Text("Reference"));
        if (cases[0].Text("CaseType") == "STOCK") cases[0]["Stock"] = FindStock(cases[0].Text("Reference"), null, false, 20);
        return cases[0];
    }

    public OperationResult CreateCase(string caseType, string reference, string priority, string owner, string summary, string author)
    {
        caseType = (caseType ?? "OTHER").Trim().ToUpperInvariant();
        priority = (priority ?? "NORMAL").Trim().ToUpperInvariant();
        owner = (owner ?? "unassigned").Trim().ToLowerInvariant();
        if (reference.Trim().Length == 0) return OperationResult.Fail("Reference is required.");
        if (summary.Trim().Length < 5) return OperationResult.Fail("Summary is too short.");
        if (!new[] { "ORDER", "STOCK", "PAYMENT", "CUSTOMER", "OTHER" }.Contains(caseType)) caseType = "OTHER";
        if (!new[] { "LOW", "NORMAL", "HIGH", "URGENT" }.Contains(priority)) priority = "NORMAL";
        using var db = _database.Open();
        var id = NextNumber(db, "CASE", "BackOfficeCases", 5);
        using var command = db.CreateCommand();
        command.CommandText = "INSERT INTO BackOfficeCases(Id,CaseType,Reference,Status,Priority,Owner,Summary,CreatedUtc,UpdatedUtc) VALUES($id,$type,$reference,'OPEN',$priority,$owner,$summary,$now,$now)";
        command.Parameters.AddWithValue("$id", id);
        command.Parameters.AddWithValue("$type", caseType);
        command.Parameters.AddWithValue("$reference", reference.Trim());
        command.Parameters.AddWithValue("$priority", priority);
        command.Parameters.AddWithValue("$owner", owner);
        command.Parameters.AddWithValue("$summary", summary.Trim());
        command.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
        command.ExecuteNonQuery();
        AddCaseNote(id, author, "Case created through back-office console.");
        InvalidateDashboard();
        return OperationResult.Success(id, "Case created.");
    }

    public OperationResult AddCaseNote(string caseId, string author, string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return OperationResult.Fail("Note cannot be empty.");
        using var db = _database.Open();
        using var transaction = db.BeginTransaction();
        if (Scalar(db, transaction, "SELECT COUNT(*) FROM BackOfficeCases WHERE Id=$id", ("$id", caseId)) == 0) return OperationResult.Fail("Case was not found.");
        Run(db, transaction, "INSERT INTO BackOfficeCaseNotes(CaseId,Author,Body,CreatedUtc) VALUES($id,$author,$body,$now)", ("$id", caseId), ("$author", author), ("$body", body.Trim()), ("$now", DateTime.UtcNow.ToString("O")));
        Run(db, transaction, "UPDATE BackOfficeCases SET UpdatedUtc=$now WHERE Id=$id", ("$now", DateTime.UtcNow.ToString("O")), ("$id", caseId));
        transaction.Commit();
        return OperationResult.Success(caseId, "Note added.");
    }

    public OperationResult ChangeCaseState(string caseId, string state, string owner, string actor)
    {
        state = (state ?? "").Trim().ToUpperInvariant();
        if (!new[] { "OPEN", "WAITING", "ESCALATED", "CLOSED", "CANCELLED" }.Contains(state)) return OperationResult.Fail("Unknown case state.");
        var changed = LegacySql.Run(_database, "UPDATE BackOfficeCases SET Status=$status,Owner=$owner,UpdatedUtc=$now WHERE Id=$id",
            ("$status", state), ("$owner", owner.Trim().ToLowerInvariant()), ("$now", DateTime.UtcNow.ToString("O")), ("$id", caseId));
        if (changed == 0) return OperationResult.Fail("Case was not found.");
        AddCaseNote(caseId, actor, $"State changed to {state}; owner={owner}.");
        InvalidateDashboard();
        return OperationResult.Success(caseId, "Case updated.");
    }

    public LegacyDataBag RunNightlyClose(bool dryRun, string operatorName)
    {
        var started = DateTime.UtcNow;
        var result = new LegacyDataBag().Put("StartedUtc", started.ToString("O")).Put("DryRun", dryRun);
        using var db = _database.Open();
        var reportDate = DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd");
        var orders = Scalar(db, "SELECT COUNT(*) FROM Orders WHERE substr(CreatedUtc,1,10)=$date", ("$date", reportDate));
        var revenue = ScalarLong(db, "SELECT COALESCE(SUM(TotalCents),0) FROM Orders WHERE substr(CreatedUtc,1,10)=$date AND Status<>'CANCELLED'", ("$date", reportDate));
        var expired = Scalar(db, "SELECT COUNT(*) FROM Reservations WHERE substr(ExpiresUtc,1,10)=$date AND Status='EXPIRED'", ("$date", reportDate));
        var stockAlerts = Scalar(db, "SELECT COUNT(*) FROM Stock WHERE OnHand-Reserved<=3");
        result.Put("ReportDate", reportDate).Put("Orders", orders).Put("RevenueCents", revenue).Put("Expired", expired).Put("StockAlerts", stockAlerts);
        var rows = 0;
        if (!dryRun)
        {
            using var command = db.CreateCommand();
            command.CommandText = "INSERT INTO DailyReports(ReportDate,OrdersCount,RevenueCents,ReservationsExpired,StockAlerts,GeneratedUtc,Payload) VALUES($date,$orders,$revenue,$expired,$alerts,$now,$payload) ON CONFLICT(ReportDate) DO UPDATE SET OrdersCount=$orders,RevenueCents=$revenue,ReservationsExpired=$expired,StockAlerts=$alerts,GeneratedUtc=$now,Payload=$payload";
            command.Parameters.AddWithValue("$date", reportDate);
            command.Parameters.AddWithValue("$orders", orders);
            command.Parameters.AddWithValue("$revenue", revenue);
            command.Parameters.AddWithValue("$expired", expired);
            command.Parameters.AddWithValue("$alerts", stockAlerts);
            command.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
            command.Parameters.AddWithValue("$payload", $"orders={orders}|revenue={revenue}|expired={expired}|alerts={stockAlerts}|operator={operatorName}");
            rows = command.ExecuteNonQuery();
            _audit.Write("nightly-close", $"Manual close for {reportDate} by {operatorName}");
        }
        _database.WriteLegacyJobResult("NIGHTLY_CLOSE", started, dryRun ? "DRY_RUN" : "OK", rows, $"orders={orders}; revenue={revenue}");
        result.Put("RowsAffected", rows).Put("CompletedUtc", DateTime.UtcNow.ToString("O"));
        return result;
    }

    public string ExportOrderLedger(DateTime fromUtc, DateTime toUtc)
    {
        var rows = LegacySql.Rows(_database, """
            SELECT o.Id,o.CreatedUtc,u.Email,o.Status,o.NotificationStatus,o.TotalCents,o.PaymentReference,
                   COALESCE((SELECT SUM(p.AmountCents) FROM PaymentAttempts p WHERE p.OrderId=o.Id AND p.Status='PAID'),0) PaidCents,
                   COALESCE((SELECT GROUP_CONCAT(l.WheelSku || 'x' || l.Quantity,';') FROM OrderLines l WHERE l.OrderId=o.Id),'') Lines
            FROM Orders o JOIN Users u ON u.Id=o.UserId WHERE o.CreatedUtc >= $from AND o.CreatedUtc < $to ORDER BY o.CreatedUtc,o.Id
            """, ("$from", fromUtc.ToString("O")), ("$to", toUtc.ToString("O")));
        var csv = new StringBuilder("OrderId,CreatedUtc,Customer,Status,Notification,TotalCents,PaidCents,PaymentReference,Lines\r\n");
        foreach (var row in rows)
        {
            csv.Append(Csv(row.Text("Id"))).Append(',').Append(Csv(row.Text("CreatedUtc"))).Append(',').Append(Csv(row.Text("Email"))).Append(',')
                .Append(Csv(row.Text("Status"))).Append(',').Append(Csv(row.Text("NotificationStatus"))).Append(',').Append(row.Long("TotalCents")).Append(',')
                .Append(row.Long("PaidCents")).Append(',').Append(Csv(row.Text("PaymentReference"))).Append(',').Append(Csv(row.Text("Lines"))).Append("\r\n");
        }
        return csv.ToString();
    }

    public string ExportStockLedger(int warehouseId)
    {
        var rows = FindStock(null, warehouseId, false, 500);
        var csv = new StringBuilder("Warehouse,Sku,Brand,Model,OnHand,Reserved,Available,SupplierAvailable,UpdatedUtc\r\n");
        foreach (var row in rows)
        {
            csv.Append(Csv(row.Text("Code"))).Append(',').Append(Csv(row.Text("WheelSku"))).Append(',').Append(Csv(row.Text("Brand"))).Append(',')
                .Append(Csv(row.Text("Model"))).Append(',').Append(row.Number("OnHand")).Append(',').Append(row.Number("Reserved")).Append(',')
                .Append(row.Number("Available")).Append(',').Append(row.Text("SupplierAvailable")).Append(',').Append(Csv(row.Text("LastUpdatedUtc"))).Append("\r\n");
        }
        return csv.ToString();
    }

    public List<LegacyDataBag> RecentAudit(string? category, int take)
    {
        return LegacySql.Rows(_database, "SELECT Id,Category,Message,CreatedUtc FROM AuditEvents WHERE ($category='' OR lower(Category)=lower($category)) ORDER BY Id DESC LIMIT $take",
            ("$category", (category ?? "").Trim()), ("$take", Math.Clamp(take, 1, 500)));
    }

    public List<LegacyDataBag> DatabaseDiagnostics()
    {
        var rows = new List<LegacyDataBag>();
        foreach (var count in _database.ReadTableCounts()) rows.Add(new LegacyDataBag().Put("Group", "TABLE").Put("Name", count.Key).Put("Value", count.Value).Put("Severity", "INFO"));
        foreach (var check in _database.RunCompatibilityChecks())
        {
            var parts = check.Split('=', 2);
            var value = parts.Length > 1 ? parts[1] : "?";
            rows.Add(new LegacyDataBag().Put("Group", "CHECK").Put("Name", parts[0]).Put("Value", value).Put("Severity", value is "0" or "ok" ? "OK" : "WARN"));
        }
        foreach (var job in _database.ReadLegacyJobs()) rows.Add(new LegacyDataBag().Put("Group", "JOB").Put("Name", job.Text("JobName")).Put("Value", job.Text("Status") + ": " + job.Text("Message")).Put("Severity", job.Text("Status") == "OK" ? "OK" : "WARN"));
        return rows;
    }

    private static void InvalidateDashboard()
    {
        _lastDashboardUtc = DateTime.MinValue;
    }

    private static string Csv(string value) => "\"" + (value ?? "").Replace("\"", "\"\"") + "\"";

    private static int Scalar(SqliteConnection db, string sql, params (string Name, object? Value)[] args)
    {
        using var command = Build(db, null, sql, args);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static long ScalarLong(SqliteConnection db, string sql, params (string Name, object? Value)[] args)
    {
        using var command = Build(db, null, sql, args);
        return Convert.ToInt64(command.ExecuteScalar());
    }

    private static int Scalar(SqliteConnection db, SqliteTransaction transaction, string sql, params (string Name, object? Value)[] args)
    {
        using var command = Build(db, transaction, sql, args);
        return Convert.ToInt32(command.ExecuteScalar());
    }

    private static int Run(SqliteConnection db, SqliteTransaction transaction, string sql, params (string Name, object? Value)[] args)
    {
        using var command = Build(db, transaction, sql, args);
        return command.ExecuteNonQuery();
    }

    private static LegacyDataBag? ReadOne(SqliteConnection db, SqliteTransaction transaction, string sql, params (string Name, object? Value)[] args)
        => ReadRows(db, transaction, sql, args).FirstOrDefault();

    private static List<LegacyDataBag> ReadRows(SqliteConnection db, SqliteTransaction transaction, string sql, params (string Name, object? Value)[] args)
    {
        var result = new List<LegacyDataBag>();
        using var command = Build(db, transaction, sql, args);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            var row = new LegacyDataBag();
            for (var index = 0; index < reader.FieldCount; index++) row[reader.GetName(index)] = reader.IsDBNull(index) ? null : reader.GetValue(index);
            result.Add(row);
        }
        return result;
    }

    private static SqliteCommand Build(SqliteConnection db, SqliteTransaction? transaction, string sql, params (string Name, object? Value)[] args)
    {
        var command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var arg in args) command.Parameters.AddWithValue(arg.Name, arg.Value ?? DBNull.Value);
        return command;
    }

    private static string NextNumber(SqliteConnection db, string prefix, string table, int digits)
    {
        lock (NumberGate)
        {
            using var command = db.CreateCommand();
            command.CommandText = $"SELECT Id FROM {table} WHERE Id LIKE $prefix || '%' ORDER BY Id DESC LIMIT 1";
            command.Parameters.AddWithValue("$prefix", prefix + "-");
            var current = Convert.ToString(command.ExecuteScalar()) ?? "";
            var tail = current.Split('-').LastOrDefault() ?? "0";
            var next = int.TryParse(tail, out var number) ? number + 1 : 1;
            return prefix + "-" + next.ToString(new string('0', digits));
        }
    }

    private static string NextNumber(SqliteConnection db, SqliteTransaction transaction, string prefix, string table, int digits)
    {
        lock (NumberGate)
        {
            using var command = db.CreateCommand();
            command.Transaction = transaction;
            command.CommandText = $"SELECT Id FROM {table} WHERE Id LIKE $prefix || '%' ORDER BY Id DESC LIMIT 1";
            command.Parameters.AddWithValue("$prefix", prefix + "-");
            var current = Convert.ToString(command.ExecuteScalar()) ?? "";
            var tail = current.Split('-').LastOrDefault() ?? "0";
            var next = int.TryParse(tail, out var number) ? number + 1 : 1;
            return prefix + "-" + next.ToString(new string('0', digits));
        }
    }

    public sealed record OperationResult(bool Ok, string? Id, string Message)
    {
        public static OperationResult Success(string id, string message) => new(true, id, message);
        public static OperationResult Fail(string message) => new(false, null, message);
    }
}
