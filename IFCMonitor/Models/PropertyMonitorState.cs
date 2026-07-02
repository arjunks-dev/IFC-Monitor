namespace IFCMonitor.Models;

/// <summary>
/// Runtime monitoring state for a single property, updated by <see cref="Services.MonitorService"/>.
/// </summary>
public sealed class PropertyMonitorState
{
    public PropertyMonitorState(PropertyConfig config)
    {
        Config = config;
    }

    public PropertyConfig Config { get; }

    public MonitorStatus Status { get; set; } = MonitorStatus.Stopped;

    public int? ProcessId { get; set; }

    public int ConnectionCount { get; set; }

    public DateTime? LastCheck { get; set; }

    public DateTime? LastRestart { get; set; }

    public int RestartCountToday { get; set; }

    public string? LastMessage { get; set; }

    /// <summary>Configured or auto-detected local XML_POS listener port (e.g. 5505).</summary>
    public int? LocalXmlPort { get; set; }

    public ProtocolHealthResult? LastProtocolResult { get; set; }

    public DateTime RestartCountDate { get; set; } = DateTime.Today;

    /// <summary>
    /// Ensures the daily restart counter resets at midnight.
    /// </summary>
    public void ResetRestartCountIfNewDay()
    {
        if (RestartCountDate != DateTime.Today)
        {
            RestartCountToday = 0;
            RestartCountDate = DateTime.Today;
        }
    }

    public void RecordRestart()
    {
        ResetRestartCountIfNewDay();
        LastRestart = DateTime.Now;
        RestartCountToday++;
    }
}
