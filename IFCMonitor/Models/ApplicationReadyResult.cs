namespace IFCMonitor.Models;

/// <summary>
/// Result of application readiness detection for a process.
/// </summary>
public sealed class ApplicationReadyResult
{
    public bool IsReady { get; init; }

    public DateTimeOffset ProcessStartTime { get; init; }

    public DateTimeOffset? MainWindowDetected { get; init; }

    public DateTimeOffset? InputIdleReached { get; init; }

    public DateTimeOffset? ApplicationReady { get; init; }

    public TimeSpan Elapsed { get; init; }

    public string? FailureReason { get; init; }
}
