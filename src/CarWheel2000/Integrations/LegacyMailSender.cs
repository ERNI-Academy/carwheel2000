namespace CarWheel2000.Integrations;

public sealed class LegacyMailSender
{
    public void Send(string recipient, string subject, string body)
    {
        Thread.Sleep(350);
        if (recipient.EndsWith("@delivery-errors.carwheel2000.eu", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Mail relay rejected recipient");
        Console.WriteLine($"[MAIL] to={recipient} subject={subject} bytes={body.Length}");
    }
}
