using System.Collections;

namespace CarWheel2000.Legacy;

public sealed class LegacyDataBag : IEnumerable<KeyValuePair<string, object?>>
{
    private readonly Dictionary<string, object?> _data = new(StringComparer.OrdinalIgnoreCase);

    public object? this[string key]
    {
        get => _data.TryGetValue(key, out var value) ? value : null;
        set => _data[key] = value;
    }

    public string Text(string key, string fallback = "") => this[key] is null ? fallback : Convert.ToString(this[key]) ?? fallback;
    public int Number(string key, int fallback = 0) => int.TryParse(Text(key), out var value) ? value : fallback;
    public long Long(string key, long fallback = 0) => long.TryParse(Text(key), out var value) ? value : fallback;
    public bool Has(string key) => _data.ContainsKey(key) && this[key] != null;
    public LegacyDataBag Put(string key, object? value) { this[key] = value; return this; }
    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => _data.GetEnumerator();
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
