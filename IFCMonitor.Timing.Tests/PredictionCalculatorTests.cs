using IFCMonitor.Timing.Statistics;

namespace IFCMonitor.Timing.Tests;

public class PredictionCalculatorTests
{
    private readonly PredictionCalculator _calculator = new();

    [Fact]
    public void CalculateStatistics_ComputesExpectedValues()
    {
        var stats = _calculator.CalculateStatistics([6.5, 6.7, 6.8, 6.9, 6.6]);

        Assert.Equal(5, stats.SampleCount);
        Assert.InRange(stats.Average, 6.6, 6.8);
        Assert.InRange(stats.Median, 6.6, 6.8);
        Assert.Equal(6.5, stats.Minimum);
        Assert.Equal(6.9, stats.Maximum);
        Assert.True(stats.ExponentialMovingAverage > 0);
    }

    [Fact]
    public void CalculatePercentile_ReturnsApproximate95th()
    {
        var values = Enumerable.Range(1, 20).Select(i => (double)i).ToList();
        var p95 = _calculator.CalculatePercentile(values, 95);
        Assert.InRange(p95, 18, 20);
    }
}
