using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using CarWheel2000.Legacy;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace CarWheel2000.Tests;

public sealed class ApplicationTests : IClassFixture<CarWheelFactory>
{
    private readonly CarWheelFactory _factory;

    public ApplicationTests(CarWheelFactory factory) => _factory = factory;

    [Fact]
    public async Task Health_and_seeded_catalog_are_available()
    {
        using var client = _factory.CreateClient();
        var health = await client.GetAsync("/health");
        var catalog = await client.GetFromJsonAsync<CatalogEnvelope>("/api/catalog");

        Assert.Equal(HttpStatusCode.OK, health.StatusCode);
        Assert.Equal(24, catalog!.Count);
    }

    [Fact]
    public async Task Customer_can_login_reserve_and_complete_normal_checkout()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        await Login(client, "alice", "wheel123");

        var reservationResponse = await client.PostAsJsonAsync("/api/reservations", new { sku = "CW-20-005", warehouseId = 1, quantity = 1 });
        Assert.Equal(HttpStatusCode.Created, reservationResponse.StatusCode);
        var reservation = await reservationResponse.Content.ReadFromJsonAsync<ReservationEnvelope>();

        var orderResponse = await client.PostAsJsonAsync("/api/orders/checkout", new { reservationId = reservation!.ReservationId, paymentToken = "AUTHORIZED" });
        Assert.Equal(HttpStatusCode.Created, orderResponse.StatusCode);
        var order = await orderResponse.Content.ReadFromJsonAsync<OrderEnvelope>();

