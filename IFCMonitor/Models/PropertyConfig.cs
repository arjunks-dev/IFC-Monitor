using Newtonsoft.Json;

namespace IFCMonitor.Models;

/// <summary>
/// Configuration for a single IFC property instance to monitor.
/// </summary>
public sealed class PropertyConfig
{
    [JsonProperty("Name")]
    public string Name { get; set; } = string.Empty;

    [JsonProperty("Ip")]
    public string Ip { get; set; } = string.Empty;

    [JsonProperty("Port")]
    public int Port { get; set; }

    [JsonProperty("ExpectedConnections")]
    public int ExpectedConnections { get; set; }

    [JsonProperty("ExecutablePath")]
    public string ExecutablePath { get; set; } = string.Empty;

    [JsonProperty("XmlConfigPath")]
    public string XmlConfigPath { get; set; } = string.Empty;

    /// <summary>
    /// Number of green UI status indicators expected when the interface is healthy
    /// (e.g. 6 for a property with two link windows each showing Ref#/Link/Comm).
    /// When 0, the check only requires at least one green and zero red indicators.
    /// </summary>
    [JsonProperty("ExpectedGreenIndicators")]
    public int ExpectedGreenIndicators { get; set; }

    /// <summary>Override probe host; empty uses Ip or 127.0.0.1 when HealthCheckUseLocalHost is true.</summary>
    [JsonProperty("HealthCheckHost")]
    public string HealthCheckHost { get; set; } = string.Empty;

    /// <summary>
    /// Local XML_POS listener port on loopback (e.g. 5505). Required for XML LinkAlive health
    /// checks and wake-up handshakes. When 0, the monitor auto-detects from the process PID.
    /// </summary>
    [JsonProperty("HealthCheckPort")]
    public int HealthCheckPort { get; set; }

    /// <summary>When true, probe 127.0.0.1 (for local XML_POS listeners like port 5505).</summary>
    [JsonProperty("HealthCheckUseLocalHost")]
    public bool HealthCheckUseLocalHost { get; set; } = true;

    /// <summary>InterfaceFamily used in the LinkDescription handshake (default "PO" for XML_POS).</summary>
    [JsonProperty("InterfaceFamily")]
    public string InterfaceFamily { get; set; } = "PO";
}
