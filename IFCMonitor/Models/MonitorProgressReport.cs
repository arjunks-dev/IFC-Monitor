namespace IFCMonitor.Models;

/// <summary>
/// Live progress update for test restart and diagnostic flows.
/// </summary>
public sealed record MonitorProgressReport(string Message, DateTime Timestamp);
