namespace IFCMonitor.Timing.Statistics;

/// <summary>
/// Robust outlier detection using Median Absolute Deviation.
/// </summary>
public static class OutlierDetector
{
    public static IReadOnlyList<double> FilterOutliers(IReadOnlyList<double> values, double modifiedZThreshold)
    {
        if (values.Count < 3)
        {
            return values;
        }

        var median = PredictionCalculator.Median(values);
        var deviations = values.Select(v => Math.Abs(v - median)).ToList();
        var mad = PredictionCalculator.Median(deviations);

        if (mad <= double.Epsilon)
        {
            return values;
        }

        return values
            .Where(v => Math.Abs(0.6745 * (v - median) / mad) <= modifiedZThreshold)
            .ToList();
    }
}
