using CarWheel2000.Models;

namespace CarWheel2000.Legacy;

public sealed class CatalogCache(LegacyDatabase db)
{
    private static List<CatalogItem>? _allWheels;
    private static DateTime _loadedAt;
    public static int AgeSeconds => _allWheels == null ? -1 : Math.Max(0, (int)DateTime.UtcNow.Subtract(_loadedAt).TotalSeconds);

    public List<CatalogItem> GetEverything()
    {
        if (_allWheels != null && DateTime.UtcNow.Subtract(_loadedAt).TotalSeconds < 30)
            return _allWheels;

        var result = new List<CatalogItem>();
        using var cn = db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            SELECT w.Sku,w.Brand,w.Model,w.Diameter,w.Width,w.BoltPattern,w.PriceCents,w.Description,
                   COALESCE(SUM(s.OnHand-s.Reserved),0), COALESCE(f.Make || ' ' || f.Model || ' ' || f.YearFrom || '-' || f.YearTo,'Universal')
            FROM Wheels w
            LEFT JOIN Stock s ON s.WheelSku=w.Sku
            LEFT JOIN Fitments f ON f.WheelSku=w.Sku
            GROUP BY w.Sku,w.Brand,w.Model,w.Diameter,w.Width,w.BoltPattern,w.PriceCents,w.Description,f.Make,f.Model,f.YearFrom,f.YearTo
            ORDER BY w.Brand,w.Model
            """;
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            result.Add(new CatalogItem
            {
                Sku = reader.GetString(0), Brand = reader.GetString(1), Model = reader.GetString(2),
                Diameter = reader.GetInt32(3), Width = Convert.ToDecimal(reader.GetDouble(4)),
                BoltPattern = reader.GetString(5), PriceCents = reader.GetInt64(6), Description = reader.GetString(7),
                Available = reader.GetInt32(8), Fitment = reader.GetString(9)
            });
        }

        _allWheels = result;
        _loadedAt = DateTime.UtcNow;
        return result;
    }

    public List<CatalogItem> Search(string? q, string? make, int? diameter)
    {
        IEnumerable<CatalogItem> rows = GetEverything();
        if (!string.IsNullOrWhiteSpace(q)) rows = rows.Where(x => (x.Brand + " " + x.Model + " " + x.Sku).Contains(q, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(make)) rows = rows.Where(x => x.Fitment.StartsWith(make, StringComparison.OrdinalIgnoreCase));
        if (diameter.HasValue) rows = rows.Where(x => x.Diameter == diameter.Value);
        return rows.ToList();
    }

    public CatalogItem? Find(string sku) => GetEverything().FirstOrDefault(x => x.Sku.Equals(sku, StringComparison.OrdinalIgnoreCase));

    // Only the overnight importer calls this in the old system. Interactive stock changes never did.
    public static void FlushAll() => _allWheels = null;
}
