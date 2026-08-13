namespace CarWheel2000.Legacy;

public sealed class LegacyAudit(LegacyDatabase database)
{
    private static readonly object FileLock = new();

    public void Write(string category, string message)
    {
        using var cn = database.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "INSERT INTO AuditEvents(Category,Message,CreatedUtc) VALUES($category,$message,$now)";
        cmd.Parameters.AddWithValue("$category", category.ToUpperInvariant());
        cmd.Parameters.AddWithValue("$message", message.Length > 500 ? message[..500] : message);
        cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();

        lock (FileLock)
        {
            Console.WriteLine($"[{category.ToUpperInvariant()}] {DateTime.UtcNow:O} {message}");
        }
    }
}
