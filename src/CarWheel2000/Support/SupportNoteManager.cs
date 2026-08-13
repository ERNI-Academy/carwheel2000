using CarWheel2000.Legacy;
using CarWheel2000.Models;

namespace CarWheel2000.Support;

public sealed class SupportNoteManager(LegacyDatabase database, LegacyAudit audit)
{
    public IReadOnlyList<SupportNoteVm> ForOrder(string orderId, bool includeInternal)
    {
        var rows = new List<SupportNoteVm>();
        using var cn = database.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT n.Id,n.OrderId,u.DisplayName,n.Note,n.Visibility,n.CreatedUtc FROM SupportNotes n JOIN Users u ON u.Id=n.UserId WHERE n.OrderId=$order" + (includeInternal ? "" : " AND n.Visibility='CUSTOMER'") + " ORDER BY n.CreatedUtc DESC";
        cmd.Parameters.AddWithValue("$order", orderId);
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) rows.Add(new SupportNoteVm { Id = reader.GetInt32(0), OrderId = reader.GetString(1), Author = reader.GetString(2), Note = reader.GetString(3), Visibility = reader.GetString(4), CreatedUtc = DateTime.Parse(reader.GetString(5)) });
        return rows;
    }

    public (bool Ok, string Message) Add(string orderId, int userId, AddSupportNoteRequest request)
    {
        var note = (request.Note ?? "").Trim();
        var visibility = request.Visibility == "CUSTOMER" ? "CUSTOMER" : "INTERNAL";
        if (note.Length < 4) return (false, "A support note must contain at least four characters.");
        if (note.Length > 1000) return (false, "A support note cannot exceed 1000 characters.");
        using var cn = database.Open();
        using var exists = cn.CreateCommand();
        exists.CommandText = "SELECT COUNT(*) FROM Orders WHERE Id=$id";
        exists.Parameters.AddWithValue("$id", orderId);
        if (Convert.ToInt32(exists.ExecuteScalar()) == 0) return (false, "Order was not found.");
        using var insert = cn.CreateCommand();
        insert.CommandText = "INSERT INTO SupportNotes(OrderId,UserId,Note,Visibility,CreatedUtc) VALUES($order,$user,$note,$visibility,$now)";
        insert.Parameters.AddWithValue("$order", orderId); insert.Parameters.AddWithValue("$user", userId); insert.Parameters.AddWithValue("$note", note);
        insert.Parameters.AddWithValue("$visibility", visibility); insert.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
        insert.ExecuteNonQuery();
        audit.Write("support", $"{visibility} note added to {orderId} by user {userId}");
        return (true, "Support note saved.");
    }
}
