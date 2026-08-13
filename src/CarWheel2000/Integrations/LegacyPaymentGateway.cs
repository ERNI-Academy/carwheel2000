namespace CarWheel2000.Integrations;

public sealed class LegacyPaymentGateway
{
    public PaymentResult Charge(string token, long amountCents)
    {
        Thread.Sleep(token.Equals("MANUAL-REVIEW", StringComparison.OrdinalIgnoreCase) ? 2500 : 900);
        if (token.Equals("DECLINED", StringComparison.OrdinalIgnoreCase)) return new PaymentResult(false, "", "Card declined by acquiring bank");
        return new PaymentResult(true, "PAY-" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant(), null);
    }
}

public sealed record PaymentResult(bool Paid, string Reference, string? Error);
