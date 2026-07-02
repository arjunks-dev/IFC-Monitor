using System.IO;
using System.Text;
using Serilog;

namespace IFCMonitor.Services;

/// <summary>
/// Writes property-specific daily logs under Logs\{PropertyName}\YYYY-MM-DD.log.
/// </summary>
public sealed class LoggingService : ILoggingService
{
    private readonly string _logsRoot;
    private readonly object _sync = new();
    private readonly ILogger _logger = Serilog.Log.ForContext<LoggingService>();

    public LoggingService()
    {
        _logsRoot = Path.Combine(AppContext.BaseDirectory, "Logs");
        Directory.CreateDirectory(_logsRoot);
    }

    public void Log(string propertyName, string message)
    {
        WriteLine(propertyName, FormatLine(message));
    }

    public void Log(
        string propertyName,
        string message,
        int? oldPid = null,
        int? newPid = null,
        int? retryCount = null,
        TimeSpan? elapsedConnectionTime = null,
        string? failureReason = null)
    {
        var builder = new StringBuilder(message);

        if (oldPid.HasValue)
        {
            builder.Append($" | OldPID={oldPid.Value}");
        }

        if (newPid.HasValue)
        {
            builder.Append($" | NewPID={newPid.Value}");
        }

        if (retryCount.HasValue)
        {
            builder.Append($" | Retry={retryCount.Value}");
        }

        if (elapsedConnectionTime.HasValue)
        {
            builder.Append($" | Elapsed={elapsedConnectionTime.Value.TotalSeconds:0}s");
        }

        if (!string.IsNullOrWhiteSpace(failureReason))
        {
            builder.Append($" | Failure={failureReason}");
        }

        WriteLine(propertyName, FormatLine(builder.ToString()));
    }

    public string GetLogDirectory(string propertyName)
    {
        var safeName = SanitizeName(propertyName);
        var directory = Path.Combine(_logsRoot, safeName);
        Directory.CreateDirectory(directory);
        return directory;
    }

    public string GetLogFilePath(string propertyName, DateTime? date = null)
    {
        var directory = GetLogDirectory(propertyName);
        var fileName = $"{(date ?? DateTime.Today):yyyy-MM-dd}.log";
        return Path.Combine(directory, fileName);
    }

    public IReadOnlyList<string> GetRecentLogLines(string propertyName, int maxLines = 500)
    {
        var path = GetLogFilePath(propertyName);

        if (!File.Exists(path))
        {
            return [];
        }

        lock (_sync)
        {
            var lines = File.ReadAllLines(path);
            if (lines.Length <= maxLines)
            {
                return lines;
            }

            return lines[^maxLines..];
        }
    }

    private void WriteLine(string propertyName, string line)
    {
        var path = GetLogFilePath(propertyName);

        lock (_sync)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.AppendAllText(path, line + Environment.NewLine, Encoding.UTF8);
        }

        _logger.Debug("[{Property}] {Line}", propertyName, line);
    }

    private static string FormatLine(string message)
    {
        return $"{DateTime.Now:yyyy-MM-dd HH:mm:ss}  {message}";
    }

    private static string SanitizeName(string propertyName)
    {
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            propertyName = propertyName.Replace(invalid, '_');
        }

        return propertyName.Trim();
    }
}
