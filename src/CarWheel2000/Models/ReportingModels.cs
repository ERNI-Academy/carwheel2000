namespace CarWheel2000.Models;

public sealed class DailyReportVm
{
    public string ReportDate { get; set; } = "";
    public int OrdersCount { get; set; }
    public long RevenueCents { get; set; }
    public int ReservationsExpired { get; set; }
    public int StockAlerts { get; set; }
    public DateTime GeneratedUtc { get; set; }
    public string Payload { get; set; } = "";
    public decimal Revenue => RevenueCents / 100m;
}

public sealed class OperationsDashboardVm
{
    public int ActiveReservations { get; set; }
    public int PendingNotifications { get; set; }
    public int LowStockRows { get; set; }
    public int OpenReturns { get; set; }
    public long PaidRevenueCents { get; set; }
    public List<DailyReportVm> Reports { get; set; } = [];
    public decimal PaidRevenue => PaidRevenueCents / 100m;
}

public sealed class StockAlertVm
{
    public string Sku { get; set; } = "";
    public string Warehouse { get; set; } = "";
    public int OnHand { get; set; }
    public int Reserved { get; set; }
    public int Available { get; set; }
    public string Severity { get; set; } = "";
}
