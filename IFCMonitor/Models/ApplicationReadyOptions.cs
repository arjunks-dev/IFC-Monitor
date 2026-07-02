namespace IFCMonitor.Models;

/// <summary>
/// Options for detecting when an IFC process is application-ready.
/// </summary>
public sealed class ApplicationReadyOptions
{
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);

    public int CpuSampleIntervalMs { get; init; } = 250;

    public double CpuIdleThresholdPercent { get; init; } = 2.0;

    public double CpuIdleRequiredSeconds { get; init; } = 2.0;
}
