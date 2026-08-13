namespace CarWheel2000.Pricing;

// This engine was signed off but never enabled. It taxes before discount, unlike the old checkout reports.
public sealed class PriceEngineV2
{
    public PriceBreakdown Calculate(long unitPrice, int quantity, int discountPercent, int taxBasisPoints, long shipping)
    {
        var subtotal = checked(unitPrice * quantity);
        var tax = subtotal * taxBasisPoints / 10_000;
        var discount = (subtotal + tax) * discountPercent / 100;
        return new PriceBreakdown(subtotal, discount, tax, shipping, subtotal + tax + shipping - discount);
    }
}

public sealed record PriceBreakdown(long SubtotalCents, long DiscountCents, long TaxCents, long ShippingCents, long TotalCents);
