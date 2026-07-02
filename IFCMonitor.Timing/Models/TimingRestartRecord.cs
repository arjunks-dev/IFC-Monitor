namespace IFCMonitor.Timing.Models;

/// <summary>
/// Milestone timestamps captured during a single restart attempt.
/// </summary>
public sealed class TimingRestartRecord
{
    public DateTimeOffset ProcessStartTime { get; set; }

    public DateTimeOffset? MainWindowDetected { get; set; }

    public DateTimeOffset? InputIdleReached { get; set; }

    public DateTimeOffset? ApplicationReady { get; set; }

    public DateTimeOffset? DialogDetected { get; set; }

    public DateTimeOffset? DialogClicked { get; set; }

    public DateTimeOffset? TcpConnected { get; set; }

    public DateTimeOffset? ExpectedConnectionsReached { get; set; }

    public DateTimeOffset? UiHealthy { get; set; }

    public DateTimeOffset? RestartCompleted { get; set; }

    public double PredictedStartupSeconds { get; set; }

    public double ConfidenceScore { get; set; }

    public bool Succeeded { get; set; }

    public double ApplicationReadySeconds =>
        SecondsBetween(ProcessStartTime, ApplicationReady);

    public double DialogDelaySeconds =>
        SecondsBetween(ApplicationReady, DialogDetected);

    public double ProtocolReadySeconds =>
        SecondsBetween(DialogClicked, TcpConnected);

    public double TcpConnectedSeconds =>
        SecondsBetween(ProcessStartTime, TcpConnected);

    public double RecoveryDurationSeconds =>
        SecondsBetween(ProcessStartTime, RestartCompleted);

    public double TotalStartupSeconds =>
        SecondsBetween(ProcessStartTime, ExpectedConnectionsReached ?? RestartCompleted);

    public double PredictionErrorSeconds =>
        Succeeded ? TotalStartupSeconds - PredictedStartupSeconds : 0;

    private static double SecondsBetween(DateTimeOffset? start, DateTimeOffset? end)
    {
        if (!start.HasValue || !end.HasValue)
        {
            return 0;
        }

        return Math.Max(0, (end.Value - start.Value).TotalSeconds);
    }
}
