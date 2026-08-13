using System.Text;
using CarWheel2000.Models;

namespace CarWheel2000.Reporting;

public sealed class LegacyCsvExporter
{
    public byte[] StockAlerts(IEnumerable<StockAlertVm> alerts)
    {
        var text = new StringBuilder("PART;DEPOT;ON_HAND;RESERVED;AVAILABLE;SEVERITY\r\n");
        foreach (var row in alerts)
            text.Append(Escape(row.Sku)).Append(';').Append(Escape(row.Warehouse)).Append(';').Append(row.OnHand).Append(';').Append(row.Reserved).Append(';').Append(row.Available).Append(';').Append(row.Severity).Append("\r\n");
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(text.ToString())).ToArray();
    }

    private static string Escape(string value) => value.Contains(';') || value.Contains('"') ? '"' + value.Replace("\"", "\"\"") + '"' : value;
}