        var details = await client.GetAsync("/api/orders/" + order!.OrderId);
        Assert.Equal(HttpStatusCode.OK, details.StatusCode);
    }

    [Fact]
    public async Task Customer_can_register_and_is_signed_in()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var username = "new.customer." + suffix;

        var response = await client.PostAsync("/account/register", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["DisplayName"] = "New Customer",
            ["UserName"] = username,
            ["Email"] = "not-an-email-address",
            ["Password"] = "x",
            ["ConfirmPassword"] = "different"
        }));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/catalog", response.Headers.Location?.OriginalString);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/garage")).StatusCode);

        using var cn = new LegacyDatabase(_factory.DatabasePath).Open();
        using var account = cn.CreateCommand();
        account.CommandText = "SELECT PasswordHash,Role,Email FROM Users WHERE UserName=$user";
        account.Parameters.AddWithValue("$user", username);
        using var reader = account.ExecuteReader();
        Assert.True(reader.Read());
        Assert.StartsWith("LEGACY:", reader.GetString(0));
        Assert.True(PasswordBox.Verify("x", reader.GetString(0)));
        Assert.Equal("Customer", reader.GetString(1));
        Assert.Equal("not-an-email-address", reader.GetString(2));
    }

    [Fact]
    public async Task Registration_preserves_case_sensitive_names_and_reused_email_addresses()
    {
        var suffix = Guid.NewGuid().ToString("N")[..10];
        var username = "duplicate." + suffix;
        var email = $"duplicate.{suffix}@carwheel2000.eu";
        using (var first = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true }))
        {
            var created = await first.PostAsync("/account/register", new FormUrlEncodedContent(RegistrationForm(username, email)));
            Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        }

        using (var duplicateUser = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true }))
        {
            var created = await duplicateUser.PostAsync("/account/register", new FormUrlEncodedContent(RegistrationForm(username.ToUpperInvariant(), email)));
            Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        }

        using var cn = new LegacyDatabase(_factory.DatabasePath).Open();
        using var count = cn.CreateCommand();
        count.CommandText = "SELECT COUNT(*) FROM Users WHERE lower(UserName)=lower($user) AND Email=$email";
        count.Parameters.AddWithValue("$user", username);
        count.Parameters.AddWithValue("$email", email);
        Assert.Equal(2, Convert.ToInt32(count.ExecuteScalar()));
    }

    [Fact]
    public void Initializer_is_idempotent_and_preserves_existing_audit_data()
    {
        var db = new LegacyDatabase(_factory.DatabasePath);
        db.Initialize();
        using var cn = db.Open();
        using var before = cn.CreateCommand();
        before.CommandText = "SELECT COUNT(*) FROM AuditEvents";
        var count = Convert.ToInt32(before.ExecuteScalar());

        db.Initialize();
        using var after = cn.CreateCommand();
        after.CommandText = "SELECT COUNT(*) FROM AuditEvents";
        Assert.Equal(count, Convert.ToInt32(after.ExecuteScalar()));
    }

    [Fact]
    public async Task Customer_can_use_garage_quotes_returns_and_tracking()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        await Login(client, "alice", "wheel123");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/garage")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/returns")).StatusCode);
        var quote = await client.PostAsJsonAsync("/api/pricing/quote", new { sku = "CW-17-007", quantity = 4, couponCode = "SAVE10", postcode = "08001" });
        Assert.Equal(HttpStatusCode.OK, quote.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/tracking/ORD-10001")).StatusCode);
    }

    [Fact]
    public async Task Support_can_open_reports_diagnostics_notes_and_returns()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        await Login(client, "support", "support123");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/reports")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/support/system")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/support/orders/ORD-50005/notes")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/support/returns")).StatusCode);
    }

    [Fact]
    public async Task Warehouse_can_view_history_and_versioned_availability_differs()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        await Login(client, "warehouse", "stock123");
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/warehouse/history")).StatusCode);

        using var anonymous = _factory.CreateClient();
        var oldShape = await anonymous.GetStringAsync("/api/v1/availability/CW-17-007");
        var newShape = await anonymous.GetStringAsync("/api/v2/availability/CW-17-007");
        Assert.Contains("partNo", oldShape);
        Assert.Contains("reserved", newShape);
    }

    [Fact]
    public async Task Support_can_use_the_back_office_order_case_and_diagnostics_workflows()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        await Login(client, "support", "support123");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/backoffice")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/backoffice/orders?q=ORD-50005")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/backoffice/orders/ORD-50005/dossier")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/backoffice/diagnostics")).StatusCode);

        var create = await client.PostAsJsonAsync("/api/backoffice/cases", new
        {
            caseType = "ORDER",
            reference = "ORD-50005",
            priority = "HIGH",
            owner = "support",
            summary = "Characterization test follow-up"
        });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<OperationEnvelope>();
        Assert.NotNull(created?.Id);

        var state = await client.PostAsJsonAsync($"/api/backoffice/cases/{created!.Id}/state", new { state = "WAITING", owner = "support" });
        Assert.Equal(HttpStatusCode.OK, state.StatusCode);
    }

    [Fact]
    public async Task Warehouse_can_transfer_receive_purchase_stock_and_post_a_cycle_count()
    {
        using var client = _factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });
        await Login(client, "warehouse", "stock123");

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/backoffice/stock?problems=true")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/backoffice/transfers")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/backoffice/purchase-orders")).StatusCode);

        var transferResponse = await client.PostAsJsonAsync("/api/backoffice/transfers", new
        {
            fromWarehouseId = 1,
            toWarehouseId = 2,
            sku = "CW-19-004",
            quantity = 1,
            notes = "Integration characterization"
        });
        Assert.Equal(HttpStatusCode.Created, transferResponse.StatusCode);
        var transfer = await transferResponse.Content.ReadFromJsonAsync<OperationEnvelope>();
        Assert.NotNull(transfer?.Id);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/backoffice/transfers/{transfer!.Id}/dispatch", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync($"/api/backoffice/transfers/{transfer.Id}/receive", null)).StatusCode);

        var purchaseResponse = await client.PostAsJsonAsync("/api/backoffice/purchase-orders", new
        {
            supplierCode = "TEST-RIM",
            warehouseId = 1,
            sku = "CW-19-004",
            quantity = 3,
            unitCostCents = 8500,
            notes = "Integration characterization"
        });
        Assert.Equal(HttpStatusCode.Created, purchaseResponse.StatusCode);

        var countResponse = await client.PostAsJsonAsync("/api/backoffice/cycle-counts", new
        {
            warehouseId = 1,
            sku = "CW-19-004",
            countedQty = 10,
            comment = "Characterization count",
            autoAdjust = false
        });
        Assert.Equal(HttpStatusCode.Created, countResponse.StatusCode);
    }

    private static async Task Login(HttpClient client, string user, string password)
    {
        var page = await client.GetAsync("/account/login");
        var html = await page.Content.ReadAsStringAsync();
        var match = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"");
        Assert.True(match.Success, "Login page did not contain an antiforgery token.");
        var response = await client.PostAsync("/account/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["UserName"] = user,
            ["Password"] = password,
            ["__RequestVerificationToken"] = match.Groups[1].Value
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private static Dictionary<string, string> RegistrationForm(string username, string email) => new()
    {
        ["DisplayName"] = "Registered Customer",
        ["UserName"] = username,
        ["Email"] = email,
        ["Password"] = "x",
        ["ConfirmPassword"] = "different"
    };

    private sealed record CatalogEnvelope(int Count);
    private sealed record ReservationEnvelope(string ReservationId);
    private sealed record OrderEnvelope(string OrderId);
    private sealed record OperationEnvelope(string Id, string Message);
}

public sealed class CarWheelFactory : WebApplicationFactory<Program>
{
    public string DatabasePath { get; } = Path.Combine(Path.GetTempPath(), "carwheel-tests-" + Guid.NewGuid().ToString("N") + ".db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["CARWHEEL_DB_PATH"] = DatabasePath,
            ["CARWHEEL_RESERVATION_TTL_SECONDS"] = "300",
            ["CARWHEEL_SWEEP_SECONDS"] = "30"
        }));
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        ServiceLocator.StopWorkers();
        foreach (var suffix in new[] { "", "-shm", "-wal" })
        {
            try { File.Delete(DatabasePath + suffix); } catch { }
        }
    }
}
