namespace IFCMonitor.Models;

/// <summary>
/// Lightweight process descriptor returned by process discovery.
/// </summary>
public sealed record ProcessInfo(int ProcessId, string CommandLine);
