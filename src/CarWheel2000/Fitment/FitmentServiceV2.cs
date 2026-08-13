using CarWheel2000.Models;

namespace CarWheel2000.Fitment;

public sealed class FitmentServiceV2
{
    public FitmentResult Compare(string wheelBoltPattern, CustomerVehicleVm vehicle)
    {
        var exact = wheelBoltPattern.Equals(vehicle.BoltPattern, StringComparison.OrdinalIgnoreCase);
        return new FitmentResult
        {
            Fits = exact,
            Confidence = exact ? "BOLT_PATTERN_ONLY" : "REJECTED",
            ActualBoltPattern = wheelBoltPattern,
            ExpectedBoltPattern = vehicle.BoltPattern,
            Message = exact ? "Bolt pattern is compatible; offset still requires verification." : "Bolt pattern is incompatible.",
            Source = "v2-calculator"
        };
    }
}
