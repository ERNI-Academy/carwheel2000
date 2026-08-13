using CarWheel2000.Legacy;

namespace CarWheel2000.RegionalModules;

public interface ILegacyRegionalModule
{
    string Code { get; }
    string Name { get; }
    string Region { get; }
    string BusinessArea { get; }
    int Revision { get; }
    IReadOnlyList<LegacyOperationDescriptor> Operations { get; }
    LegacyDataBag Dashboard();
    List<LegacyDataBag> Search(string? term, string? status, int take);
    LegacyDataBag Execute(string operation, IReadOnlyDictionary<string, string?> input, string operatorName);
    string Export(string? status);
}

public sealed record LegacyOperationDescriptor(
    string Code,
    string Caption,
    string RequiredRole,
    bool Dangerous,
    string Hint);

public sealed class RegionalModulePageVm
{
    public string Title { get; set; } = "";
    public string Code { get; set; } = "";
    public string Region { get; set; } = "";
    public string Area { get; set; } = "";
    public string Role { get; set; } = "";
    public string Query { get; set; } = "";
    public string Status { get; set; } = "";
    public LegacyDataBag? Summary { get; set; }
    public List<LegacyDataBag> Rows { get; set; } = [];
    public IReadOnlyList<LegacyOperationDescriptor> Operations { get; set; } = [];
    public List<RegionalModuleCard> Modules { get; set; } = [];
    public LegacyDataBag? LastResult { get; set; }
}

public sealed record RegionalModuleCard(
    string Code,
    string Name,
    string Region,
    string BusinessArea,
    int Revision,
    int Operations);
