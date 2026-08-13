using CarWheel2000.Models;

namespace CarWheel2000.Legacy;

public sealed class LegacyFeatureFlags(LegacyDatabase database)
{
    private static Dictionary<string, string>? _values;
    private static DateTime _lastRead;

    public string Get(string key, string fallback = "")
    {
        LoadIfNeeded();
        return _values!.TryGetValue(key, out var value) ? value : fallback;
    }

    public bool IsOn(string key) => Get(key).Equals("true", StringComparison.OrdinalIgnoreCase) || Get(key) == "1";

    public IReadOnlyList<FeatureFlagVm> All()
    {
        var result = new List<FeatureFlagVm>();
        using var cn = database.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT Key,Value,ChangedUtc,Comment FROM FeatureFlags ORDER BY Key";
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) result.Add(new FeatureFlagVm { Key = reader.GetString(0), Value = reader.GetString(1), ChangedUtc = DateTime.Parse(reader.GetString(2)), Comment = reader.GetString(3) });
        return result;
    }

    private void LoadIfNeeded()
    {
        if (_values != null && DateTime.UtcNow.Subtract(_lastRead).TotalMinutes < 5) return;
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        using var cn = database.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT Key,Value FROM FeatureFlags";
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) values[reader.GetString(0)] = reader.GetString(1);
        _values = values;
        _lastRead = DateTime.UtcNow;
    }
}
