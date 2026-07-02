using IFCMonitor.Models;

namespace IFCMonitor.Services;

/// <summary>
/// Discovers and controls IFC processes by XML configuration path.
/// </summary>
public interface IProcessService
{
    Task<IReadOnlyList<ProcessInfo>> FindProcessesByXmlConfigAsync(
        string xmlConfigPath,
        CancellationToken cancellationToken = default);

    Task<int> StartProcessAsync(
        string executablePath,
        string xmlConfigPath,
        CancellationToken cancellationToken = default);

    Task StopProcessesAsync(
        IEnumerable<ProcessInfo> processes,
        string propertyName,
        CancellationToken cancellationToken = default);

    Task<bool> IsProcessRunningAsync(int processId, CancellationToken cancellationToken = default);
}
