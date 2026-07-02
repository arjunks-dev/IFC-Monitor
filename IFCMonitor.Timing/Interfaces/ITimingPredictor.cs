using IFCMonitor.Timing.Models;

namespace IFCMonitor.Timing.Interfaces;

/// <summary>
/// Computes statistical predictions from timing history.
/// </summary>
public interface ITimingPredictor
{
    TimingStatistics CalculateStatistics(IReadOnlyList<double> values);

    double CalculateExponentialMovingAverage(IReadOnlyList<double> values, double? previousEma = null);

    double CalculatePercentile(IReadOnlyList<double> values, double percentile);
}
