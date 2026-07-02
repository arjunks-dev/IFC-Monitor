using IFCMonitor.Timing.Models;

namespace IFCMonitor.Timing.Interfaces;

/// <summary>
/// Adaptive timing engine that learns per-property startup behavior.
/// </summary>
public interface ITimingEngine
{
    event EventHandler? ProfilesChanged;

    IReadOnlyDictionary<string, PropertyTimingProfile> Profiles { get; }

    Task InitializeAsync(IEnumerable<string> propertyNames, CancellationToken cancellationToken = default);

    TimeSpan GetCooldownDelay(string propertyName);

    TimeSpan GetApplicationReadyDelay(string propertyName);

    TimeSpan GetDialogDelay(string propertyName);

    TimeSpan GetProtocolDelay(string propertyName);

    TimeSpan GetConnectionWaitTimeout(string propertyName);

    PropertyTimingProfile GetProfile(string propertyName);

    Task RecordSuccessfulRestartAsync(string propertyName, TimingRestartRecord record, CancellationToken cancellationToken = default);

    Task RecordFailedRestartAsync(string propertyName, TimingRestartRecord? record = null, CancellationToken cancellationToken = default);

    void UpdatePrediction(string propertyName);

    Task ResetLearningAsync(string propertyName, CancellationToken cancellationToken = default);

    Task ResetAllLearningAsync(CancellationToken cancellationToken = default);

    Task<string> ExportStatisticsAsync(string propertyName, TimingExportFormat format, CancellationToken cancellationToken = default);
}
