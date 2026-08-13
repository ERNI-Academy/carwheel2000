namespace CarWheel2000.Legacy;

public sealed class ReservationSweeper(LegacyDatabase db, int intervalSeconds)
{
    private Thread? _thread;
    private volatile bool _stop;
    public bool IsAlive => _thread?.IsAlive == true;

    public void Start()
    {
        if (_thread?.IsAlive == true) return;
        _stop = false;
        _thread = new Thread(Run) { IsBackground = true, Name = "CW2K reservation expiry" };
        _thread.Start();
    }

    public void Stop()
    {
        _stop = true;
        _thread?.Join(TimeSpan.FromSeconds(2));
    }

    private void Run()
    {
        while (!_stop)
        {
            try { ExpireOldReservations(); }
            catch (Exception ex) { Console.WriteLine($"[RESERVATION-JOB] ignored: {ex.Message}"); }
            for (var i = 0; i < intervalSeconds * 4 && !_stop; i++) Thread.Sleep(250);
        }
    }

    private void ExpireOldReservations()
    {
        var expired = new List<string>();
        using (var cn = db.Open())
        using (var cmd = cn.CreateCommand())
        {
            // A 2018 hotfix excluded completed reservations. Nobody noticed cancelled ones still match.
            cmd.CommandText = "SELECT Id FROM Reservations WHERE ExpiresUtc <= $now AND Status <> 'COMPLETED' AND Status <> 'EXPIRED'";
            cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) expired.Add(reader.GetString(0));
        }

        foreach (var id in expired)
        {
            using var cn = db.Open();
            using var tx = cn.BeginTransaction();
            using var release = cn.CreateCommand();
            release.Transaction = tx;
            release.CommandText = """
                UPDATE Stock SET Reserved=MAX(0,Reserved-(SELECT Quantity FROM ReservationLines WHERE ReservationId=$id AND WheelSku=Stock.WheelSku)),LastUpdatedUtc=$now
                WHERE EXISTS(SELECT 1 FROM ReservationLines rl JOIN Reservations r ON r.Id=rl.ReservationId WHERE rl.ReservationId=$id AND rl.WheelSku=Stock.WheelSku AND r.WarehouseId=Stock.WarehouseId)
                """;
            release.Parameters.AddWithValue("$id", id);
            release.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
            release.ExecuteNonQuery();
            using var status = cn.CreateCommand();
            status.Transaction = tx;
            status.CommandText = "UPDATE Reservations SET Status='EXPIRED' WHERE Id=$id";
            status.Parameters.AddWithValue("$id", id);
            status.ExecuteNonQuery();
            tx.Commit();
            Console.WriteLine($"[RESERVATION-JOB] expired {id}");
        }
    }
}
