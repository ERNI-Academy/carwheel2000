using System.Security.Claims;
using System.Text;
using CarWheel2000.Legacy;
using CarWheel2000.RegionalModules;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

[Authorize(Roles = "Support,Warehouse")]
public sealed class RegionalModulesController : Controller
{
    private string OperatorName => User.Identity?.Name ?? "unknown";
    private string Role => User.FindFirstValue(ClaimTypes.Role) ?? "unknown";

    [HttpGet("/legacy/modules")]
    public IActionResult Index(string? q, string? region, string? area)
    {
        var cards = ServiceLocator.RegionalModules.Filter(q, region, area);
        var model = new RegionalModulePageVm
        {
            Title = "Regional operations modules",
            Role = Role,
            Query = q ?? "",
            Region = region ?? "",
            Area = area ?? "",
            Modules = cards,
            Summary = BuildRegistrySummary(cards)
        };
        return View("Modules", model);
    }

    [HttpGet("/legacy/modules/{code}")]
    public IActionResult Details(string code, string? q, string? status, int take = 50, bool refresh = false)
    {
        var module = ServiceLocator.RegionalModules.Find(code);
        if (module == null) return NotFound();
        var model = new RegionalModulePageVm
        {
            Title = module.Name,
            Code = module.Code,
            Region = module.Region,
            Area = module.BusinessArea,
            Role = Role,
            Query = q ?? "",
            Status = status ?? "",
            Operations = VisibleOperations(module),
            Summary = ServiceLocator.RegionalModules.Dashboard(module.Code, refresh),
            Rows = module.Search(q, status, take)
        };
        return View("Module", model);
    }

    [ValidateAntiForgeryToken]
    [HttpPost("/legacy/modules/{code}/run/{operation}")]
    public IActionResult Run(string code, string operation)
    {
        var module = ServiceLocator.RegionalModules.Find(code);
        if (module == null) return NotFound();
        var descriptor = module.Operations.FirstOrDefault(x => x.Code.Equals(operation, StringComparison.OrdinalIgnoreCase));
        if (descriptor == null) return NotFound();
        if (!CanRun(descriptor)) return Forbid();
        var input = Request.Form.ToDictionary(x => x.Key, x => (string?)x.Value.ToString(), StringComparer.OrdinalIgnoreCase);
        try
        {
            var result = ServiceLocator.RegionalModules.Execute(code, operation, input, OperatorName);
            TempData[result.Text("Status") == "ERROR" ? "Error" : "Message"] = result.Text("Message", "Operation completed.");
            return RedirectToAction(nameof(Details), new { code });
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"{code}/{operation}: {ex.GetBaseException().Message}";
            return RedirectToAction(nameof(Details), new { code });
        }
    }

    [HttpGet("/legacy/modules/{code}/export")]
    public IActionResult Export(string code, string? status)
    {
        var module = ServiceLocator.RegionalModules.Find(code);
        if (module == null) return NotFound();
        var csv = module.Export(status);
        return File(Encoding.UTF8.GetBytes(csv), "text/csv", $"{module.Code}-{DateTime.UtcNow:yyyyMMddHHmmss}.csv");
    }

    [Authorize(Roles = "Support")]
    [HttpGet("/legacy/modules/runs")]
    public IActionResult Runs(string? code, int take = 200)
    {
        var model = new RegionalModulePageVm
        {
            Title = "Regional module run ledger",
            Code = code ?? "",
            Role = Role,
            Rows = ServiceLocator.RegionalModules.RecentRuns(code, take),
            Summary = BuildRegistrySummary(ServiceLocator.RegionalModules.List())
        };
        return View("Ledger", model);
    }

    [Authorize(Roles = "Support")]
    [HttpGet("/legacy/modules/events")]
    public IActionResult Events(string? code, int take = 200)
    {
        var model = new RegionalModulePageVm
        {
            Title = "Regional module event ledger",
            Code = code ?? "",
            Role = Role,
            Rows = ServiceLocator.RegionalModules.RecentEvents(code, take),
            Summary = BuildRegistrySummary(ServiceLocator.RegionalModules.List())
        };
        return View("Ledger", model);
    }

