using Newtonsoft.Json;

namespace IFCMonitor.Models;

/// <summary>
/// Root application configuration loaded from config.json.
/// </summary>
public sealed class AppSettings
{
    [JsonProperty("ScanIntervalMinutes")]
    public int ScanIntervalMinutes { get; set; } = 5;

    [JsonProperty("ConnectionCheckIntervalSeconds")]
    public int ConnectionCheckIntervalSeconds { get; set; } = 5;

    [JsonProperty("ConnectionWaitSeconds")]
    public int ConnectionWaitSeconds { get; set; } = 30;

    [JsonProperty("KillWaitSeconds")]
    public int KillWaitSeconds { get; set; } = 5;

    [JsonProperty("RetryCount")]
    public int RetryCount { get; set; } = 1;

    [JsonProperty("DialogMonitorTimeoutSeconds")]
    public int DialogMonitorTimeoutSeconds { get; set; } = 10;

    [JsonProperty("CpuSampleIntervalMs")]
    public int CpuSampleIntervalMs { get; set; } = 250;

    [JsonProperty("CpuIdleThresholdPercent")]
    public double CpuIdleThresholdPercent { get; set; } = 2.0;

    [JsonProperty("CpuIdleRequiredSeconds")]
    public double CpuIdleRequiredSeconds { get; set; } = 2.0;

    [JsonProperty("VerifyUiHealth")]
    public bool VerifyUiHealth { get; set; }

    [JsonProperty("UiHealthTimeoutSeconds")]
    public int UiHealthTimeoutSeconds { get; set; } = 20;

    [JsonProperty("UiHealthCheckIntervalSeconds")]
    public int UiHealthCheckIntervalSeconds { get; set; } = 2;

    // Primary post-restart health signal: connects to IFC8's OWN local XML listener
    // (auto-detected from the process PID, loopback only) and confirms a LinkStart/
    // LinkAlive handshake. The remote OPERA link is never probed.
    [JsonProperty("VerifyProtocolHealth")]
    public bool VerifyProtocolHealth { get; set; } = true;

    [JsonProperty("ProtocolHealthTimeoutMs")]
    public int ProtocolHealthTimeoutMs { get; set; } = 5000;

    [JsonProperty("ProtocolHealthRetryCount")]
    public int ProtocolHealthRetryCount { get; set; } = 5;

    [JsonProperty("ProtocolHealthRetryDelayMs")]
    public int ProtocolHealthRetryDelayMs { get; set; } = 1000;

    /// <summary>
    /// During the periodic scan, how many XML handshake wake attempts to make before
    /// restarting IFC when the link is not alive (TCP down or XML probe failed).
    /// </summary>
    [JsonProperty("MonitorProtocolWakeAttempts")]
    public int MonitorProtocolWakeAttempts { get; set; } = 3;

    /// <summary>
    /// Seconds to wait between properties during a scan so IFC restarts/checks run one at a time.
    /// </summary>
    [JsonProperty("PropertyScanDelaySeconds")]
    public int PropertyScanDelaySeconds { get; set; } = 15;

    [JsonProperty("Properties")]
    public List<PropertyConfig> Properties { get; set; } = [];
}
