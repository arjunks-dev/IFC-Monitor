namespace IFCMonitor.Models;

/// <summary>
/// Result of sending a framed LinkAlive XML enquiry to an IFC8 endpoint.
/// </summary>
public sealed class ProtocolHealthResult
{
    public bool IsHealthy { get; init; }

    /// <summary>No listener could be probed (e.g. port not found) — do not treat as failure.</summary>
    public bool Inconclusive { get; init; }

    public int Attempts { get; init; }

    public string? ResponseSnippet { get; init; }

    public string Summary { get; init; } = string.Empty;

    public string? FailureReason { get; init; }
}
