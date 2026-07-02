namespace IFCMonitor.Models;

/// <summary>
/// Health and lifecycle status for a monitored property.
/// </summary>
public enum MonitorStatus
{
    Healthy,
    Waiting,
    Restarting,
    Failed,
    Stopped
}
