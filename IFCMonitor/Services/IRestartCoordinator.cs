using IFCMonitor.Models;
using IFCMonitor.Timing.Interfaces;
using IFCMonitor.Timing.Models;

namespace IFCMonitor.Services;

/// <summary>
/// Coordinates adaptive restart sequencing using the timing engine.
/// </summary>
public interface IRestartCoordinator
{
    Task<RestartExecutionResult> ExecuteRestartAsync(
        PropertyConfig property,
        int? oldPid,
        AppSettings settings,
        int attemptNumber,
        int maxAttempts,
        IProgress<MonitorProgressReport>? progress = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Outcome of a coordinated restart attempt.
/// </summary>
public sealed class RestartExecutionResult
{
    public bool Succeeded { get; init; }

    public int? ProcessId { get; init; }

    public int ConnectionCount { get; init; }

    public TimingRestartRecord Record { get; init; } = new();

    public string? FailureReason { get; init; }
}