    [Authorize(Roles = "Support")]
    [ValidateAntiForgeryToken]
    [HttpPost("/legacy/modules/clear-cache")]
    public IActionResult ClearCache()
    {
        ServiceLocator.RegionalModules.ClearCaches();
        TempData["Message"] = "Regional module dashboard caches cleared.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("/api/legacy/modules")]
    public IActionResult ApiList(string? q, string? region, string? area)
    {
        var rows = ServiceLocator.RegionalModules.Filter(q, region, area);
        return Ok(new
        {
            count = rows.Count,
            regions = ServiceLocator.RegionalModules.CountByRegion(),
            areas = ServiceLocator.RegionalModules.CountByArea(),
            modules = rows
        });
    }

    [HttpGet("/api/legacy/modules/{code}")]
    public IActionResult ApiDetails(string code, bool refresh = false)
    {
        var module = ServiceLocator.RegionalModules.Find(code);
        if (module == null) return NotFound(new { error = "Module was not found." });
        return Ok(new
        {
            module.Code,
            module.Name,
            module.Region,
            module.BusinessArea,
            module.Revision,
            operations = VisibleOperations(module),
            dashboard = ToObject(ServiceLocator.RegionalModules.Dashboard(module.Code, refresh))
        });
    }

    [HttpGet("/api/legacy/modules/{code}/records")]
    public IActionResult ApiSearch(string code, string? q, string? status, int take = 50)
    {
        var module = ServiceLocator.RegionalModules.Find(code);
        if (module == null) return NotFound(new { error = "Module was not found." });
        return Ok(module.Search(q, status, take).Select(ToObject));
    }

    [HttpPost("/api/legacy/modules/{code}/run/{operation}")]
    public IActionResult ApiRun(string code, string operation, [FromBody] Dictionary<string, string?>? input)
    {
        var module = ServiceLocator.RegionalModules.Find(code);
        if (module == null) return NotFound(new { error = "Module was not found." });
        var descriptor = module.Operations.FirstOrDefault(x => x.Code.Equals(operation, StringComparison.OrdinalIgnoreCase));
        if (descriptor == null) return NotFound(new { error = "Operation was not found." });
        if (!CanRun(descriptor)) return Forbid();
        try
        {
            var result = ServiceLocator.RegionalModules.Execute(code, operation, input ?? new Dictionary<string, string?>(), OperatorName);
            return Ok(ToObject(result));
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = ex.GetBaseException().Message, module = code, operation });
        }
    }

    [Authorize(Roles = "Support")]
    [HttpGet("/api/legacy/modules/runs")]
    public IActionResult ApiRuns(string? code, int take = 200)
        => Ok(ServiceLocator.RegionalModules.RecentRuns(code, take).Select(ToObject));

    [Authorize(Roles = "Support")]
    [HttpGet("/api/legacy/modules/events")]
    public IActionResult ApiEvents(string? code, int take = 200)
        => Ok(ServiceLocator.RegionalModules.RecentEvents(code, take).Select(ToObject));

    [Authorize(Roles = "Support")]
    [HttpGet("/api/legacy/modules/validate")]
    public IActionResult ApiValidate()
    {
        var messages = ServiceLocator.RegionalModules.ValidateCatalog();
        return Ok(new { modules = ServiceLocator.RegionalModules.List().Count, messages });
    }

    private bool CanRun(LegacyOperationDescriptor descriptor)
    {
        if (descriptor.RequiredRole.Equals("Staff", StringComparison.OrdinalIgnoreCase)) return User.IsInRole("Support") || User.IsInRole("Warehouse");
        return User.IsInRole(descriptor.RequiredRole);
    }

    private IReadOnlyList<LegacyOperationDescriptor> VisibleOperations(ILegacyRegionalModule module)
        => module.Operations.Where(CanRun).ToList();

    private static LegacyDataBag BuildRegistrySummary(IEnumerable<RegionalModuleCard> modules)
    {
        var list = modules.ToList();
        var summary = new LegacyDataBag()
            .Put("Modules", list.Count)
            .Put("Operations", list.Sum(x => x.Operations))
            .Put("Regions", list.Select(x => x.Region).Distinct(StringComparer.OrdinalIgnoreCase).Count())
            .Put("BusinessAreas", list.Select(x => x.BusinessArea).Distinct(StringComparer.OrdinalIgnoreCase).Count())
            .Put("GeneratedUtc", DateTime.UtcNow.ToString("O"));
        return summary;
    }

    private static Dictionary<string, object?> ToObject(LegacyDataBag bag)
        => bag.ToDictionary(x => x.Key, x => Normalize(x.Value), StringComparer.OrdinalIgnoreCase);

    private static object? Normalize(object? value) => value switch
    {
        LegacyDataBag bag => ToObject(bag),
        List<LegacyDataBag> rows => rows.Select(ToObject).ToList(),
        _ => value
    };
}
