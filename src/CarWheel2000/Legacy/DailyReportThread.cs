using CarWheel2000.Reporting;

namespace CarWheel2000.Legacy;

public sealed class DailyReportThread(DailyReportBuilder reports)
{
    private Thread? _thread;
    private volatile bool _stop;
    public bool IsAlive => _thread?.IsAlive == true;

    public void Start()
    {
        if (_thread?.IsAlive == true) return;
        _stop = false;
        _thread = new Thread(Run) { IsBackground = true, Name = "CW2K daily report" };
        _thread.Start();
    }

    public void Stop()
    {
        _stop = true;
        _thread?.Join(TimeSpan.FromSeconds(2));
    }

    private void Run()
    {
        var lastGenerated = DateOnly.MinValue;
        while (!_stop)
        {
            try
            {
                var target = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));
                if (target != lastGenerated)
                {
                    reports.Generate(target);
                    lastGenerated = target;
                }
            }
            catch (Exception ex) { Console.WriteLine("[REPORT-JOB] " + ex.Message); }
            for (var i = 0; i < 240 && !_stop; i++) Thread.Sleep(250);
        }
    }
}
