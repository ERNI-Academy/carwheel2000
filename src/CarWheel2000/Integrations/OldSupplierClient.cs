namespace CarWheel2000.Integrations;

public sealed class OldSupplierClient
{
    public int GetAvailableUnits(string sku, string depotCode)
    {
        Thread.Sleep(650);
        if (sku.Equals("SUP-TIMEOUT", StringComparison.OrdinalIgnoreCase)) throw new TimeoutException("Supplier SOAP gateway did not answer");
        return 7 + (sku.Sum(c => c) + depotCode.Sum(c => c)) % 12;
    }
}
