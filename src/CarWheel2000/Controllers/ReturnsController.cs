using System.Security.Claims;
using CarWheel2000.Legacy;
using CarWheel2000.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

[Authorize]
public sealed class ReturnsController : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [Authorize(Roles = "Customer")]
    [HttpGet("/returns")]
    public IActionResult CustomerReturns() => View("CustomerReturns", LoadCustomerPage(UserId));

    [Authorize(Roles = "Customer")]
    [ValidateAntiForgeryToken]
    [HttpPost("/returns/create")]
    public IActionResult Create(CreateReturnRequest request)
    {
        var result = ServiceLocator.Returns.Create(UserId, request);
        TempData[result.Ok ? "Message" : "Error"] = result.Message;
        return RedirectToAction(nameof(CustomerReturns));
    }

    [Authorize(Roles = "Support")]
    [HttpGet("/support/returns")]
    public IActionResult SupportReturns() => View("SupportReturns", ServiceLocator.Returns.AllOpen());

    [Authorize(Roles = "Support")]
    [ValidateAntiForgeryToken]
    [HttpPost("/support/returns/{id}/status")]
    public IActionResult ChangeStatus(string id, string status, long refundCents = 0)
    {
        var ok = ServiceLocator.Returns.ChangeStatus(id, status, refundCents);
        TempData[ok ? "Message" : "Error"] = ok ? $"Return {id} updated." : "Return status was not accepted.";
        return RedirectToAction(nameof(SupportReturns));
    }

    private static CustomerReturnPageVm LoadCustomerPage(int userId)
    {
        var page = new CustomerReturnPageVm();
        page.Orders = LegacySql.Rows(ServiceLocator.Database, "SELECT Id,ReservationId,Status,TotalCents,PaymentReference,CreatedUtc,NotificationStatus FROM Orders WHERE UserId=$user ORDER BY CreatedUtc DESC", ("$user", userId))
            .Select(x => new OrderVm { Id = x.Text("Id"), ReservationId = x.Text("ReservationId"), Status = x.Text("Status"), TotalCents = x.Long("TotalCents"), PaymentReference = x.Text("PaymentReference"), CreatedUtc = DateTime.Parse(x.Text("CreatedUtc")), NotificationStatus = x.Text("NotificationStatus") }).ToList();
        page.Returns = LegacySql.Rows(ServiceLocator.Database, "SELECT r.Id,r.OrderId,u.DisplayName,r.Reason,r.Status,r.RefundCents,r.CreatedUtc FROM Returns r JOIN Orders o ON o.Id=r.OrderId JOIN Users u ON u.Id=o.UserId WHERE o.UserId=$user ORDER BY r.CreatedUtc DESC", ("$user", userId))
            .Select(x => new ReturnCaseVm { Id = x.Text("Id"), OrderId = x.Text("OrderId"), Customer = x.Text("DisplayName"), Reason = x.Text("Reason"), Status = x.Text("Status"), RefundCents = x.Long("RefundCents"), CreatedUtc = DateTime.Parse(x.Text("CreatedUtc")) }).ToList();
        return page;
    }
}
