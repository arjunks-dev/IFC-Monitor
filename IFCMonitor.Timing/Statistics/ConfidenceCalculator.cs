using IFCMonitor.Timing.Models;

namespace IFCMonitor.Timing.Statistics;

/// <summary>
/// Computes confidence scores from timing stability.
/// </summary>
public static class ConfidenceCalculator
{
    public static double Calculate(PropertyTimingProfile profile, TimingStatistics startupStats)
    {
        if (profile.SuccessfulRestarts == 0)
        {
            return 0;
        }

        var sampleFactor = Math.Min(1.0, profile.SuccessfulRestarts / (double)TimingConstants.HistoryCapacity);
        var stabilityFactor = startupStats.Average <= 0
            ? 0
            : Math.Max(0, 1 - startupStats.StandardDeviation / startupStats.Average);

        var failurePenalty = profile.FailedRestarts == 0
            ? 1.0
            : Math.Max(0.2, 1.0 - profile.FailedRestarts * 0.08);

        var score = (sampleFactor * 0.45 + stabilityFactor * 0.45 + failurePenalty * 0.10) * 100;
        return Math.Clamp(score, 0, 100);
    }
}
