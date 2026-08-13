using System.Security.Claims;
using CarWheel2000.Legacy;
using CarWheel2000.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

[Authorize(Roles = "Support")]
public sealed class SupportNotesController : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("/support/orders/{id}/notes")]
    public IActionResult Notes(string id)
    {
        ViewBag.OrderId = id;
        return View(ServiceLocator.SupportNotes.ForOrder(id, true));
    }

    [ValidateAntiForgeryToken]
    [HttpPost("/support/orders/{id}/notes")]
    public IActionResult Add(string id, AddSupportNoteRequest request)
    {
        var result = ServiceLocator.SupportNotes.Add(id, UserId, request);
        TempData[result.Ok ? "Message" : "Error"] = result.Message;
        return RedirectToAction(nameof(Notes), new { id });
    }

    [HttpGet("/api/support/orders/{id}/notes")]
    public IActionResult ApiNotes(string id) => Ok(ServiceLocator.SupportNotes.ForOrder(id, true));

    [HttpPost("/api/support/orders/{id}/notes")]
    public IActionResult ApiAdd(string id, [FromBody] AddSupportNoteRequest request)
    {
        var result = ServiceLocator.SupportNotes.Add(id, UserId, request);
        return result.Ok ? Created($"/api/support/orders/{id}/notes", new { status = "saved" }) : BadRequest(new { error = result.Message });
    }

    [HttpGet("/api/support/orders/{id}/timeline")]
    public IActionResult Timeline(string id) => Ok(ServiceLocator.Timeline.Build(id));
}
