using CarWheel2000.Legacy;
using CarWheel2000.Models;

namespace CarWheel2000.Reporting;

public sealed class OperationsReportReader(LegacyDatabase database)
{
    public OperationsDashboardVm Dashboard()
    {
        var vm = new OperationsDashboardVm
        {
            ActiveReservations = Convert.ToInt32(LegacySql.One(database, "SELECT COUNT(*) FROM Reservations WHERE Status='ACTIVE'")),
            PendingNotifications = Convert.ToInt32(LegacySql.One(database, "SELECT COUNT(*) FROM Notifications WHERE Status IN ('PENDING','FAILED')")),
            LowStockRows = Convert.ToInt32(LegacySql.One(database, "SELECT COUNT(*) FROM Stock WHERE OnHand-Reserved < 4")),
            OpenReturns = Convert.ToInt32(LegacySql.One(database, "SELECT COUNT(*) FROM Returns WHERE Status NOT IN ('CLOSED','REJECTED')")),
            PaidRevenueCents = Convert.ToInt64(LegacySql.One(database, "SELECT COALESCE(SUM(AmountCents),0) FROM PaymentAttempts WHERE Status='PAID'"))
        };
        vm.Reports = LegacySql.Rows(database, "SELECT ReportDate,OrdersCount,RevenueCents,ReservationsExpired,StockAlerts,GeneratedUtc,Payload FROM DailyReports ORDER BY ReportDate DESC LIMIT 30")
            .Select(x => new DailyReportVm { ReportDate = x.Text("ReportDate"), OrdersCount = x.Number("OrdersCount"), RevenueCents = x.Long("RevenueCents"), ReservationsExpired = x.Number("ReservationsExpired"), StockAlerts = x.Number("StockAlerts"), GeneratedUtc = DateTime.Parse(x.Text("GeneratedUtc")), Payload = x.Text("Payload") }).ToList();
        return vm;
    }

    public IReadOnlyList<StockAlertVm> LowStock()
        => LegacySql.Rows(database, "SELECT s.WheelSku,w.Name,s.OnHand,s.Reserved,s.OnHand-s.Reserved Available FROM Stock s JOIN Warehouses w ON w.Id=s.WarehouseId WHERE s.OnHand-s.Reserved < 4 ORDER BY Available,s.WheelSku")
            .Select(x => new StockAlertVm { Sku = x.Text("WheelSku"), Warehouse = x.Text("Name"), OnHand = x.Number("OnHand"), Reserved = x.Number("Reserved"), Available = x.Number("Available"), Severity = x.Number("Available") <= 0 ? "OUT" : "LOW" }).ToList();
}
