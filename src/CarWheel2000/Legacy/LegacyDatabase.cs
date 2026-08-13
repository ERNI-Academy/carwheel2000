using Microsoft.Data.Sqlite;

namespace CarWheel2000.Legacy;

public sealed class LegacyDatabase(string databasePath)
{
    static LegacyDatabase() => SqliteProviderBootstrap.EnsureInitialized();

    public string DatabasePath { get; } = databasePath;

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection($"Data Source={DatabasePath};Cache=Shared;Default Timeout=10");
        connection.Open();
        using var pragma = connection.CreateCommand();
        pragma.CommandText = "PRAGMA foreign_keys=ON; PRAGMA busy_timeout=10000;";
        pragma.ExecuteNonQuery();
        return connection;
    }

    public void Initialize()
    {
        var directory = Path.GetDirectoryName(DatabasePath);
        if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);

        using var db = Open();
        using (var command = db.CreateCommand())
        {
            command.CommandText = Schema;
            command.ExecuteNonQuery();
        }

        using var count = db.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM Users";
        if (Convert.ToInt32(count.ExecuteScalar()) == 0) Seed(db);
        EnsureSupplementalSeed(db);
        EnsureBackOfficeSeed(db);
    }

    private static void Seed(SqliteConnection db)
    {
        using var transaction = db.BeginTransaction();
        Execute(db, transaction,
            "INSERT INTO Users(Id,UserName,PasswordHash,DisplayName,Role,Email) VALUES(1,$u,$p,'Alice Driver','Customer','alice@carwheel2000.eu')",
            ("$u", "alice"), ("$p", PasswordBox.Hash("wheel123")));
        Execute(db, transaction,
            "INSERT INTO Users(Id,UserName,PasswordHash,DisplayName,Role,Email) VALUES(2,$u,$p,'Sam Support','Support','support@carwheel2000.eu')",
            ("$u", "support"), ("$p", PasswordBox.Hash("support123")));
        Execute(db, transaction,
            "INSERT INTO Users(Id,UserName,PasswordHash,DisplayName,Role,Email) VALUES(3,$u,$p,'Wendy Warehouse','Warehouse','warehouse@carwheel2000.eu')",
            ("$u", "warehouse"), ("$p", PasswordBox.Hash("stock123")));

        Execute(db, transaction, "INSERT INTO Warehouses(Id,Code,Name) VALUES(1,'BCN','Barcelona Central'),(2,'MAD','Madrid North'),(3,'VLC','Valencia Depot')");

        var brands = new[] { "Apex", "Boreal", "Classic", "Delta", "Eurostar", "Falcon" };
        var finishes = new[] { "Graphite", "Silver", "Black", "Bronze" };
        var makes = new[] { "BMW", "Audi", "Mercedes", "Volkswagen", "Ford", "Toyota" };
        for (var i = 1; i <= 24; i++)
        {
            var brand = brands[(i - 1) % brands.Length];
            var diameter = 16 + ((i - 1) % 5);
            var sku = $"CW-{diameter}-{i:000}";
            var model = $"{brand} {100 + i}";
            var price = 10900 + i * 725;
            Execute(db, transaction,
                "INSERT INTO Wheels(Sku,Brand,Model,Diameter,Width,BoltPattern,PriceCents,Description) VALUES($sku,$brand,$model,$diameter,$width,$bolt,$price,$description)",
                ("$sku", sku), ("$brand", brand), ("$model", model), ("$diameter", diameter),
                ("$width", 7 + (i % 4) * 0.5), ("$bolt", i % 2 == 0 ? "5x112" : "5x120"),
                ("$price", price), ("$description", $"{finishes[(i - 1) % finishes.Length]} alloy wheel from the Heritage range."));
            Execute(db, transaction,
                "INSERT INTO Fitments(Make,Model,YearFrom,YearTo,WheelSku) VALUES($make,$model,2014,2026,$sku)",
                ("$make", makes[(i - 1) % makes.Length]), ("$model", $"Series {1 + (i % 4)}"), ("$sku", sku));

            for (var warehouse = 1; warehouse <= 3; warehouse++)
            {
                Execute(db, transaction,
                    "INSERT INTO Stock(WheelSku,WarehouseId,OnHand,Reserved,LastUpdatedUtc) VALUES($sku,$wid,$onhand,$reserved,$now)",
                    ("$sku", sku), ("$wid", warehouse), ("$onhand", 8 + ((i * warehouse) % 15)),
                    ("$reserved", i % 7 == 0 && warehouse == 1 ? 2 : 0), ("$now", DateTime.UtcNow.ToString("O")));
            }
        }

        var historyReservation = "RES-HISTORY-001";
        Execute(db, transaction, "INSERT INTO Reservations(Id,UserId,WarehouseId,Status,CreatedUtc,ExpiresUtc,TotalCents) VALUES($id,1,1,'COMPLETED',$created,$expires,24650)",
            ("$id", historyReservation), ("$created", DateTime.UtcNow.AddDays(-10).ToString("O")), ("$expires", DateTime.UtcNow.AddDays(-10).AddMinutes(10).ToString("O")));
        Execute(db, transaction, "INSERT INTO ReservationLines(ReservationId,WheelSku,Quantity,UnitPriceCents) VALUES($id,'CW-16-001',2,12325)", ("$id", historyReservation));
        Execute(db, transaction, "INSERT INTO Orders(Id,UserId,ReservationId,Status,TotalCents,PaymentReference,CreatedUtc,NotificationStatus) VALUES('ORD-10001',1,$rid,'SHIPPED',24650,'PAY-HISTORY-1',$created,'SENT')",
            ("$rid", historyReservation), ("$created", DateTime.UtcNow.AddDays(-10).ToString("O")));
        Execute(db, transaction, "INSERT INTO OrderLines(OrderId,WheelSku,Quantity,UnitPriceCents) VALUES('ORD-10001','CW-16-001',2,12325)");
        Execute(db, transaction, "INSERT INTO PaymentAttempts(Id,OrderId,ReservationId,Status,AmountCents,Reference,CreatedUtc) VALUES('PMT-10001','ORD-10001',$rid,'PAID',24650,'PAY-HISTORY-1',$created)",
            ("$rid", historyReservation), ("$created", DateTime.UtcNow.AddDays(-10).ToString("O")));
        Execute(db, transaction, "INSERT INTO Notifications(OrderId,Recipient,Status,Attempts,LastError,UpdatedUtc) VALUES('ORD-10001','alice@carwheel2000.eu','SENT',1,NULL,$now)", ("$now", DateTime.UtcNow.AddDays(-10).ToString("O")));

        Execute(db, transaction, "INSERT INTO Orders(Id,UserId,ReservationId,Status,TotalCents,PaymentReference,CreatedUtc,NotificationStatus) VALUES('ORD-50005',1,'RES-CASE-005','EMAIL_ERROR',19900,'PAY-CASE-5',$created,'FAILED')",
            ("$created", DateTime.UtcNow.AddDays(-2).ToString("O")));
        Execute(db, transaction, "INSERT INTO OrderLines(OrderId,WheelSku,Quantity,UnitPriceCents) VALUES('ORD-50005','CW-17-002',1,19900)");
        Execute(db, transaction, "INSERT INTO PaymentAttempts(Id,OrderId,ReservationId,Status,AmountCents,Reference,CreatedUtc) VALUES('PMT-50005','ORD-50005','RES-CASE-005','PAID',19900,'PAY-CASE-5',$created)",
            ("$created", DateTime.UtcNow.AddDays(-2).ToString("O")));
        Execute(db, transaction, "INSERT INTO Notifications(OrderId,Recipient,Status,Attempts,LastError,UpdatedUtc) VALUES('ORD-50005','case5@delivery-errors.carwheel2000.eu','FAILED',2,'Mail relay rejected recipient',$now)",
            ("$now", DateTime.UtcNow.AddDays(-2).ToString("O")));

        Execute(db, transaction, "INSERT INTO AuditEvents(Category,Message,CreatedUtc) VALUES('SYSTEM','CarWheel database initialized',$now)", ("$now", DateTime.UtcNow.ToString("O")));
        transaction.Commit();
    }

    private static void EnsureSupplementalSeed(SqliteConnection db)
    {
        using var check = db.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM CustomerVehicles";
        if (Convert.ToInt32(check.ExecuteScalar()) > 0) return;

        using var transaction = db.BeginTransaction();
        Execute(db, transaction, "INSERT INTO CustomerVehicles(Id,UserId,Nickname,Make,Model,VehicleYear,BoltPattern,PreferredDiameter,CreatedUtc) VALUES(1,1,'Family BMW','BMW','Series 2',2019,'5x120',17,$now),(2,1,'Old Ford','Ford','Series 2',2016,'5x120',16,$now)", ("$now", DateTime.UtcNow.AddMonths(-8).ToString("O")));
        Execute(db, transaction, "INSERT INTO Coupons(Code,Description,PercentOff,FixedOffCents,MinimumCents,StartsUtc,EndsUtc,Active) VALUES('SAVE10','Ten percent catalog promotion',10,0,20000,$start,$end,1),('SET20','Twenty euro set discount',0,2000,40000,$start,$end,1),('OLDVIP','Retired dealer discount',15,0,10000,$oldstart,$oldend,0)",
            ("$start", DateTime.UtcNow.AddYears(-1).ToString("O")), ("$end", DateTime.UtcNow.AddYears(2).ToString("O")), ("$oldstart", DateTime.UtcNow.AddYears(-4).ToString("O")), ("$oldend", DateTime.UtcNow.AddYears(-2).ToString("O")));
        Execute(db, transaction, "INSERT INTO Shipments(OrderId,Carrier,TrackingCode,Status,EstimatedUtc,UpdatedUtc) VALUES('ORD-10001','IberiaParcel','IP-2000-10001','DELIVERED',$estimated,$updated)",
            ("$estimated", DateTime.UtcNow.AddDays(-6).ToString("O")), ("$updated", DateTime.UtcNow.AddDays(-7).ToString("O")));
        Execute(db, transaction, "INSERT INTO SupportNotes(OrderId,UserId,Note,Visibility,CreatedUtc) VALUES('ORD-50005',2,'Customer says payment succeeded but confirmation never arrived.','INTERNAL',$created),('ORD-10001',2,'Delivery confirmed by carrier.','CUSTOMER',$older)",
            ("$created", DateTime.UtcNow.AddDays(-2).AddMinutes(20).ToString("O")), ("$older", DateTime.UtcNow.AddDays(-7).ToString("O")));
        Execute(db, transaction, "INSERT INTO Returns(Id,OrderId,Reason,Status,RefundCents,CreatedUtc,UpdatedUtc) VALUES('RET-10001','ORD-10001','Finish differs from catalog photograph','REQUESTED',0,$created,$created)", ("$created", DateTime.UtcNow.AddDays(-1).ToString("O")));
        Execute(db, transaction, "INSERT INTO SupplierSnapshots(WheelSku,WarehouseId,AvailableUnits,CapturedUtc,Source) VALUES('CW-17-007',1,12,$d1,'NIGHTLY'),('CW-17-007',1,10,$d2,'MANUAL'),('CW-20-005',2,18,$d2,'NIGHTLY')",
            ("$d1", DateTime.UtcNow.AddDays(-2).ToString("O")), ("$d2", DateTime.UtcNow.AddDays(-1).ToString("O")));
        Execute(db, transaction, "INSERT INTO DailyReports(ReportDate,OrdersCount,RevenueCents,ReservationsExpired,StockAlerts,GeneratedUtc,Payload) VALUES($date,2,44550,3,4,$generated,$payload)",
            ("$date", DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd")), ("$generated", DateTime.UtcNow.AddHours(-12).ToString("O")), ("$payload", "orders=2|revenue=445.50|expired=3|alerts=4"));
        Execute(db, transaction, "INSERT INTO FeatureFlags(Key,Value,ChangedUtc,Comment) VALUES('UsePriceEngineV2','false',$now,'Rollout stopped after dealer totals changed'),('EnableSplitWarehouse','false',$now,'Requires reservation schema change'),('ShippingZoneMode','legacy',$now,'Keep postcode prefix table')", ("$now", DateTime.UtcNow.AddMonths(-4).ToString("O")));
        Execute(db, transaction, "INSERT INTO StockMovements(WheelSku,WarehouseId,MovementType,Quantity,Reference,CreatedUtc,Operator) VALUES('CW-17-007',1,'SEED_CORRECTION',2,'LEGACY-991',$created,'migration'),('CW-20-005',2,'DELIVERY',6,'ASN-33291',$created,'warehouse')", ("$created", DateTime.UtcNow.AddDays(-3).ToString("O")));
        transaction.Commit();
    }

    private static void EnsureBackOfficeSeed(SqliteConnection db)
    {
        using var check = db.CreateCommand();
        check.CommandText = "SELECT COUNT(*) FROM PurchaseOrders";
        if (Convert.ToInt32(check.ExecuteScalar()) > 0) return;

        using var transaction = db.BeginTransaction();
        Execute(db, transaction, "INSERT INTO PurchaseOrders(Id,SupplierCode,WarehouseId,Status,ExpectedUtc,CreatedUtc,ReceivedUtc,Operator,Notes) VALUES('PO-2000-0041','EURO-RIM',1,'PART_RECEIVED',$expected,$created,NULL,'wendy','Telephone order imported from green-screen'),('PO-2000-0042','NORTH-ALLOY',2,'OPEN',$expected2,$created2,NULL,'migration','Created from reorder worksheet')",
            ("$expected", DateTime.UtcNow.AddDays(3).ToString("O")), ("$created", DateTime.UtcNow.AddDays(-6).ToString("O")),
            ("$expected2", DateTime.UtcNow.AddDays(8).ToString("O")), ("$created2", DateTime.UtcNow.AddDays(-1).ToString("O")));
        Execute(db, transaction, "INSERT INTO PurchaseOrderLines(PurchaseOrderId,WheelSku,OrderedQty,ReceivedQty,UnitCostCents) VALUES('PO-2000-0041','CW-17-007',20,8,9100),('PO-2000-0041','CW-20-005',12,12,10100),('PO-2000-0042','CW-16-001',16,0,8000)");
        Execute(db, transaction, "INSERT INTO WarehouseTransfers(Id,FromWarehouseId,ToWarehouseId,Status,CreatedUtc,DispatchedUtc,CompletedUtc,Operator,Notes) VALUES('TRN-00991',1,3,'RECEIVED',$created,$sent,$received,'wendy','Urgent Valencia showroom allocation'),('TRN-00992',2,1,'DRAFT',$created2,NULL,NULL,'migration','Unconfirmed spreadsheet import')",
            ("$created", DateTime.UtcNow.AddDays(-5).ToString("O")), ("$sent", DateTime.UtcNow.AddDays(-4).ToString("O")), ("$received", DateTime.UtcNow.AddDays(-3).ToString("O")), ("$created2", DateTime.UtcNow.AddHours(-10).ToString("O")));
        Execute(db, transaction, "INSERT INTO WarehouseTransferLines(TransferId,WheelSku,Quantity) VALUES('TRN-00991','CW-18-003',4),('TRN-00991','CW-17-007',2),('TRN-00992','CW-16-001',6)");
        Execute(db, transaction, "INSERT INTO CycleCounts(Id,WarehouseId,WheelSku,ExpectedQty,CountedQty,Status,CountedUtc,Operator,Comment) VALUES('CNT-00081',1,'CW-17-007',18,17,'POSTED',$old,'wendy','One display wheel was not tagged'),('CNT-00082',2,'CW-20-005',18,18,'POSTED',$old2,'wendy','No variance')",
            ("$old", DateTime.UtcNow.AddDays(-7).ToString("O")), ("$old2", DateTime.UtcNow.AddDays(-7).AddMinutes(25).ToString("O")));
        Execute(db, transaction, "INSERT INTO BackOfficeCases(Id,CaseType,Reference,Status,Priority,Owner,Summary,CreatedUtc,UpdatedUtc) VALUES('CASE-2401','ORDER','ORD-50005','OPEN','HIGH','support','Paid order has failed notification',$created,$created),('CASE-2402','STOCK','CW-17-007','WAITING','NORMAL','warehouse','Supplier and local quantities disagree',$created2,$created2)",
            ("$created", DateTime.UtcNow.AddDays(-2).ToString("O")), ("$created2", DateTime.UtcNow.AddDays(-1).ToString("O")));
        Execute(db, transaction, "INSERT INTO BackOfficeCaseNotes(CaseId,Author,Body,CreatedUtc) VALUES('CASE-2401','support','Payment reference verified; do not charge again.',$created),('CASE-2402','warehouse','Waiting for nightly supplier file.',$created2)",
            ("$created", DateTime.UtcNow.AddDays(-2).AddMinutes(14).ToString("O")), ("$created2", DateTime.UtcNow.AddHours(-12).ToString("O")));
        Execute(db, transaction, "INSERT INTO LegacyJobs(JobName,LastStartedUtc,LastCompletedUtc,LastStatus,RowsAffected,Message) VALUES('NIGHTLY_CLOSE',$old,$old2,'OK',7,'Legacy daily close completed'),('STOCK_RECONCILE',$old,$old2,'WARN',2,'Two stock variances remain')",
            ("$old", DateTime.UtcNow.AddDays(-1).AddMinutes(-4).ToString("O")), ("$old2", DateTime.UtcNow.AddDays(-1).ToString("O")));
        transaction.Commit();
    }

    // These helpers accumulated here because the original desktop client called the database object directly.
    // Newer MVC code still calls several of them, while other screens copy the same SQL into controllers.
    public Dictionary<string, int> ReadTableCounts()
    {
        var names = new[] { "Users", "Wheels", "Stock", "Reservations", "Orders", "Notifications", "AuditEvents", "PurchaseOrders", "WarehouseTransfers", "BackOfficeCases" };
        var answer = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        using var db = Open();
        foreach (var name in names)
        {
            using var command = db.CreateCommand();
            command.CommandText = $"SELECT COUNT(*) FROM {name}";
            answer[name] = Convert.ToInt32(command.ExecuteScalar());
        }
        return answer;
    }

    public List<string> RunCompatibilityChecks()
    {
        var messages = new List<string>();
        using var db = Open();
        using (var command = db.CreateCommand())
        {
            command.CommandText = "PRAGMA integrity_check";
            messages.Add("sqlite=" + Convert.ToString(command.ExecuteScalar()));
        }
        Check(messages, db, "orders_without_payment", "SELECT COUNT(*) FROM Orders o WHERE NOT EXISTS(SELECT 1 FROM PaymentAttempts p WHERE p.OrderId=o.Id)");
        Check(messages, db, "negative_available", "SELECT COUNT(*) FROM Stock WHERE OnHand-Reserved<0");
        Check(messages, db, "completed_reservations_without_order", "SELECT COUNT(*) FROM Reservations r WHERE Status='COMPLETED' AND NOT EXISTS(SELECT 1 FROM Orders o WHERE o.ReservationId=r.Id)");
        Check(messages, db, "orphan_notifications", "SELECT COUNT(*) FROM Notifications n WHERE NOT EXISTS(SELECT 1 FROM Orders o WHERE o.Id=n.OrderId)");
        Check(messages, db, "open_transfers_without_lines", "SELECT COUNT(*) FROM WarehouseTransfers t WHERE t.Status<>'CANCELLED' AND NOT EXISTS(SELECT 1 FROM WarehouseTransferLines l WHERE l.TransferId=t.Id)");
        Check(messages, db, "purchase_orders_without_lines", "SELECT COUNT(*) FROM PurchaseOrders p WHERE NOT EXISTS(SELECT 1 FROM PurchaseOrderLines l WHERE l.PurchaseOrderId=p.Id)");
        return messages;
    }

    public string BuildTextSnapshot()
    {
        var lines = new List<string> { "CARWHEEL-2000 DATABASE SNAPSHOT", "utc=" + DateTime.UtcNow.ToString("O"), "path=" + DatabasePath };
        foreach (var count in ReadTableCounts().OrderBy(x => x.Key)) lines.Add($"table.{count.Key}={count.Value}");
        lines.AddRange(RunCompatibilityChecks().Select(x => "check." + x));
        using var db = Open();
        using var flags = db.CreateCommand();
        flags.CommandText = "SELECT Key,Value,Comment FROM FeatureFlags ORDER BY Key";
        using var reader = flags.ExecuteReader();
        while (reader.Read()) lines.Add($"flag.{reader.GetString(0)}={reader.GetString(1)}|{reader.GetString(2)}");
        return string.Join(Environment.NewLine, lines);
    }

    public int RepairMissingNotificationStatus(bool dryRun)
    {
        using var db = Open();
        using var count = db.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM Orders WHERE NotificationStatus IS NULL OR trim(NotificationStatus)=''";
        var candidates = Convert.ToInt32(count.ExecuteScalar());
        if (dryRun || candidates == 0) return candidates;
        using var update = db.CreateCommand();
        update.CommandText = "UPDATE Orders SET NotificationStatus='UNKNOWN' WHERE NotificationStatus IS NULL OR trim(NotificationStatus)=''";
        return update.ExecuteNonQuery();
    }

    public int NormalizeOldStatuses(bool dryRun)
    {
        using var db = Open();
        using var count = db.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM Orders WHERE Status IN ('PAYMENT_OK','DESPATCHED','EMAIL_ERROR')";
        var candidates = Convert.ToInt32(count.ExecuteScalar());
        if (dryRun || candidates == 0) return candidates;
        using var transaction = db.BeginTransaction();
        Execute(db, transaction, "UPDATE Orders SET Status='PAID' WHERE Status='PAYMENT_OK'");
        Execute(db, transaction, "UPDATE Orders SET Status='SHIPPED' WHERE Status='DESPATCHED'");
        // EMAIL_ERROR is preserved because support reports rely on this old overload of order status.
        transaction.Commit();
        return candidates;
    }

    public long DatabaseFileSize()
    {
        try { return new FileInfo(DatabasePath).Length; }
        catch { return -1; }
    }

    public DateTime? LastBusinessActivityUtc()
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT MAX(moment) FROM (SELECT MAX(CreatedUtc) moment FROM Orders UNION ALL SELECT MAX(CreatedUtc) FROM Reservations UNION ALL SELECT MAX(CreatedUtc) FROM AuditEvents)";
        var value = Convert.ToString(command.ExecuteScalar());
        return DateTime.TryParse(value, out var parsed) ? parsed : null;
    }

    public void WriteLegacyJobResult(string jobName, DateTime started, string status, int rows, string message)
    {
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "INSERT INTO LegacyJobs(JobName,LastStartedUtc,LastCompletedUtc,LastStatus,RowsAffected,Message) VALUES($name,$start,$end,$status,$rows,$message) ON CONFLICT(JobName) DO UPDATE SET LastStartedUtc=$start,LastCompletedUtc=$end,LastStatus=$status,RowsAffected=$rows,Message=$message";
        command.Parameters.AddWithValue("$name", jobName);
        command.Parameters.AddWithValue("$start", started.ToString("O"));
        command.Parameters.AddWithValue("$end", DateTime.UtcNow.ToString("O"));
        command.Parameters.AddWithValue("$status", status);
        command.Parameters.AddWithValue("$rows", rows);
        command.Parameters.AddWithValue("$message", message);
        command.ExecuteNonQuery();
    }

    public List<LegacyDataBag> ReadLegacyJobs()
    {
        var result = new List<LegacyDataBag>();
        using var db = Open();
        using var command = db.CreateCommand();
        command.CommandText = "SELECT JobName,LastStartedUtc,LastCompletedUtc,LastStatus,RowsAffected,Message FROM LegacyJobs ORDER BY JobName";
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new LegacyDataBag()
                .Put("JobName", reader.GetString(0)).Put("Started", reader.GetString(1))
                .Put("Completed", reader.GetString(2)).Put("Status", reader.GetString(3))
                .Put("Rows", reader.GetInt32(4)).Put("Message", reader.GetString(5)));
        }
        return result;
    }

    private static void Check(List<string> messages, SqliteConnection db, string name, string sql)
    {
        using var command = db.CreateCommand();
        command.CommandText = sql;
        messages.Add(name + "=" + Convert.ToInt32(command.ExecuteScalar()));
    }

    private static void Execute(SqliteConnection db, SqliteTransaction transaction, string sql, params (string Name, object Value)[] parameters)
    {
        using var command = db.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        foreach (var parameter in parameters) command.Parameters.AddWithValue(parameter.Name, parameter.Value);
        command.ExecuteNonQuery();
    }

    private const string Schema = """
        PRAGMA journal_mode=WAL;
        CREATE TABLE IF NOT EXISTS Users (Id INTEGER PRIMARY KEY, UserName TEXT NOT NULL UNIQUE, PasswordHash TEXT NOT NULL, DisplayName TEXT NOT NULL, Role TEXT NOT NULL, Email TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS Wheels (Sku TEXT PRIMARY KEY, Brand TEXT NOT NULL, Model TEXT NOT NULL, Diameter INTEGER NOT NULL, Width REAL NOT NULL, BoltPattern TEXT NOT NULL, PriceCents INTEGER NOT NULL, Description TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS Fitments (Id INTEGER PRIMARY KEY AUTOINCREMENT, Make TEXT NOT NULL, Model TEXT NOT NULL, YearFrom INTEGER NOT NULL, YearTo INTEGER NOT NULL, WheelSku TEXT NOT NULL REFERENCES Wheels(Sku));
        CREATE TABLE IF NOT EXISTS Warehouses (Id INTEGER PRIMARY KEY, Code TEXT NOT NULL, Name TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS Stock (Id INTEGER PRIMARY KEY AUTOINCREMENT, WheelSku TEXT NOT NULL REFERENCES Wheels(Sku), WarehouseId INTEGER NOT NULL REFERENCES Warehouses(Id), OnHand INTEGER NOT NULL, Reserved INTEGER NOT NULL, LastUpdatedUtc TEXT NOT NULL, UNIQUE(WheelSku,WarehouseId));
        CREATE TABLE IF NOT EXISTS Reservations (Id TEXT PRIMARY KEY, UserId INTEGER NOT NULL REFERENCES Users(Id), WarehouseId INTEGER NOT NULL REFERENCES Warehouses(Id), Status TEXT NOT NULL, CreatedUtc TEXT NOT NULL, ExpiresUtc TEXT NOT NULL, TotalCents INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS ReservationLines (Id INTEGER PRIMARY KEY AUTOINCREMENT, ReservationId TEXT NOT NULL REFERENCES Reservations(Id), WheelSku TEXT NOT NULL REFERENCES Wheels(Sku), Quantity INTEGER NOT NULL, UnitPriceCents INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS Orders (Id TEXT PRIMARY KEY, UserId INTEGER NOT NULL REFERENCES Users(Id), ReservationId TEXT NOT NULL, Status TEXT NOT NULL, TotalCents INTEGER NOT NULL, PaymentReference TEXT NOT NULL, CreatedUtc TEXT NOT NULL, NotificationStatus TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS OrderLines (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrderId TEXT NOT NULL REFERENCES Orders(Id), WheelSku TEXT NOT NULL, Quantity INTEGER NOT NULL, UnitPriceCents INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS PaymentAttempts (Id TEXT PRIMARY KEY, OrderId TEXT, ReservationId TEXT NOT NULL, Status TEXT NOT NULL, AmountCents INTEGER NOT NULL, Reference TEXT NOT NULL, CreatedUtc TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS Notifications (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrderId TEXT NOT NULL, Recipient TEXT NOT NULL, Status TEXT NOT NULL, Attempts INTEGER NOT NULL, LastError TEXT, UpdatedUtc TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS AuditEvents (Id INTEGER PRIMARY KEY AUTOINCREMENT, Category TEXT NOT NULL, Message TEXT NOT NULL, CreatedUtc TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS CustomerVehicles (Id INTEGER PRIMARY KEY AUTOINCREMENT, UserId INTEGER NOT NULL REFERENCES Users(Id), Nickname TEXT NOT NULL, Make TEXT NOT NULL, Model TEXT NOT NULL, VehicleYear INTEGER NOT NULL, BoltPattern TEXT NOT NULL, PreferredDiameter INTEGER NOT NULL, CreatedUtc TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS Coupons (Code TEXT PRIMARY KEY, Description TEXT NOT NULL, PercentOff INTEGER NOT NULL, FixedOffCents INTEGER NOT NULL, MinimumCents INTEGER NOT NULL, StartsUtc TEXT NOT NULL, EndsUtc TEXT NOT NULL, Active INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS Quotes (Id TEXT PRIMARY KEY, UserId INTEGER NOT NULL REFERENCES Users(Id), WheelSku TEXT NOT NULL REFERENCES Wheels(Sku), Quantity INTEGER NOT NULL, SubtotalCents INTEGER NOT NULL, DiscountCents INTEGER NOT NULL, TaxCents INTEGER NOT NULL, ShippingCents INTEGER NOT NULL, TotalCents INTEGER NOT NULL, CouponCode TEXT, Postcode TEXT NOT NULL, CreatedUtc TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS SupportNotes (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrderId TEXT NOT NULL REFERENCES Orders(Id), UserId INTEGER NOT NULL REFERENCES Users(Id), Note TEXT NOT NULL, Visibility TEXT NOT NULL, CreatedUtc TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS Shipments (Id INTEGER PRIMARY KEY AUTOINCREMENT, OrderId TEXT NOT NULL REFERENCES Orders(Id), Carrier TEXT NOT NULL, TrackingCode TEXT NOT NULL, Status TEXT NOT NULL, EstimatedUtc TEXT NOT NULL, UpdatedUtc TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS Returns (Id TEXT PRIMARY KEY, OrderId TEXT NOT NULL REFERENCES Orders(Id), Reason TEXT NOT NULL, Status TEXT NOT NULL, RefundCents INTEGER NOT NULL, CreatedUtc TEXT NOT NULL, UpdatedUtc TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS SupplierSnapshots (Id INTEGER PRIMARY KEY AUTOINCREMENT, WheelSku TEXT NOT NULL REFERENCES Wheels(Sku), WarehouseId INTEGER NOT NULL REFERENCES Warehouses(Id), AvailableUnits INTEGER NOT NULL, CapturedUtc TEXT NOT NULL, Source TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS DailyReports (Id INTEGER PRIMARY KEY AUTOINCREMENT, ReportDate TEXT NOT NULL UNIQUE, OrdersCount INTEGER NOT NULL, RevenueCents INTEGER NOT NULL, ReservationsExpired INTEGER NOT NULL, StockAlerts INTEGER NOT NULL, GeneratedUtc TEXT NOT NULL, Payload TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS FeatureFlags (Key TEXT PRIMARY KEY, Value TEXT NOT NULL, ChangedUtc TEXT NOT NULL, Comment TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS StockMovements (Id INTEGER PRIMARY KEY AUTOINCREMENT, WheelSku TEXT NOT NULL REFERENCES Wheels(Sku), WarehouseId INTEGER NOT NULL REFERENCES Warehouses(Id), MovementType TEXT NOT NULL, Quantity INTEGER NOT NULL, Reference TEXT NOT NULL, CreatedUtc TEXT NOT NULL, Operator TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS PurchaseOrders (Id TEXT PRIMARY KEY, SupplierCode TEXT NOT NULL, WarehouseId INTEGER NOT NULL REFERENCES Warehouses(Id), Status TEXT NOT NULL, ExpectedUtc TEXT NOT NULL, CreatedUtc TEXT NOT NULL, ReceivedUtc TEXT, Operator TEXT NOT NULL, Notes TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS PurchaseOrderLines (Id INTEGER PRIMARY KEY AUTOINCREMENT, PurchaseOrderId TEXT NOT NULL REFERENCES PurchaseOrders(Id), WheelSku TEXT NOT NULL REFERENCES Wheels(Sku), OrderedQty INTEGER NOT NULL, ReceivedQty INTEGER NOT NULL, UnitCostCents INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS WarehouseTransfers (Id TEXT PRIMARY KEY, FromWarehouseId INTEGER NOT NULL REFERENCES Warehouses(Id), ToWarehouseId INTEGER NOT NULL REFERENCES Warehouses(Id), Status TEXT NOT NULL, CreatedUtc TEXT NOT NULL, DispatchedUtc TEXT, CompletedUtc TEXT, Operator TEXT NOT NULL, Notes TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS WarehouseTransferLines (Id INTEGER PRIMARY KEY AUTOINCREMENT, TransferId TEXT NOT NULL REFERENCES WarehouseTransfers(Id), WheelSku TEXT NOT NULL REFERENCES Wheels(Sku), Quantity INTEGER NOT NULL);
        CREATE TABLE IF NOT EXISTS CycleCounts (Id TEXT PRIMARY KEY, WarehouseId INTEGER NOT NULL REFERENCES Warehouses(Id), WheelSku TEXT NOT NULL REFERENCES Wheels(Sku), ExpectedQty INTEGER NOT NULL, CountedQty INTEGER NOT NULL, Status TEXT NOT NULL, CountedUtc TEXT NOT NULL, Operator TEXT NOT NULL, Comment TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS BackOfficeCases (Id TEXT PRIMARY KEY, CaseType TEXT NOT NULL, Reference TEXT NOT NULL, Status TEXT NOT NULL, Priority TEXT NOT NULL, Owner TEXT NOT NULL, Summary TEXT NOT NULL, CreatedUtc TEXT NOT NULL, UpdatedUtc TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS BackOfficeCaseNotes (Id INTEGER PRIMARY KEY AUTOINCREMENT, CaseId TEXT NOT NULL REFERENCES BackOfficeCases(Id), Author TEXT NOT NULL, Body TEXT NOT NULL, CreatedUtc TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS LegacyJobs (JobName TEXT PRIMARY KEY, LastStartedUtc TEXT NOT NULL, LastCompletedUtc TEXT NOT NULL, LastStatus TEXT NOT NULL, RowsAffected INTEGER NOT NULL, Message TEXT NOT NULL);
        CREATE TABLE IF NOT EXISTS LegacyModuleRecords (Id INTEGER PRIMARY KEY AUTOINCREMENT, ModuleCode TEXT NOT NULL, RecordType TEXT NOT NULL, ExternalRef TEXT NOT NULL, Status TEXT NOT NULL, AmountCents INTEGER NOT NULL, Quantity INTEGER NOT NULL, WarehouseId INTEGER, Sku TEXT, CustomerEmail TEXT NOT NULL, Payload TEXT NOT NULL, CreatedUtc TEXT NOT NULL, UpdatedUtc TEXT NOT NULL, Operator TEXT NOT NULL);
        CREATE INDEX IF NOT EXISTS IX_LegacyModuleRecords_ModuleStatus ON LegacyModuleRecords(ModuleCode,Status);
        CREATE INDEX IF NOT EXISTS IX_LegacyModuleRecords_ExternalRef ON LegacyModuleRecords(ExternalRef);
        CREATE TABLE IF NOT EXISTS LegacyModuleEvents (Id INTEGER PRIMARY KEY AUTOINCREMENT, ModuleCode TEXT NOT NULL, RecordId INTEGER, EventType TEXT NOT NULL, OldStatus TEXT NOT NULL, NewStatus TEXT NOT NULL, AmountCents INTEGER NOT NULL, Quantity INTEGER NOT NULL, Message TEXT NOT NULL, CreatedUtc TEXT NOT NULL, Operator TEXT NOT NULL);
        CREATE INDEX IF NOT EXISTS IX_LegacyModuleEvents_ModuleRecord ON LegacyModuleEvents(ModuleCode,RecordId);
        CREATE TABLE IF NOT EXISTS LegacyModuleSettings (ModuleCode TEXT NOT NULL, SettingKey TEXT NOT NULL, SettingValue TEXT NOT NULL, ChangedUtc TEXT NOT NULL, ChangedBy TEXT NOT NULL, Comment TEXT NOT NULL, PRIMARY KEY(ModuleCode,SettingKey));
        CREATE TABLE IF NOT EXISTS LegacyModuleRuns (Id INTEGER PRIMARY KEY AUTOINCREMENT, ModuleCode TEXT NOT NULL, Operation TEXT NOT NULL, Operator TEXT NOT NULL, StartedUtc TEXT NOT NULL, CompletedUtc TEXT NOT NULL, Status TEXT NOT NULL, Affected INTEGER NOT NULL, Message TEXT NOT NULL);
        CREATE INDEX IF NOT EXISTS IX_LegacyModuleRuns_Module ON LegacyModuleRuns(ModuleCode,Id DESC);
        """;
}

internal static class SqliteProviderBootstrap
{
    private static readonly object Gate = new();
    private static bool _initialized;

    public static void EnsureInitialized()
    {
        if (_initialized) return;
        lock (Gate)
        {
            if (_initialized) return;
            SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_sqlite3());
            SQLitePCL.raw.FreezeProvider();
            _initialized = true;
        }
    }
}
