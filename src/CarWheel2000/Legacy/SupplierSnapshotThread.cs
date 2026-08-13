using CarWheel2000.Integrations;
using CarWheel2000.Suppliers;

namespace CarWheel2000.Legacy;

public sealed class SupplierSnapshotThread(LegacyDatabase database, OldSupplierClient supplier, SupplierSnapshotRepository snapshots)
{
    private Thread? _thread;
    private volatile bool _stop;
    public bool IsAlive => _thread?.IsAlive == true;

    public void Start()
    {
        if (_thread?.IsAlive == true) return;
        _stop = false;
        _thread = new Thread(Run) { IsBackground = true, Name = "CW2K supplier polling" };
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
            for (var i = 0; i < 240 && !_stop; i++) Thread.Sleep(250);
            if (_stop) break;
            try
            {
                var rows = LegacySql.Rows(database, "SELECT s.WheelSku,s.WarehouseId,w.Code FROM Stock s JOIN Warehouses w ON w.Id=s.WarehouseId WHERE s.OnHand-s.Reserved < 5 ORDER BY s.LastUpdatedUtc LIMIT 3");
                foreach (var row in rows)
                {
                    var count = supplier.GetAvailableUnits(row.Text("WheelSku"), row.Text("Code"));
                    snapshots.Save(row.Text("WheelSku"), row.Number("WarehouseId"), count, "POLL");
                }
            }
            catch (Exception ex) { Console.WriteLine("[SUPPLIER-POLL] " + ex.Message); }
        }
    }
}
