using System.Reflection;
using CarWheel2000.Legacy;

namespace CarWheel2000.RegionalModules;

// Reflection discovery replaced a 4,000-line hand-maintained switch in 2017.
// The global mutable caches and silent error handling were retained for compatibility.
public sealed class RegionalModuleRegistry
{
    private readonly LegacyDatabase _database;
    private readonly LegacyAudit _audit;
    private static readonly object Gate = new();
    private static readonly Dictionary<string, ILegacyRegionalModule> Modules = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, LegacyDataBag> DashboardCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<string, DateTime> DashboardTimes = new(StringComparer.OrdinalIgnoreCase);
    private static bool _loaded;

    public RegionalModuleRegistry(LegacyDatabase database, LegacyAudit audit)
    {
        _database = database;
        _audit = audit;
    }

    public IReadOnlyList<RegionalModuleCard> List()
    {
        EnsureLoaded();
        return Modules.Values
            .OrderBy(x => x.Region)
            .ThenBy(x => x.BusinessArea)
            .ThenBy(x => x.Code)
            .Select(x => new RegionalModuleCard(x.Code, x.Name, x.Region, x.BusinessArea, x.Revision, x.Operations.Count))
            .ToList();
    }

    public ILegacyRegionalModule? Find(string code)
    {
        EnsureLoaded();
        return Modules.TryGetValue(code ?? "", out var module) ? module : null;
    }

    public List<RegionalModuleCard> Filter(string? query, string? region, string? area)
    {
        query = (query ?? "").Trim();
        region = (region ?? "").Trim();
        area = (area ?? "").Trim();
        return List().Where(x =>
                (query.Length == 0 || x.Code.Contains(query, StringComparison.OrdinalIgnoreCase) || x.Name.Contains(query, StringComparison.OrdinalIgnoreCase)) &&
                (region.Length == 0 || x.Region.Equals(region, StringComparison.OrdinalIgnoreCase)) &&
                (area.Length == 0 || x.BusinessArea.Equals(area, StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    public LegacyDataBag Dashboard(string code, bool refresh)
    {
        var module = Find(code) ?? throw new KeyNotFoundException("Regional module was not found: " + code);
        lock (Gate)
        {
            if (!refresh && DashboardCache.TryGetValue(code, out var cached) && DashboardTimes.TryGetValue(code, out var at) && DateTime.UtcNow - at < TimeSpan.FromSeconds(45))
            {
                cached["RegistryCache"] = "HIT";
                return cached;
            }
            var result = module.Dashboard();
            result["RegistryCache"] = "MISS";
            DashboardCache[code] = result;
            DashboardTimes[code] = DateTime.UtcNow;
            return result;
        }
    }

    public LegacyDataBag Execute(string code, string operation, IReadOnlyDictionary<string, string?> input, string operatorName)
    {
        var started = DateTime.UtcNow;
        var module = Find(code) ?? throw new KeyNotFoundException("Regional module was not found: " + code);
        var descriptor = module.Operations.FirstOrDefault(x => x.Code.Equals(operation, StringComparison.OrdinalIgnoreCase));
        if (descriptor == null) throw new InvalidOperationException($"Operation {operation} does not exist in module {code}.");
        try
        {
            var result = module.Execute(operation, input, operatorName);
            WriteRun(module, operation, operatorName, started, result.Text("Status", "OK"), result.Number("Affected"), result.Text("Message"));
            DashboardCache.Remove(code);
            DashboardTimes.Remove(code);
            return result;
        }
        catch (Exception ex)
        {
            WriteRun(module, operation, operatorName, started, "ERROR", 0, ex.Message);
            _audit.Write("regional-module", $"{code}/{operation} failed for {operatorName}: {ex.Message}");
            throw;
        }
    }

    public List<LegacyDataBag> RecentRuns(string? code, int take)
    {
        return LegacySql.Rows(_database, """
            SELECT Id,ModuleCode,Operation,Operator,StartedUtc,CompletedUtc,Status,Affected,Message
            FROM LegacyModuleRuns WHERE ($code='' OR ModuleCode=$code) ORDER BY Id DESC LIMIT $take
            """, ("$code", (code ?? "").Trim()), ("$take", Math.Clamp(take, 1, 500)));
    }

    public List<LegacyDataBag> RecentEvents(string? code, int take)
    {
        return LegacySql.Rows(_database, """
            SELECT Id,ModuleCode,RecordId,EventType,OldStatus,NewStatus,AmountCents,Quantity,Message,CreatedUtc,Operator
            FROM LegacyModuleEvents WHERE ($code='' OR ModuleCode=$code) ORDER BY Id DESC LIMIT $take
            """, ("$code", (code ?? "").Trim()), ("$take", Math.Clamp(take, 1, 500)));
    }

    public Dictionary<string, int> CountByArea()
    {
        return List().GroupBy(x => x.BusinessArea).OrderBy(x => x.Key).ToDictionary(x => x.Key, x => x.Count(), StringComparer.OrdinalIgnoreCase);
    }

    public Dictionary<string, int> CountByRegion()
    {
        return List().GroupBy(x => x.Region).OrderBy(x => x.Key).ToDictionary(x => x.Key, x => x.Count(), StringComparer.OrdinalIgnoreCase);
    }

    public List<string> ValidateCatalog()
    {
        EnsureLoaded();
        var messages = new List<string>();
        foreach (var duplicate in Modules.Values.GroupBy(x => x.Name).Where(x => x.Count() > 1)) messages.Add($"Duplicate display name: {duplicate.Key}");
        foreach (var module in Modules.Values)
        {
            if (module.Operations.Count == 0) messages.Add($"{module.Code} has no operations");
            if (module.Operations.GroupBy(x => x.Code, StringComparer.OrdinalIgnoreCase).Any(x => x.Count() > 1)) messages.Add($"{module.Code} has duplicate operation codes");
            if (module.Revision < 1) messages.Add($"{module.Code} has invalid revision");
        }
        if (messages.Count == 0) messages.Add($"OK: {Modules.Count} regional modules discovered.");
        return messages;
    }

    public void ClearCaches()
    {
        lock (Gate)
        {
            DashboardCache.Clear();
            DashboardTimes.Clear();
        }
    }

    private void EnsureLoaded()
    {
        if (_loaded) return;
        lock (Gate)
        {
            if (_loaded) return;
            var types = Assembly.GetExecutingAssembly().GetTypes()
                .Where(x => !x.IsAbstract && !x.IsInterface && typeof(ILegacyRegionalModule).IsAssignableFrom(x))
                .OrderBy(x => x.FullName)
                .ToList();
            foreach (var type in types)
            {
                try
                {
                    if (Activator.CreateInstance(type, _database, _audit) is not ILegacyRegionalModule module) continue;
                    Modules[module.Code] = module;
                }
                catch (Exception ex)
                {
                    _audit.Write("module-discovery", $"Could not load {type.FullName}: {ex.GetBaseException().Message}");
                }
            }
            _loaded = true;
        }
    }

    private void WriteRun(ILegacyRegionalModule module, string operation, string operatorName, DateTime started, string status, int affected, string message)
    {
        LegacySql.Run(_database, """
            INSERT INTO LegacyModuleRuns(ModuleCode,Operation,Operator,StartedUtc,CompletedUtc,Status,Affected,Message)
            VALUES($module,$operation,$operator,$started,$completed,$status,$affected,$message)
            """, ("$module", module.Code), ("$operation", operation), ("$operator", operatorName),
            ("$started", started.ToString("O")), ("$completed", DateTime.UtcNow.ToString("O")),
            ("$status", status), ("$affected", affected), ("$message", message));
    }
}
