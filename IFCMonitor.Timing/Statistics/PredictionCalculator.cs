using IFCMonitor.Timing.Interfaces;
using IFCMonitor.Timing.Models;

namespace IFCMonitor.Timing.Statistics;

/// <summary>
/// Statistical calculations for timing metrics.
/// </summary>
public sealed class PredictionCalculator : ITimingPredictor
{
    public TimingStatistics CalculateStatistics(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            return new TimingStatistics();
        }

        var ordered = values.OrderBy(v => v).ToList();
        var average = ordered.Average();
        var median = Median(ordered);
        var stdDev = CalculateStandardDeviation(ordered, average);
        var ema = CalculateExponentialMovingAverage(ordered);
        var rolling = ordered.Count <= 5 ? average : ordered[^5..].Average();
        var moving = ordered.Count <= 3 ? average : ordered[^3..].Average();

        return new TimingStatistics
        {
            Average = average,
            Median = median,
            Minimum = ordered.First(),
            Maximum = ordered.Last(),
            StandardDeviation = stdDev,
            Percentile95 = CalculatePercentile(ordered, 95),
            RollingAverage = rolling,
            MovingAverage = moving,
            ExponentialMovingAverage = ema,
            SampleCount = ordered.Count
        };
    }

    public double CalculateExponentialMovingAverage(IReadOnlyList<double> values, double? previousEma = null)
    {
        if (values.Count == 0)
        {
            return previousEma ?? 0;
        }

        var alpha = TimingConstants.EmaSmoothingFactor;
        var ema = previousEma ?? values[0];

        foreach (var value in values)
        {
            ema = alpha * value + (1 - alpha) * ema;
        }

        return ema;
    }

    public double CalculatePercentile(IReadOnlyList<double> values, double percentile)
    {
        if (values.Count == 0)
        {
            return 0;
        }

        var ordered = values.OrderBy(v => v).ToList();
        var rank = percentile / 100.0 * (ordered.Count - 1);
        var lower = (int)Math.Floor(rank);
        var upper = (int)Math.Ceiling(rank);

        if (lower == upper)
        {
            return ordered[lower];
        }

        var weight = rank - lower;
        return ordered[lower] + (ordered[upper] - ordered[lower]) * weight;
    }

    internal static double Median(IReadOnlyList<double> values)
    {
        if (values.Count == 0)
        {
            return 0;
        }

        var ordered = values.OrderBy(v => v).ToList();
        var mid = ordered.Count / 2;

        return ordered.Count % 2 == 0
            ? (ordered[mid - 1] + ordered[mid]) / 2.0
            : ordered[mid];
    }

    private static double CalculateStandardDeviation(IReadOnlyList<double> values, double average)
    {
        if (values.Count <= 1)
        {
            return 0;
        }

        var variance = values.Sum(v => Math.Pow(v - average, 2)) / values.Count;
        return Math.Sqrt(variance);
    }
}
