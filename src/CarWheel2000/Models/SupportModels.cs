namespace CarWheel2000.Models;

public sealed class SupportNoteVm
{
    public int Id { get; set; }
    public string OrderId { get; set; } = "";
    public string Author { get; set; } = "";
    public string Note { get; set; } = "";
    public string Visibility { get; set; } = "";
    public DateTime CreatedUtc { get; set; }
}

public sealed class AddSupportNoteRequest
{
    public string Note { get; set; } = "";
    public string Visibility { get; set; } = "INTERNAL";
}

public sealed class ReturnCaseVm
{
    public string Id { get; set; } = "";
    public string OrderId { get; set; } = "";
    public string Customer { get; set; } = "";
    public string Reason { get; set; } = "";
    public string Status { get; set; } = "";
    public long RefundCents { get; set; }
    public DateTime CreatedUtc { get; set; }
    public decimal Refund => RefundCents / 100m;
}

public sealed class CreateReturnRequest
{
    public string OrderId { get; set; } = "";
    public string Reason { get; set; } = "";
}

public sealed class CustomerReturnPageVm
{
    public List<OrderVm> Orders { get; set; } = [];
    public List<ReturnCaseVm> Returns { get; set; } = [];
}
