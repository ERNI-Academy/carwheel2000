using CarWheel2000.Legacy;
using CarWheel2000.Models;

namespace CarWheel2000.Support;

public sealed class ReturnManager(LegacyDatabase database)
{
    public IReadOnlyList<ReturnCaseVm> AllOpen()
    {
        var result = new List<ReturnCaseVm>();
        using var cn = database.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT r.Id,r.OrderId,u.DisplayName,r.Reason,r.Status,r.RefundCents,r.CreatedUtc FROM Returns r JOIN Orders o ON o.Id=r.OrderId JOIN Users u ON u.Id=o.UserId WHERE r.Status <> 'CLOSED' ORDER BY r.CreatedUtc DESC";
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) result.Add(new ReturnCaseVm { Id = reader.GetString(0), OrderId = reader.GetString(1), Customer = reader.GetString(2), Reason = reader.GetString(3), Status = reader.GetString(4), RefundCents = reader.GetInt64(5), CreatedUtc = DateTime.Parse(reader.GetString(6)) });
        return result;
    }

    public (bool Ok, string Message, string? Id) Create(int userId, CreateReturnRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 10) return (false, "Please provide a reason of at least ten characters.", null);
        using var cn = database.Open();
        using var lookup = cn.CreateCommand();
        lookup.CommandText = "SELECT COUNT(*) FROM Orders WHERE Id=$order AND UserId=$user AND Status IN ('PAID','SHIPPED','EMAIL_ERROR')";
        lookup.Parameters.AddWithValue("$order", request.OrderId); lookup.Parameters.AddWithValue("$user", userId);
        if (Convert.ToInt32(lookup.ExecuteScalar()) == 0) return (false, "The order cannot be returned.", null);
        var id = "RET-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
        using var insert = cn.CreateCommand();
        insert.CommandText = "INSERT INTO Returns(Id,OrderId,Reason,Status,RefundCents,CreatedUtc,UpdatedUtc) VALUES($id,$order,$reason,'REQUESTED',0,$now,$now)";
        insert.Parameters.AddWithValue("$id", id); insert.Parameters.AddWithValue("$order", request.OrderId); insert.Parameters.AddWithValue("$reason", request.Reason.Trim()); insert.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
        insert.ExecuteNonQuery();
        return (true, $"Return case {id} created.", id);
    }

    public bool ChangeStatus(string id, string status, long refundCents)
    {
        var permitted = new[] { "REQUESTED", "APPROVED", "RECEIVED", "CLOSED", "REJECTED" };
        if (!permitted.Contains(status)) return false;
        return LegacySql.Run(database, "UPDATE Returns SET Status=$status,RefundCents=$refund,UpdatedUtc=$now WHERE Id=$id",
            ("$status", status), ("$refund", Math.Max(0, refundCents)), ("$now", DateTime.UtcNow.ToString("O")), ("$id", id)) == 1;
    }
}
