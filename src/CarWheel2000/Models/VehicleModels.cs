namespace CarWheel2000.Models;

public sealed class CustomerVehicleVm
{
    public int Id { get; set; }
    public string Nickname { get; set; } = "";
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public int VehicleYear { get; set; }
    public string BoltPattern { get; set; } = "";
    public int PreferredDiameter { get; set; }
    public DateTime CreatedUtc { get; set; }
    public string DisplayName => $"{VehicleYear} {Make} {Model}";
}

public sealed class SaveVehicleRequest
{
    public string Nickname { get; set; } = "";
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public int VehicleYear { get; set; }
    public string BoltPattern { get; set; } = "";
    public int PreferredDiameter { get; set; }
}

public sealed class FitmentCheckRequest
{
    public string Sku { get; set; } = "";
    public string Make { get; set; } = "";
    public string Model { get; set; } = "";
    public int VehicleYear { get; set; }
}

public sealed class FitmentResult
{
    public bool Fits { get; set; }
    public string Confidence { get; set; } = "UNKNOWN";
    public string Message { get; set; } = "";
    public string? ExpectedBoltPattern { get; set; }
    public string? ActualBoltPattern { get; set; }
    public string Source { get; set; } = "legacy-table";
}
