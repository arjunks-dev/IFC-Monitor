using IFCMonitor.Models;

namespace IFCMonitor.Services;

/// <summary>
/// Verifies IFC8 link health by sending a framed LinkAlive XML enquiry over TCP
/// and checking for a positive protocol response.
/// </summary>
public interface IProtocolHealthService
{
    /// <summary>
    /// Probes the IFC8 interface's XML link health. Pass the running process id so the
    /// service can auto-detect the local XML listener port(s).
    /// </summary>
    Task<ProtocolHealthResult> CheckAsync(
        PropertyConfig property,
        AppSettings settings,
        int? processId,
        CancellationToken cancellationToken = default,
        int? maxAttemptsOverride = null);
}
