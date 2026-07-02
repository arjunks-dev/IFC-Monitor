namespace IFCMonitor.Models;

/// <summary>
/// Outcome of post-launch dialog monitoring for a process.
/// </summary>
public sealed class DialogAutomationResult
{
    public bool DialogDetected { get; init; }

    public bool DialogHandled { get; init; }

    public string? DialogTitle { get; init; }

    public string? DialogText { get; init; }

    public string? ActionTaken { get; init; }

    public TimeSpan? TimeToDismiss { get; init; }

    public DateTimeOffset? DetectedAt { get; init; }

    public DateTimeOffset? ClickedAt { get; init; }

    public string? FailureReason { get; init; }
}
