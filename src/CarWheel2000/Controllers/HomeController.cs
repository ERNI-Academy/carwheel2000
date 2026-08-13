using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

public sealed class HomeController : Controller
{
    [HttpGet("/")]
    public IActionResult Index() => View();

    [HttpGet("/health")]
    public IActionResult Health() => Ok(new { status = "ok", service = "carwheel-2000", utc = DateTime.UtcNow });

    [HttpGet("/error")]
    public IActionResult Error() => View();
}
