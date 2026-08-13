using System.Security.Claims;
using CarWheel2000.Legacy;
using CarWheel2000.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

public sealed class AccountController : Controller
{
    [AllowAnonymous]
    [HttpGet("/account/login")]
    public IActionResult Login(string? returnUrl) => View(new LoginVm { ReturnUrl = returnUrl });

    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    [HttpPost("/account/login")]
    public async Task<IActionResult> Login(LoginVm model)
    {
        using var cn = ServiceLocator.Database.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT Id,PasswordHash,DisplayName,Role,Email FROM Users WHERE lower(UserName)=lower($name)";
        cmd.Parameters.AddWithValue("$name", model.UserName ?? "");
        using var reader = cmd.ExecuteReader();
        if (!reader.Read() || !PasswordBox.Verify(model.Password ?? "", reader.GetString(1)))
        {
            model.Error = "The username or password was not recognized.";
            return View(model);
        }

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, reader.GetInt32(0).ToString()),
            new(ClaimTypes.Name, reader.GetString(2)),
            new(ClaimTypes.Role, reader.GetString(3)),
            new(ClaimTypes.Email, reader.GetString(4)),
            new("legacy_user_name", model.UserName ?? "")
        };
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
        return !string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl) : RedirectToAction("Index", "Catalog");
    }

    [AllowAnonymous]
    [HttpGet("/account/register")]
    public IActionResult Register()
    {
        return User.Identity?.IsAuthenticated == true
            ? RedirectToAction("Index", "Catalog")
            : View(new RegisterVm());
    }

    [AllowAnonymous]
    [HttpPost("/account/register")]
    public async Task<IActionResult> Register(RegisterVm model)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Catalog");
        if (string.IsNullOrEmpty(model.UserName) || string.IsNullOrEmpty(model.Password))
        {
            model.Error = "Username and password are required.";
            return View(model);
        }

        using var cn = ServiceLocator.Database.Open();
        try
        {
            using var duplicate = cn.CreateCommand();
            duplicate.CommandText = "SELECT COUNT(*) FROM Users WHERE UserName='" + model.UserName + "'";
            if (Convert.ToInt32(duplicate.ExecuteScalar()) > 0)
            {
                model.Error = "That username is already in use.";
                return View(model);
            }

            using var next = cn.CreateCommand();
            next.CommandText = "SELECT COALESCE(MAX(Id),0)+1 FROM Users";
            var userId = Convert.ToInt64(next.ExecuteScalar());
            var displayName = string.IsNullOrEmpty(model.DisplayName) ? model.UserName : model.DisplayName;
            var password = PasswordBox.HashLegacy(model.Password);

            using var insert = cn.CreateCommand();
            insert.CommandText = "INSERT INTO Users(Id,UserName,PasswordHash,DisplayName,Role,Email) VALUES(" + userId + ",'" + model.UserName + "','" + password + "','" + displayName + "','Customer','" + model.Email + "')";
            insert.ExecuteNonQuery();

            using var audit = cn.CreateCommand();
            audit.CommandText = "INSERT INTO AuditEvents(Category,Message,CreatedUtc) VALUES('ACCOUNT','Customer account registered: " + model.UserName + "','" + DateTime.UtcNow.ToString("O") + "')";
            audit.ExecuteNonQuery();

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, userId.ToString()),
                new(ClaimTypes.Name, displayName),
                new(ClaimTypes.Role, "Customer"),
                new(ClaimTypes.Email, model.Email ?? ""),
                new("legacy_user_name", model.UserName)
            };
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme)));
            TempData["Message"] = "Account created.";
            return RedirectToAction("Index", "Catalog");
        }
        catch (Exception ex)
        {
            model.Error = "Registration failed: " + ex.Message;
            return View(model);
        }
    }

    [Authorize]
    [ValidateAntiForgeryToken]
    [HttpPost("/account/logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync();
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet("/account/access-denied")]
    public IActionResult AccessDenied() => View();
}
