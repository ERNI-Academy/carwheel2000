namespace CarWheel2000.Models;

public sealed class PriceQuoteVm
{
    public string QuoteId { get; set; } = "";
    public string Sku { get; set; } = "";
    public string WheelName { get; set; } = "";
    public int Quantity { get; set; }
    public long UnitPriceCents { get; set; }
    public long SubtotalCents { get; set; }
    public long DiscountCents { get; set; }
    public long ShippingCents { get; set; }
    public long TaxCents { get; set; }
    public long TotalCents { get; set; }
    public string CouponCode { get; set; } = "";
    public string Postcode { get; set; } = "";
    public string ShippingService { get; set; } = "";
    public List<string> Messages { get; set; } = [];
    public decimal UnitPrice => UnitPriceCents / 100m;
    public decimal Subtotal => SubtotalCents / 100m;
    public decimal Discount => DiscountCents / 100m;
    public decimal Shipping => ShippingCents / 100m;
    public decimal Tax => TaxCents / 100m;
    public decimal Total => TotalCents / 100m;
}

public sealed class CreateQuoteRequest
{
    public string Sku { get; set; } = "";
    public int Quantity { get; set; } = 4;
    public string CouponCode { get; set; } = "";
    public string Postcode { get; set; } = "08001";
}

public sealed class CouponRecord
{
    public string Code { get; set; } = "";
    public string Description { get; set; } = "";
    public int PercentOff { get; set; }
    public long FixedOffCents { get; set; }
    public long MinimumCents { get; set; }
    public DateTime StartsUtc { get; set; }
    public DateTime EndsUtc { get; set; }
    public bool Active { get; set; }
}

public sealed record ShippingQuote(string Service, long AmountCents, int EstimatedDays, string Zone);

public sealed class QuotePageVm
{
    public CreateQuoteRequest Request { get; set; } = new();
    public PriceQuoteVm? Quote { get; set; }
    public IReadOnlyList<CouponRecord> Coupons { get; set; } = [];
    public string? Error { get; set; }
}
