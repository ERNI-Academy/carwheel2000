using CarWheel2000.Legacy;
using CarWheel2000.Models;

namespace CarWheel2000.Pricing;

public sealed class LegacyDiscountEngine(LegacyDatabase database)
{
    public (long AmountCents, string Message) Apply(string? code, long subtotalCents, int quantity)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            if (quantity >= 8) return (1500, "Automatic fleet-set reduction");
            return (0, "No discount applied");
        }

        CouponRecord? coupon = null;
        using var cn = database.Open();
        using var cmd = cn.CreateCommand();
        cmd.CommandText = "SELECT Code,Description,PercentOff,FixedOffCents,MinimumCents,StartsUtc,EndsUtc,Active FROM Coupons WHERE upper(Code)=upper($code)";
        cmd.Parameters.AddWithValue("$code", code.Trim());
        using var reader = cmd.ExecuteReader();
        if (reader.Read()) coupon = new CouponRecord
        {
            Code = reader.GetString(0), Description = reader.GetString(1), PercentOff = reader.GetInt32(2), FixedOffCents = reader.GetInt64(3),
            MinimumCents = reader.GetInt64(4), StartsUtc = DateTime.Parse(reader.GetString(5)), EndsUtc = DateTime.Parse(reader.GetString(6)), Active = reader.GetInt32(7) == 1
        };
        if (coupon == null) return (0, "Coupon was not recognized");
        if (!coupon.Active || DateTime.UtcNow < coupon.StartsUtc || DateTime.UtcNow > coupon.EndsUtc) return (0, "Coupon is no longer active");
        if (subtotalCents < coupon.MinimumCents) return (0, $"Coupon requires €{coupon.MinimumCents / 100m:0.00}");

        var reduction = coupon.FixedOffCents + (long)Math.Round(subtotalCents * coupon.PercentOff / 100m, MidpointRounding.ToEven);
        return (Math.Min(reduction, subtotalCents), coupon.Description);
    }
}
