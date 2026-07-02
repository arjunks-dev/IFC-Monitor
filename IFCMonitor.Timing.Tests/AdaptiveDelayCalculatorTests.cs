using IFCMonitor.Timing.Models;
using IFCMonitor.Timing.Statistics;

namespace IFCMonitor.Timing.Tests;

public class AdaptiveDelayCalculatorTests
{
    [Fact]
    public void ApplyFailure_IncreasesSafetyMargin()
    {
        var profile = new PropertyTimingProfile { CurrentSafetyMarginSeconds = 2.0 };
        AdaptiveDelayCalculator.ApplyFailure(profile);

        Assert.Equal(2.5, profile.CurrentSafetyMarginSeconds);
        Assert.Equal(0, profile.ConsecutiveSuccesses);
    }

    [Fact]
    public void WithSafetyMargin_UsesLargerMarginForLowConfidence()
    {
        var profile = new PropertyTimingProfile
        {
            ConfidenceScore = 20,
            CurrentSafetyMarginSeconds = 1.5
        };

        var delay = AdaptiveDelayCalculator.WithSafetyMargin(6.7, profile);
        Assert.True(delay.TotalSeconds >= 6.7 + 3.0 - 0.01);
    }
}
