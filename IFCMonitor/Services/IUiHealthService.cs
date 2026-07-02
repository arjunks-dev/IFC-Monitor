using IFCMonitor.Models;

namespace IFCMonitor.Services;

/// <summary>
/// Verifies that an IFC8 interface is genuinely running by inspecting the
/// on-screen status indicators (green = healthy, red = failed), instead of
/// trusting a bare TCP ESTABLISHED socket.
/// </summary>
public interface IUiHealthService
{
    /// <summary>
    /// Inspects the link windows of <paramref name="processId"/> and reports how many
    /// status indicators are green versus red.
    /// </summary>
    /// <param name="expectedGreenIndicators">
    /// Minimum green indicators required for health. When 0, requires at least one
    /// green indicator and zero red indicators.
    /// </param>
    Task<UiHealthResult> CheckAsync(
        int processId,
        string propertyName,
        int expectedGreenIndicators,
        CancellationToken cancellationToken = default);
}
