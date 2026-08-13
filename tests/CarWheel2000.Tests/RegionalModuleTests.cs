using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using CarWheel2000.Legacy;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace CarWheel2000.Tests;

public sealed class RegionalModuleTests : IClassFixture<CarWheelFactory>
{
    private readonly CarWheelFactory _factory;

    public RegionalModuleTests(CarWheelFactory factory) => _factory = factory;

    [Fact]
    public void Reflection_registry_discovers_the_complete_regional_estate()
    {
        using var client = _factory.CreateClient();
        var modules = ServiceLocator.RegionalModules.List();

        Assert.Equal(144, modules.Count);
        Assert.Equal(12, modules.Select(x => x.Region).Distinct().Count());
        Assert.Equal(12, modules.Select(x => x.BusinessArea).Distinct().Count());
        Assert.All(modules, module => Assert.Equal(26, module.Operations));
        Assert.Equal(3_744, modules.Sum(x => x.Operations));
        Assert.Contains("OK: 144 regional modules discovered.", ServiceLocator.RegionalModules.ValidateCatalog());
    }

    [Fact]
    public async Task Support_can_browse_create_validate_and_approve_a_regional_record()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        await Login(client, "support", "support123");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/legacy/modules")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/legacy/modules/ESN-DCR-001")).StatusCode);
        var catalog = await client.GetFromJsonAsync<ModuleCatalogEnvelope>("/api/legacy/modules?region=Spain%20North");
        Assert.Equal(12, catalog!.Count);

        var reference = "TEST-REGIONAL-" + Guid.NewGuid().ToString("N")[..8];
        var create = await client.PostAsJsonAsync("/api/legacy/modules/ESN-DCR-001/run/create", new Dictionary<string, string?>
        {
            ["reference"] = reference,
            ["sku"] = "CW-17-007",
            ["warehouseId"] = "1",
            ["quantity"] = "4",
            ["amountCents"] = "45000",
            ["note"] = "Characterization record"
        });
        Assert.Equal(HttpStatusCode.OK, create.StatusCode);

        var validate = await client.PostAsJsonAsync("/api/legacy/modules/ESN-DCR-001/run/validate", new Dictionary<string, string?> { ["reference"] = reference });
        var approve = await client.PostAsJsonAsync("/api/legacy/modules/ESN-DCR-001/run/approve", new Dictionary<string, string?> { ["reference"] = reference });
        Assert.Equal(HttpStatusCode.OK, validate.StatusCode);
        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);

        var records = await client.GetStringAsync("/api/legacy/modules/ESN-DCR-001/records?q=" + reference);
        Assert.Contains("APPROVED", records);
        Assert.Contains(reference, records);
    }

    [Fact]
    public async Task Warehouse_can_import_and_snapshot_stock_but_cannot_run_support_only_approval()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        await Login(client, "warehouse", "stock123");

        var import = await client.PostAsJsonAsync("/api/legacy/modules/ESC-REP-014/run/import-batch", new Dictionary<string, string?>
        {
            ["reference"] = "WAREHOUSE-IMPORT-" + Guid.NewGuid().ToString("N")[..6],
            ["sku"] = "CW-18-003",
            ["warehouseId"] = "2",
            ["quantity"] = "2"
        });
        Assert.Equal(HttpStatusCode.OK, import.StatusCode);

        var snapshot = await client.PostAsJsonAsync("/api/legacy/modules/ESC-REP-014/run/snapshot-stock", new Dictionary<string, string?> { ["warehouseId"] = "2" });
        Assert.Equal(HttpStatusCode.OK, snapshot.StatusCode);

        var forbidden = await client.PostAsJsonAsync("/api/legacy/modules/ESC-REP-014/run/approve", new Dictionary<string, string?>());
        // Custom cookie authentication translates Forbid() into the legacy access-denied redirect,
        // even for JSON routes.
        Assert.Equal(HttpStatusCode.Found, forbidden.StatusCode);
        Assert.Contains("/account/access-denied", forbidden.Headers.Location?.OriginalString);
    }

    private static async Task Login(HttpClient client, string user, string password)
    {
        var page = await client.GetAsync("/account/login");
        var html = await page.Content.ReadAsStringAsync();
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success);
        var response = await client.PostAsync("/account/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["UserName"] = user,
            ["Password"] = password,
            ["__RequestVerificationToken"] = match.Groups[1].Value
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private sealed record ModuleCatalogEnvelope(int Count);
}
