using System.Globalization;
using CarWheel2000.Models;

namespace CarWheel2000.Suppliers;

public sealed class SupplierFeedParser
{
    public IReadOnlyList<SupplierFeedRow> Parse(string content)
    {
        var rows = new List<SupplierFeedRow>();
        using var reader = new StringReader(content.Replace("\r\n", "\n"));
        var header = reader.ReadLine();
        if (header == null || !header.StartsWith("PART;DEPOT;AVAILABLE;DEALER_PRICE", StringComparison.OrdinalIgnoreCase))
            throw new FormatException("Supplier feed header was not recognized.");
        string? line;
        var number = 1;
        while ((line = reader.ReadLine()) != null)
        {
            number++;
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#')) continue;
            var cells = SplitOldCsv(line);
            if (cells.Count != 4) throw new FormatException($"Supplier feed line {number} has {cells.Count} columns.");
            if (!int.TryParse(cells[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var units)) throw new FormatException($"Invalid unit count on line {number}.");
            if (!decimal.TryParse(cells[3].Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out var price)) throw new FormatException($"Invalid dealer price on line {number}.");
            rows.Add(new SupplierFeedRow { SupplierSku = cells[0].Trim(), DepotCode = cells[1].Trim(), AvailableUnits = units, DealerPrice = price, RawLine = line });
        }
        return rows;
    }

    private static List<string> SplitOldCsv(string line)
    {
        var result = new List<string>();
        var value = new System.Text.StringBuilder();
        var quoted = false;
        foreach (var character in line)
        {
            if (character == '"') { quoted = !quoted; continue; }
            if (character == ';' && !quoted) { result.Add(value.ToString()); value.Clear(); }
            else value.Append(character);
        }
        result.Add(value.ToString());
        return result;
    }
}
