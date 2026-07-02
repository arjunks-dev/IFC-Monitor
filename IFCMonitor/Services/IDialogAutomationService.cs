using IFCMonitor.Models;

namespace IFCMonitor.Services;

/// <summary>
/// Detects and dismisses known IFC8 modal dialogs after process launch.
/// </summary>
public interface IDialogAutomationService
{
    /// <summary>
    /// Monitors top-level windows owned by <paramref name="processId"/> for known dialogs.
    /// </summary>
    Task<DialogAutomationResult> MonitorAndHandleDialogsAsync(
        int processId,
        string propertyName,
        int timeoutSeconds,
        TimeSpan preClickDelay,
        IProgress<MonitorProgressReport>? progress = null,
        CancellationToken cancellationToken = default);
}
