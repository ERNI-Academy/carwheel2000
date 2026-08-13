using System.Security.Claims;
using CarWheel2000.Integrations;
using CarWheel2000.Legacy;
using CarWheel2000.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

[Authorize(Roles = "Customer")]
public sealed class PricingController : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("/quote/{sku}")]
    public IActionResult Index(string sku) => View("Index", new QuotePageVm { Request = new CreateQuoteRequest { Sku = sku }, Coupons = LoadCoupons() });

    [ValidateAntiForgeryToken]
    [HttpPost("/quote")]
    public IActionResult Create(CreateQuoteRequest request)
    {
        var page = new QuotePageVm { Request = request, Coupons = LoadCoupons() };
        try { page.Quote = ServiceLocator.Pricing.Quote(UserId, request); }
        catch (Exception ex) { page.Error = ex.Message; }
        return View("Index", page);
    }

    [HttpPost("/api/pricing/quote")]
    public IActionResult ApiQuote([FromBody] CreateQuoteRequest request)
    {
        try { return Ok(ServiceLocator.Pricing.Quote(UserId, request)); }
        catch (Exception ex) { return BadRequest(new { error = ex.Message }); }
    }

    [HttpGet("/api/shipping/quote")]
    public IActionResult Shipping(string postcode, int quantity = 4)
        => Ok(new LegacyShippingDesk().GetQuote(postcode, Math.Clamp(quantity, 1, 20)));

    private static IReadOnlyList<CouponRecord> LoadCoupons()
        => LegacySql.Rows(ServiceLocator.Database, "SELECT Code,Description,PercentOff,FixedOffCents,MinimumCents,StartsUtc,EndsUtc,Active FROM Coupons ORDER BY Code")
            .Select(x => new CouponRecord { Code = x.Text("Code"), Description = x.Text("Description"), PercentOff = x.Number("PercentOff"), FixedOffCents = x.Long("FixedOffCents"), MinimumCents = x.Long("MinimumCents"), StartsUtc = DateTime.Parse(x.Text("StartsUtc")), EndsUtc = DateTime.Parse(x.Text("EndsUtc")), Active = x.Number("Active") == 1 }).ToList();
}
