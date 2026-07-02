namespace IFCMonitor.Timing.Models;

/// <summary>
/// Statistical summary for a timing metric series.
/// </summary>
public sealed class TimingStatistics
{
    public double Average { get; init; }

    public double Median { get; init; }

    public double Minimum { get; init; }

    public double Maximum { get; init; }

    public double StandardDeviation { get; init; }

    public double Percentile95 { get; init; }

    public double RollingAverage { get; init; }

    public double MovingAverage { get; init; }

    public double ExponentialMovingAverage { get; init; }

    public int SampleCount { get; init; }
}
