namespace IFCMonitor.Models;

/// <summary>
/// Raised after an XML LinkAlive handshake completes during a property health scan.
/// </summary>
public sealed class PropertyXmlCheckReport
{
    public required string PropertyName { get; init; }

    public int? LocalPort { get; init; }

    public required ProtocolHealthResult Result { get; init; }
}
