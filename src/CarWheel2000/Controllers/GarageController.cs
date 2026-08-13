using System.Security.Claims;
using CarWheel2000.Legacy;
using CarWheel2000.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CarWheel2000.Controllers;

[Authorize(Roles = "Customer")]
public sealed class GarageController : Controller
{
    private int UserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet("/garage")]
    public IActionResult Index() => View(LoadVehicles(UserId));

    [ValidateAntiForgeryToken]
    [HttpPost("/garage/add")]
    public IActionResult Add(SaveVehicleRequest request)
    {
        var error = Validate(request);
        if (error != null) TempData["Error"] = error;
        else
        {
            using var cn = ServiceLocator.Database.Open();
            using var cmd = cn.CreateCommand();
            cmd.CommandText = "INSERT INTO CustomerVehicles(UserId,Nickname,Make,Model,VehicleYear,BoltPattern,PreferredDiameter,CreatedUtc) VALUES($user,$nickname,$make,$model,$year,$bolt,$diameter,$now)";
            cmd.Parameters.AddWithValue("$user", UserId); cmd.Parameters.AddWithValue("$nickname", request.Nickname.Trim()); cmd.Parameters.AddWithValue("$make", request.Make.Trim());
            cmd.Parameters.AddWithValue("$model", request.Model.Trim()); cmd.Parameters.AddWithValue("$year", request.VehicleYear); cmd.Parameters.AddWithValue("$bolt", request.BoltPattern.Trim());
            cmd.Parameters.AddWithValue("$diameter", request.PreferredDiameter); cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
            cmd.ExecuteNonQuery();
            ServiceLocator.Audit.Write("garage", $"Vehicle {request.Make} {request.Model} added for user {UserId}");
            TempData["Message"] = "Vehicle added to your garage.";
        }
        return RedirectToAction(nameof(Index));
    }

    [ValidateAntiForgeryToken]
    [HttpPost("/garage/{id:int}/delete")]
    public IActionResult Delete(int id)
    {
        var affected = LegacySql.Run(ServiceLocator.Database, "DELETE FROM CustomerVehicles WHERE Id=$id AND UserId=$user", ("$id", id), ("$user", UserId));
        TempData[affected == 1 ? "Message" : "Error"] = affected == 1 ? "Vehicle removed." : "Vehicle was not found.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("/api/fitment/check")]
    public IActionResult Fitment([FromBody] FitmentCheckRequest request) => Ok(ServiceLocator.Fitment.Check(request));

    private static string? Validate(SaveVehicleRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Nickname) || string.IsNullOrWhiteSpace(request.Make) || string.IsNullOrWhiteSpace(request.Model)) return "Nickname, make, and model are required.";
        if (request.VehicleYear is < 1980 or > 2035) return "Vehicle year is outside the supported range.";
        if (request.PreferredDiameter is < 13 or > 24) return "Preferred diameter is outside the supported range.";
        if (!request.BoltPattern.Contains('x')) return "Bolt pattern must resemble 5x112.";
        return null;
    }

    private static List<CustomerVehicleVm> LoadVehicles(int userId)
        => LegacySql.Rows(ServiceLocator.Database, "SELECT Id,Nickname,Make,Model,VehicleYear,BoltPattern,PreferredDiameter,CreatedUtc FROM CustomerVehicles WHERE UserId=$user ORDER BY CreatedUtc", ("$user", userId))
            .Select(x => new CustomerVehicleVm { Id = x.Number("Id"), Nickname = x.Text("Nickname"), Make = x.Text("Make"), Model = x.Text("Model"), VehicleYear = x.Number("VehicleYear"), BoltPattern = x.Text("BoltPattern"), PreferredDiameter = x.Number("PreferredDiameter"), CreatedUtc = DateTime.Parse(x.Text("CreatedUtc")) }).ToList();
}
