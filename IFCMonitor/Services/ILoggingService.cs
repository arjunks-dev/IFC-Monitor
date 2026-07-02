using IFCMonitor.Models;

namespace IFCMonitor.Services;

/// <summary>
/// Writes per-property daily log files with structured monitoring events.
/// </summary>
public interface ILoggingService
{
    void Log(string propertyName, string message);

    void Log(
        string propertyName,
        string message,
        int? oldPid = null,
        int? newPid = null,
        int? retryCount = null,
        TimeSpan? elapsedConnectionTime = null,
        string? failureReason = null);

    string GetLogDirectory(string propertyName);

    string GetLogFilePath(string propertyName, DateTime? date = null);

    IReadOnlyList<string> GetRecentLogLines(string propertyName, int maxLines = 500);
}
