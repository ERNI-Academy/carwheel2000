using Microsoft.AspNetCore.Authentication.Cookies;
using CarWheel2000.Legacy;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/account/login";
        options.AccessDeniedPath = "/account/access-denied";
        options.Cookie.Name = "carwheel.auth";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
    });
builder.Services.AddAuthorization();

var app = builder.Build();

var configuredPath = builder.Configuration["CARWHEEL_DB_PATH"];
var dbPath = string.IsNullOrWhiteSpace(configuredPath)
    ? Path.Combine(builder.Environment.ContentRootPath, "data", "carwheel.db")
    : configuredPath;
var ttl = int.TryParse(builder.Configuration["CARWHEEL_RESERVATION_TTL_SECONDS"], out var ttlValue) ? ttlValue : 90;
var sweep = int.TryParse(builder.Configuration["CARWHEEL_SWEEP_SECONDS"], out var sweepValue) ? sweepValue : 5;

ServiceLocator.Configure(dbPath, ttl, sweep);
ServiceLocator.Database.Initialize();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

ServiceLocator.StartWorkers();
app.Lifetime.ApplicationStopping.Register(ServiceLocator.StopWorkers);

app.Run();

public partial class Program { }
