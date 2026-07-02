namespace IFCMonitor.Models;

/// <summary>
/// Health of a single IFC8 link/interface window's status indicators.
/// </summary>
public sealed record UiWindowHealth(string Title, int GreenIndicators, int RedIndicators);

/// <summary>
/// Aggregate result of inspecting the IFC8 interface UI status indicators.
/// </summary>
public sealed class UiHealthResult
{
    /// <summary>All required indicators are green and none are red.</summary>
    public bool IsHealthy { get; init; }

    /// <summary>No interface windows / colored indicators could be read (do not treat as failure).</summary>
    public bool Inconclusive { get; init; }

    public int GreenIndicators { get; init; }

    public int RedIndicators { get; init; }

    public int WindowCount { get; init; }

    public IReadOnlyList<UiWindowHealth> Windows { get; init; } = [];

    public string Summary { get; init; } = string.Empty;
}
