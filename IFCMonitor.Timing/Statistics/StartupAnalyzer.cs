using IFCMonitor.Timing.Interfaces;
using IFCMonitor.Timing.Models;
using IFCMonitor.Timing.Statistics;

namespace IFCMonitor.Timing.Statistics;

/// <summary>
/// Updates profile predictions from restart history.
/// </summary>
public static class StartupAnalyzer
{
    public static void UpdateProfile(PropertyTimingProfile profile, ITimingPredictor predictor)
    {
        var successful = profile.History.Where(r => r.Succeeded).ToList();
        if (successful.Count == 0)
        {
            return;
        }

        var startupValues = FilterMetric(successful, r => r.TotalStartupSeconds);
        var inputIdleValues = FilterMetric(successful, r => r.ApplicationReadySeconds);
        var dialogValues = FilterMetric(successful, r => r.DialogDelaySeconds, TimingConstants.DefaultDialogDelaySeconds);
        var protocolValues = FilterMetric(successful, r => r.ProtocolReadySeconds);
        var recoveryValues = FilterMetric(successful, r => r.RecoveryDurationSeconds);
        var healthyValues = FilterMetric(successful, r => r.TcpConnectedSeconds);

        var startupStats = predictor.CalculateStatistics(startupValues);
        profile.AverageStartupSeconds = startupStats.ExponentialMovingAverage;
        profile.AverageInputIdleSeconds = predictor.CalculateStatistics(inputIdleValues).ExponentialMovingAverage;
        profile.AverageDialogDelaySeconds = predictor.CalculateStatistics(dialogValues).ExponentialMovingAverage;
        profile.AverageProtocolReadySeconds = predictor.CalculateStatistics(protocolValues).ExponentialMovingAverage;
        profile.AverageHealthyTimeSeconds = predictor.CalculateStatistics(healthyValues).ExponentialMovingAverage;
        profile.AverageRecoverySeconds = predictor.CalculateStatistics(recoveryValues).ExponentialMovingAverage;

        profile.EmaApplicationReadySeconds = profile.AverageInputIdleSeconds;
        profile.EmaDialogDelaySeconds = profile.AverageDialogDelaySeconds;
        profile.EmaProtocolReadySeconds = profile.AverageProtocolReadySeconds;
        profile.EmaTcpConnectedSeconds = profile.AverageHealthyTimeSeconds;
        profile.EmaRecoverySeconds = profile.AverageRecoverySeconds;

        profile.CurrentPredictionSeconds = startupStats.ExponentialMovingAverage;
        profile.ConfidenceScore = ConfidenceCalculator.Calculate(profile, startupStats);

        if (profile.SuccessfulRestarts >= TimingConstants.CalibrationRestartCount)
        {
            profile.Mode = LearningMode.Adaptive;
        }
    }

    private static List<double> FilterMetric(
        IEnumerable<TimingRestartRecord> records,
        Func<TimingRestartRecord, double> selector,
        double minMeaningful = 0.1)
    {
        var values = records
            .Select(selector)
            .Where(v => v >= minMeaningful)
            .ToList();

        return OutlierDetector
            .FilterOutliers(values, TimingConstants.OutlierModifiedZThreshold)
            .ToList();
    }
}
