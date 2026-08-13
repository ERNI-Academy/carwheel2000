using CarWheel2000.Legacy;
using CarWheel2000.Models;

namespace CarWheel2000.Fitment;

public sealed class LegacyFitmentLookup(LegacyDatabase database)
{
    private static readonly Dictionary<string, FitmentResult> Recent = new(StringComparer.OrdinalIgnoreCase);

    public FitmentResult Check(FitmentCheckRequest request)
    {
        var key = $"{request.Sku}|{request.Make}|{request.Model}|{request.VehicleYear}";
        if (Recent.TryGetValue(key, out var cached)) return cached;
        using var cn = database.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = """
            SELECT w.BoltPattern,f.Make,f.Model,f.YearFrom,f.YearTo
            FROM Wheels w LEFT JOIN Fitments f ON f.WheelSku=w.Sku
            WHERE w.Sku=$sku
            """;
        cmd.Parameters.AddWithValue("$sku", request.Sku);
        using var reader = cmd.ExecuteReader();
        if (!reader.Read()) return new FitmentResult { Fits = false, Message = "Unknown wheel", Confidence = "NONE" };
        var bolt = reader.GetString(0);
        var fits = string.Equals(reader.IsDBNull(1) ? "" : reader.GetString(1), request.Make, StringComparison.OrdinalIgnoreCase)
            && string.Equals(reader.IsDBNull(2) ? "" : reader.GetString(2), request.Model, StringComparison.OrdinalIgnoreCase)
            && request.VehicleYear >= (reader.IsDBNull(3) ? 0 : reader.GetInt32(3))
            && request.VehicleYear <= (reader.IsDBNull(4) ? 9999 : reader.GetInt32(4));
        var result = new FitmentResult
        {
            Fits = fits, Confidence = fits ? "CATALOG" : "LOW", ActualBoltPattern = bolt,
            Message = fits ? "Catalog lists this wheel for the vehicle." : "No exact catalog row matched; manual verification is required.",
            Source = "Fitments-2007"
        };
        if (Recent.Count > 100) Recent.Clear();
        Recent[key] = result;
        return result;
    }
}
