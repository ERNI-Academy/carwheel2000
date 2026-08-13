using CarWheel2000.Integrations;
using CarWheel2000.Fitment;
using CarWheel2000.Inventory;
using CarWheel2000.Orders;
using CarWheel2000.Pricing;
using CarWheel2000.Reporting;
using CarWheel2000.Support;
using CarWheel2000.Suppliers;
using CarWheel2000.RegionalModules;

namespace CarWheel2000.Legacy;

public static class ServiceLocator
{
    private static readonly object Gate = new();
    public static LegacyDatabase Database { get; private set; } = null!;
    public static CatalogCache Catalog { get; private set; } = null!;
    public static LegacyPaymentGateway Payments { get; private set; } = null!;
    public static OldSupplierClient Supplier { get; private set; } = null!;
    public static LegacyMailSender Mail { get; private set; } = null!;
    public static ReservationSweeper Sweeper { get; private set; } = null!;
    public static NotificationWorker Notifications { get; private set; } = null!;
    public static DailyReportThread DailyReports { get; private set; } = null!;
    public static SupplierSnapshotThread SupplierPolling { get; private set; } = null!;
    public static LegacyAudit Audit { get; private set; } = null!;
    public static LegacyFeatureFlags Flags { get; private set; } = null!;
    public static LegacyPricingEngine Pricing { get; private set; } = null!;
    public static LegacyFitmentLookup Fitment { get; private set; } = null!;
    public static SupportNoteManager SupportNotes { get; private set; } = null!;
    public static ReturnManager Returns { get; private set; } = null!;
    public static OrderTimelineBuilder Timeline { get; private set; } = null!;
    public static ShipmentRepository Shipments { get; private set; } = null!;
    public static LegacyFulfillmentDesk Fulfillment { get; private set; } = null!;
    public static LegacyAvailabilityReader Availability { get; private set; } = null!;
    public static SupplierSnapshotRepository SupplierSnapshots { get; private set; } = null!;
    public static StockMovementWriter StockMovements { get; private set; } = null!;
    public static StockHistoryReader StockHistory { get; private set; } = null!;
    public static OperationsReportReader OperationsReports { get; private set; } = null!;
    public static DailyReportBuilder ReportBuilder { get; private set; } = null!;
    public static LegacyBackOfficeManager BackOffice { get; private set; } = null!;
    public static RegionalModuleRegistry RegionalModules { get; private set; } = null!;
    public static int ReservationTtlSeconds { get; private set; }

    public static void Configure(string databasePath, int ttlSeconds, int sweepSeconds)
    {
        lock (Gate)
        {
            StopWorkers();
            Database = new LegacyDatabase(databasePath);
            Catalog = new CatalogCache(Database);
            Payments = new LegacyPaymentGateway();
            Supplier = new OldSupplierClient();
            Mail = new LegacyMailSender();
            Audit = new LegacyAudit(Database);
            Flags = new LegacyFeatureFlags(Database);
            var shipping = new LegacyShippingDesk();
            Pricing = new LegacyPricingEngine(Database, shipping, new LegacyDiscountEngine(Database), new LegacyTaxRules());
            Fitment = new LegacyFitmentLookup(Database);
            SupportNotes = new SupportNoteManager(Database, Audit);
            Returns = new ReturnManager(Database);
            Timeline = new OrderTimelineBuilder(Database);
            Shipments = new ShipmentRepository(Database);
            Fulfillment = new LegacyFulfillmentDesk();
            Availability = new LegacyAvailabilityReader(Database);
            SupplierSnapshots = new SupplierSnapshotRepository(Database);
            StockMovements = new StockMovementWriter(Database);
            StockHistory = new StockHistoryReader(Database);
            OperationsReports = new OperationsReportReader(Database);
            ReportBuilder = new DailyReportBuilder(Database);
            BackOffice = new LegacyBackOfficeManager(Database, Audit, StockMovements);
            RegionalModules = new RegionalModuleRegistry(Database, Audit);
            ReservationTtlSeconds = Math.Clamp(ttlSeconds, 10, 3600);
            Sweeper = new ReservationSweeper(Database, Math.Clamp(sweepSeconds, 1, 60));
            Notifications = new NotificationWorker(Database, Mail);
            DailyReports = new DailyReportThread(ReportBuilder);
            SupplierPolling = new SupplierSnapshotThread(Database, Supplier, SupplierSnapshots);
        }
    }

    public static void StartWorkers()
    {
        Sweeper.Start();
        Notifications.Start();
        DailyReports.Start();
        SupplierPolling.Start();
    }

    public static void StopWorkers()
    {
        try { Sweeper?.Stop(); } catch { /* Old shutdown code never blocked application exit. */ }
        try { Notifications?.Stop(); } catch { }
        try { DailyReports?.Stop(); } catch { }
        try { SupplierPolling?.Stop(); } catch { }
    }
}
