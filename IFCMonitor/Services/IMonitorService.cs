using IFCMonitor.Models;

namespace IFCMonitor.Services;

/// <summary>
/// Orchestrates periodic health checks, restarts, and state updates.
/// </summary>
public interface IMonitorService
{
    bool IsScanning { get; }

    DateTime? LastScanCompleted { get; }

    DateTime? NextScanScheduled { get; }

    IReadOnlyDictionary<string, PropertyMonitorState> States { get; }

    event EventHandler? StatesChanged;

    event EventHandler<DateTime>? NextScanChanged;

    event EventHandler<PropertyXmlCheckReport>? PropertyXmlCheckCompleted;

    Task StartAsync(CancellationToken cancellationToken = default);

    Task StopAsync(CancellationToken cancellationToken = default);

    Task RunScanAsync(CancellationToken cancellationToken = default);

    Task RestartPropertyAsync(string propertyName, CancellationToken cancellationToken = default);

  Task<bool> TestRestartPropertyAsync(
      string propertyName,
      IProgress<MonitorProgressReport> progress,
      CancellationToken cancellationToken = default);
}
