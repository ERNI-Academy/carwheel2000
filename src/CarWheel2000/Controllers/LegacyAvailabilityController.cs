using CarWheel2000.Legacy;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

public sealed class LegacyAvailabilityController : ControllerBase
{
    [HttpGet("/api/v1/availability/{sku}")]
    public IActionResult VersionOne(string sku) => Ok(ServiceLocator.Availability.ReadV1(sku));

    [HttpGet("/api/v2/availability/{sku}")]
    public IActionResult VersionTwo(string sku) => Ok(new { sku, generatedUtc = DateTime.UtcNow, warehouses = ServiceLocator.Availability.ReadV2(sku) });
}
