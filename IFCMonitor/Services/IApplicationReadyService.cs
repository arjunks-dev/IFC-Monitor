using IFCMonitor.Models;

namespace IFCMonitor.Services;

/// <summary>
/// Detects when a launched IFC process is application-ready.
/// </summary>
public interface IApplicationReadyService
{
    Task<ApplicationReadyResult> WaitUntilReadyAsync(
        int processId,
        ApplicationReadyOptions options,
        IProgress<MonitorProgressReport>? progress = null,
        CancellationToken cancellationToken = default);
}
