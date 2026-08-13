using System.Collections.Concurrent;
using CarWheel2000.Integrations;

namespace CarWheel2000.Legacy;

public sealed class NotificationWorker(LegacyDatabase db, LegacyMailSender mail)
{
    private static readonly ConcurrentQueue<(string OrderId, string Recipient)> Work = new();
    private Thread? _thread;
    private volatile bool _stop;
    public bool IsAlive => _thread?.IsAlive == true;
    public int QueueDepth => Work.Count;

    public void Start()
    {
        if (_thread?.IsAlive == true) return;
        _stop = false;
        _thread = new Thread(Run) { IsBackground = true, Name = "CW2K mail pump" };
        _thread.Start();
    }

    public void Enqueue(string orderId, string recipient) => Work.Enqueue((orderId, recipient));

    public void Stop()
    {
        _stop = true;
        _thread?.Join(TimeSpan.FromSeconds(2));
    }

    private void Run()
    {
        while (!_stop)
        {
            if (!Work.TryDequeue(out var item))
            {
                Thread.Sleep(200);
                continue;
            }

            try
            {
                mail.Send(item.Recipient, "Your CarWheel order", $"Order {item.OrderId} was paid.");
                Update(item.OrderId, "SENT", null, false);
            }
            catch (Exception ex)
            {
                Update(item.OrderId, "FAILED", ex.Message, true);
            }
        }
    }

    private void Update(string orderId, string status, string? error, bool poisonOrderStatus)
    {
        using var cn = db.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "UPDATE Notifications SET Status=$status,Attempts=Attempts+1,LastError=$error,UpdatedUtc=$now WHERE Id=(SELECT MAX(Id) FROM Notifications WHERE OrderId=$order); UPDATE Orders SET NotificationStatus=$status" + (poisonOrderStatus ? ",Status='EMAIL_ERROR'" : "") + " WHERE Id=$order";
        cmd.Parameters.AddWithValue("$status", status);
        cmd.Parameters.AddWithValue("$error", (object?)error ?? DBNull.Value);
        cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
        cmd.Parameters.AddWithValue("$order", orderId);
        cmd.ExecuteNonQuery();
    }
}
