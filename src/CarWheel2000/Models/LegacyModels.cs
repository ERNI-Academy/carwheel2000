namespace CarWheel2000.Models;

public class CatalogItem
{
    public string Sku { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public int Diameter { get; set; }
    public decimal Width { get; set; }
    public string BoltPattern { get; set; } = "";
    public long PriceCents { get; set; }
    public string Description { get; set; } = "";
    public int Available { get; set; }
    public string Fitment { get; set; } = "";
    public decimal Price => PriceCents / 100m;
}

public class ReservationVm
{
    public string Id { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public DateTime ExpiresUtc { get; set; }
    public long TotalCents { get; set; }
    public int WarehouseId { get; set; }
    public string Warehouse { get; set; } = "";
    public List<ReservationLineVm> Lines { get; set; } = [];
    public decimal Total => TotalCents / 100m;
}

public class ReservationLineVm
{
    public string Sku { get; set; } = "";
    public string Name { get; set; } = "";
    public int Quantity { get; set; }
    public long UnitPriceCents { get; set; }
}

public class OrderVm
{
    public string Id { get; set; } = "";
    public string ReservationId { get; set; } = "";
    public string Status { get; set; } = "";
    public string DisplayStatus => Status switch
    {
        "PAID" => "Confirmed",
        "SHIPPED" => "Shipped",
        "CANCELLED" => "Cancelled",
        _ => "Processing"
    };
    public long TotalCents { get; set; }
    public string PaymentReference { get; set; } = "";
    public string NotificationStatus { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
    public decimal Total => TotalCents / 100m;
    public List<ReservationLineVm> Lines { get; set; } = [];
}

public class WarehouseStockVm
{
    public int StockId { get; set; }
    public int WarehouseId { get; set; }
    public string Warehouse { get; set; } = "";
    public string Sku { get; set; } = "";
    public string Wheel { get; set; } = "";
    public int OnHand { get; set; }
    public int Reserved { get; set; }
    public int Available => OnHand - Reserved;
}

public class SupportOrderVm
{
    public string Id { get; set; } = "";
    public string Customer { get; set; } = "";
    public string CustomerEmail { get; set; } = "";
    public string Status { get; set; } = "";
    public string NotificationStatus { get; set; } = "";
    public string PaymentStatus { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
}

public sealed class LoginVm
{
    public string UserName { get; set; } = "";
    public string Password { get; set; } = "";
    public string? ReturnUrl { get; set; }
    public string? Error { get; set; }
}

public sealed class RegisterVm
{
    public string DisplayName { get; set; } = "";
    public string UserName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string ConfirmPassword { get; set; } = "";
    public string? Error { get; set; }
}

public sealed class CreateReservationRequest
{
    public string Sku { get; set; } = "";
    public int WarehouseId { get; set; }
    public int Quantity { get; set; }
}

public sealed class CheckoutRequest
{
    public string ReservationId { get; set; } = "";
    public string PaymentToken { get; set; } = "AUTHORIZED";
}

public sealed class StockAdjustmentRequest
{
    public string Sku { get; set; } = "";
    public int WarehouseId { get; set; }
    public int Delta { get; set; }
    public string Reason { get; set; } = "Manual correction";
}

public sealed class SupplierSyncRequest
{
    public string Sku { get; set; } = "";
    public int WarehouseId { get; set; }
}
