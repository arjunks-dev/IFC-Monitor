using System.Diagnostics;
using System.IO;
using System.Management;
using System.Text.RegularExpressions;
using IFCMonitor.Models;
using Serilog;

namespace IFCMonitor.Services;

/// <summary>
/// Uses WMI Win32_Process.CommandLine to locate IFC instances by XML config path.
/// </summary>
public sealed class ProcessService : IProcessService
{
    private static readonly Regex ExecutableNameRegex = new(
        @"ifc8\.exe",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly ILogger _logger = Log.ForContext<ProcessService>();

    public Task<IReadOnlyList<ProcessInfo>> FindProcessesByXmlConfigAsync(
        string xmlConfigPath,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() => FindProcessesByXmlConfig(xmlConfigPath, cancellationToken), cancellationToken);
    }

    public Task<int> StartProcessAsync(
        string executablePath,
        string xmlConfigPath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (!File.Exists(executablePath))
        {
            throw new FileNotFoundException($"Executable not found: {executablePath}", executablePath);
        }

        if (!File.Exists(xmlConfigPath))
        {
            throw new FileNotFoundException($"XML configuration not found: {xmlConfigPath}", xmlConfigPath);
        }

        // Mirror the working PowerShell launch exactly:
        //   Start-Process -FilePath Ifc8.exe -ArgumentList <xml> -WorkingDirectory <exeDir>
        // Start-Process uses ShellExecute with a normal (visible) window; IFC8 renders
        // its interface correctly in that context but shows a red/failed UI when launched
        // hidden as a redirected child process. The working directory must be the exe
        // folder so IFC8 can resolve its relative resources/config.
        var workingDirectory = Path.GetDirectoryName(executablePath) ?? AppContext.BaseDirectory;

        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            Arguments = QuoteIfNeeded(xmlConfigPath),
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Normal,
            WorkingDirectory = workingDirectory
        };

        var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Failed to start process '{executablePath}'.");

        _logger.Information(
            "Started process {Executable} with config {Config} in {WorkingDirectory} (PID {Pid})",
            executablePath,
            xmlConfigPath,
            workingDirectory,
            process.Id);

        return Task.FromResult(process.Id);
    }

    public async Task StopProcessesAsync(
        IEnumerable<ProcessInfo> processes,
        string propertyName,
        CancellationToken cancellationToken = default)
    {
        foreach (var processInfo in processes)
        {
            cancellationToken.ThrowIfCancellationRequested();

            try
            {
                using var process = Process.GetProcessById(processInfo.ProcessId);
                _logger.Information(
                    "Stopping process PID {Pid} for property {Property}",
                    processInfo.ProcessId,
                    propertyName);

                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (ArgumentException)
            {
                _logger.Debug("Process PID {Pid} already exited", processInfo.ProcessId);
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Failed to stop process PID {Pid}", processInfo.ProcessId);
            }
        }
    }

    public Task<bool> IsProcessRunningAsync(int processId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            using var process = Process.GetProcessById(processId);
            return Task.FromResult(!process.HasExited);
        }
        catch
        {
            return Task.FromResult(false);
        }
    }

    private IReadOnlyList<ProcessInfo> FindProcessesByXmlConfig(
        string xmlConfigPath,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var normalizedTarget = NormalizePath(xmlConfigPath);
        var results = new List<ProcessInfo>();

        using var searcher = new ManagementObjectSearcher(
            "SELECT ProcessId, CommandLine, Name FROM Win32_Process");

        foreach (var managementObject in searcher.Get().Cast<ManagementObject>())
        {
            cancellationToken.ThrowIfCancellationRequested();

            var processName = managementObject["Name"]?.ToString() ?? string.Empty;
            if (!ExecutableNameRegex.IsMatch(processName))
            {
                continue;
            }

            var commandLine = managementObject["CommandLine"]?.ToString() ?? string.Empty;
            if (!CommandLineContainsConfig(commandLine, normalizedTarget))
            {
                continue;
            }

            var processId = Convert.ToInt32(managementObject["ProcessId"]);
            results.Add(new ProcessInfo(processId, commandLine));
        }

        return results;
    }

    internal static bool CommandLineContainsConfig(string commandLine, string normalizedConfigPath)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            return false;
        }

        foreach (Match match in Regex.Matches(commandLine, @"(""[^""]+""|\S+)"))
        {
            var token = match.Value.Trim('"');
            if (string.Equals(NormalizePath(token), normalizedConfigPath, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return commandLine.Contains(normalizedConfigPath, StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizePath(string path)
    {
        try
        {
            return Path.GetFullPath(path.Trim('"'));
        }
        catch
        {
            return path.Trim('"');
        }
    }

    private static string QuoteIfNeeded(string value)
    {
        return value.Contains(' ') ? $"\"{value}\"" : value;
    }
}
