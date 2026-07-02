using IFCMonitor.Timing.Models;

namespace IFCMonitor.Timing.Statistics;

/// <summary>
/// Calculates adaptive delays with safety margins.
/// </summary>
public static class AdaptiveDelayCalculator
{
    public static TimeSpan WithSafetyMargin(double predictedSeconds, PropertyTimingProfile profile)
    {
        var margin = profile.CurrentSafetyMarginSeconds;

        if (profile.ConfidenceScore < 40)
        {
            margin = TimingConstants.MaxSafetyMarginSeconds;
        }
        else if (profile.ConfidenceScore < 70)
        {
            margin = Math.Max(margin, TimingConstants.InitialSafetyMarginSeconds);
        }

        return TimeSpan.FromSeconds(Math.Max(0.5, predictedSeconds + margin));
    }

    public static void ApplyFailure(PropertyTimingProfile profile)
    {
        profile.FailedRestarts++;
        profile.ConsecutiveSuccesses = 0;
        profile.CurrentSafetyMarginSeconds = Math.Min(
            TimingConstants.MaxSafetyMarginSeconds,
            profile.CurrentSafetyMarginSeconds + TimingConstants.SafetyMarginIncreaseOnFailureSeconds);
    }

    public static void ApplySuccess(PropertyTimingProfile profile)
    {
        profile.SuccessfulRestarts++;
        profile.ConsecutiveSuccesses++;

        if (profile.ConsecutiveSuccesses >= TimingConstants.ConsecutiveSuccessesBeforeMarginReduction)
        {
            profile.CurrentSafetyMarginSeconds = Math.Max(
                TimingConstants.MinSafetyMarginSeconds,
                profile.CurrentSafetyMarginSeconds - TimingConstants.SafetyMarginDecreaseOnSuccessSeconds);
            profile.ConsecutiveSuccesses = 0;
        }
    }

    public static double GetDefaultDelay(double emaValue, double fallbackSeconds)
    {
        return emaValue > 0 ? emaValue : fallbackSeconds;
    }
}
