using CarWheel2000.Fitment;
using CarWheel2000.Models;
using Xunit;

namespace CarWheel2000.Tests;

public sealed class FitmentV2Tests
{
    [Fact]
    public void Exact_bolt_pattern_is_only_partial_confidence()
    {
        var result = new FitmentServiceV2().Compare("5x112", new CustomerVehicleVm { BoltPattern = "5X112" });
        Assert.True(result.Fits);
        Assert.Equal("BOLT_PATTERN_ONLY", result.Confidence);
    }

    [Fact]
    public void Different_bolt_pattern_is_rejected()
    {
        var result = new FitmentServiceV2().Compare("5x120", new CustomerVehicleVm { BoltPattern = "5x112" });
        Assert.False(result.Fits);
        Assert.Equal("REJECTED", result.Confidence);
    }
}
