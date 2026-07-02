using IFCMonitor.Timing.Statistics;

namespace IFCMonitor.Timing.Tests;

public class OutlierDetectorTests
{
    [Fact]
    public void FilterOutliers_RemovesExtremeValue()
    {
        var filtered = OutlierDetector.FilterOutliers(
            [6.5, 6.6, 6.7, 6.8, 48.0],
            modifiedZThreshold: 3.5);

        Assert.DoesNotContain(48.0, filtered);
        Assert.Equal(4, filtered.Count);
    }

    [Fact]
    public void FilterOutliers_KeepsSmallSamples()
    {
        var values = new List<double> { 6.5, 48.0 };
        var filtered = OutlierDetector.FilterOutliers(values, 3.5);
        Assert.Equal(values, filtered);
    }
}
