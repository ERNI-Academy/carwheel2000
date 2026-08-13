using CarWheel2000.Legacy;
using CarWheel2000.Models;

namespace CarWheel2000.Reporting;

public sealed class DailyReportBuilder(LegacyDatabase database)
{
    public DailyReportVm Generate(DateOnly date)
    {
        var from = date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        var until = from.AddDays(1);
        var orders = Convert.ToInt32(LegacySql.One(database, "SELECT COUNT(*) FROM Orders WHERE CreatedUtc >= $from AND CreatedUtc < $until", ("$from", from.ToString("O")), ("$until", until.ToString("O"))));
        var revenue = Convert.ToInt64(LegacySql.One(database, "SELECT COALESCE(SUM(TotalCents),0) FROM Orders WHERE CreatedUtc >= $from AND CreatedUtc < $until", ("$from", from.ToString("O")), ("$until", until.ToString("O"))));
        var expired = Convert.ToInt32(LegacySql.One(database, "SELECT COUNT(*) FROM Reservations WHERE Status='EXPIRED' AND ExpiresUtc >= $from AND ExpiresUtc < $until", ("$from", from.ToString("O")), ("$until", until.ToString("O"))));
        var alerts = Convert.ToInt32(LegacySql.One(database, "SELECT COUNT(*) FROM Stock WHERE OnHand-Reserved < 4"));
        var generated = DateTime.UtcNow;
        var payload = $"orders={orders}|revenue={revenue / 100m:0.00}|expired={expired}|alerts={alerts}";
        LegacySql.Run(database, "INSERT INTO DailyReports(ReportDate,OrdersCount,RevenueCents,ReservationsExpired,StockAlerts,GeneratedUtc,Payload) VALUES($date,$orders,$revenue,$expired,$alerts,$now,$payload) ON CONFLICT(ReportDate) DO UPDATE SET OrdersCount=$orders,RevenueCents=$revenue,ReservationsExpired=$expired,StockAlerts=$alerts,GeneratedUtc=$now,Payload=$payload",
            ("$date", date.ToString("yyyy-MM-dd")), ("$orders", orders), ("$revenue", revenue), ("$expired", expired), ("$alerts", alerts), ("$now", generated.ToString("O")), ("$payload", payload));
        return new DailyReportVm { ReportDate = date.ToString("yyyy-MM-dd"), OrdersCount = orders, RevenueCents = revenue, ReservationsExpired = expired, StockAlerts = alerts, GeneratedUtc = generated, Payload = payload };
    }
}
