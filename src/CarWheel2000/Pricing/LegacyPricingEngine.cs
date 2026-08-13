using CarWheel2000.Integrations;
using CarWheel2000.Legacy;
using CarWheel2000.Models;

namespace CarWheel2000.Pricing;

public sealed class LegacyPricingEngine(LegacyDatabase database, LegacyShippingDesk shipping, LegacyDiscountEngine discounts, LegacyTaxRules taxes)
{
    public PriceQuoteVm Quote(int userId, CreateQuoteRequest request)
    {
        if (request.Quantity is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(request.Quantity), "Quantity must be between 1 and 20.");
        using var cn = database.Open();
        using var wheel = cn.CreateCommand();
        wheel.CommandText = "SELECT Brand || ' ' || Model,PriceCents FROM Wheels WHERE Sku=$sku";
        wheel.Parameters.AddWithValue("$sku", request.Sku);
        using var reader = wheel.ExecuteReader();
        if (!reader.Read()) throw new InvalidOperationException("Wheel was not found.");
        var name = reader.GetString(0);
        var unitPrice = reader.GetInt64(1);
        var subtotal = checked(unitPrice * request.Quantity);
        var discount = discounts.Apply(request.CouponCode, subtotal, request.Quantity);
        var shippingQuote = shipping.GetQuote(request.Postcode, request.Quantity);
        var tax = taxes.Calculate(subtotal - discount.AmountCents + shippingQuote.AmountCents, request.Postcode);

        var quote = new PriceQuoteVm
        {
            QuoteId = "Q-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant(), Sku = request.Sku, WheelName = name,
            Quantity = request.Quantity, UnitPriceCents = unitPrice, SubtotalCents = subtotal, DiscountCents = discount.AmountCents,
            ShippingCents = shippingQuote.AmountCents, TaxCents = tax, TotalCents = subtotal - discount.AmountCents + shippingQuote.AmountCents + tax,
            CouponCode = request.CouponCode ?? "", Postcode = request.Postcode, ShippingService = shippingQuote.Service,
            Messages = [discount.Message, $"{shippingQuote.Service}: {shippingQuote.EstimatedDays} working days ({shippingQuote.Zone})", $"Tax table rate: {taxes.RateBasisPoints(request.Postcode) / 100m:0.##}%"]
        };
        Save(userId, quote);
        return quote;
    }

    private void Save(int userId, PriceQuoteVm quote)
    {
        using var cn = database.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "INSERT INTO Quotes(Id,UserId,WheelSku,Quantity,SubtotalCents,DiscountCents,TaxCents,ShippingCents,TotalCents,CouponCode,Postcode,CreatedUtc) VALUES($id,$user,$sku,$quantity,$subtotal,$discount,$tax,$shipping,$total,$coupon,$postcode,$now)";
        cmd.Parameters.AddWithValue("$id", quote.QuoteId); cmd.Parameters.AddWithValue("$user", userId); cmd.Parameters.AddWithValue("$sku", quote.Sku);
        cmd.Parameters.AddWithValue("$quantity", quote.Quantity); cmd.Parameters.AddWithValue("$subtotal", quote.SubtotalCents); cmd.Parameters.AddWithValue("$discount", quote.DiscountCents);
        cmd.Parameters.AddWithValue("$tax", quote.TaxCents); cmd.Parameters.AddWithValue("$shipping", quote.ShippingCents); cmd.Parameters.AddWithValue("$total", quote.TotalCents);
        cmd.Parameters.AddWithValue("$coupon", quote.CouponCode); cmd.Parameters.AddWithValue("$postcode", quote.Postcode); cmd.Parameters.AddWithValue("$now", DateTime.UtcNow.ToString("O"));
        cmd.ExecuteNonQuery();
    }
}
