using System.Diagnostics;
using IFCMonitor.Helpers;
using IFCMonitor.Models;
using IFCMonitor.Timing.Models;
using Serilog;

namespace IFCMonitor.Services;

/// <summary>
/// Determines readiness using input idle, main window, responsiveness, and CPU stabilization.
/// </summary>
public sealed class ApplicationReadyService : IApplicationReadyService
{
    private readonly ILogger _logger = Log.ForContext<ApplicationReadyService>();

    public async Task<ApplicationReadyResult> WaitUntilReadyAsync(
        int processId,
        ApplicationReadyOptions options,
        IProgress<MonitorProgressReport>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var startedAt = DateTimeOffset.Now;
        DateTimeOffset? mainWindowDetected = null;
        DateTimeOffset? inputIdleReached = null;
        DateTimeOffset? applicationReady = null;

        Process? process = null;
        TimeSpan? previousCpuTime = null;
        DateTimeOffset? previousSampleAt = null;
        var consecutiveIdleSamples = 0;
        var requiredIdleSamples = Math.Max(1, (int)(options.CpuIdleRequiredSeconds * 1000 / options.CpuSampleIntervalMs));

        try
        {
            process = Process.GetProcessById(processId);
        }
        catch
        {
            return new ApplicationReadyResult
            {
                ProcessStartTime = startedAt,
                FailureReason = "Process not found."
            };
        }

        Report(progress, "Waiting for application ready...");

        while (DateTimeOffset.Now - startedAt < options.Timeout)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (process.HasExited)
            {
                return new ApplicationReadyResult
                {
                    ProcessStartTime = startedAt,
                    MainWindowDetected = mainWindowDetected,
                    InputIdleReached = inputIdleReached,
                    FailureReason = "Process exited before becoming ready."
                };
            }

            if (mainWindowDetected is null && HasVisibleMainWindow(processId))
            {
                mainWindowDetected = DateTimeOffset.Now;
                Report(progress, "Main window detected");
            }

            if (inputIdleReached is null && TryMarkInputIdle(process, ref inputIdleReached))
            {
                Report(progress, "Input idle reached");
            }

            var cpuIdle = IsCpuStable(process, options, ref previousCpuTime, ref previousSampleAt);
            if (cpuIdle)
            {
                consecutiveIdleSamples++;
            }
            else
            {
                consecutiveIdleSamples = 0;
            }

            var windowResponding = mainWindowDetected.HasValue && IsMainWindowResponding(processId);
            if (mainWindowDetected.HasValue &&
                inputIdleReached.HasValue &&
                windowResponding &&
                consecutiveIdleSamples >= requiredIdleSamples)
            {
                applicationReady = DateTimeOffset.Now;
                Report(progress, $"Application ready after {(applicationReady.Value - startedAt).TotalSeconds:0.1}s");

                return new ApplicationReadyResult
                {
                    IsReady = true,
                    ProcessStartTime = startedAt,
                    MainWindowDetected = mainWindowDetected,
                    InputIdleReached = inputIdleReached,
                    ApplicationReady = applicationReady,
                    Elapsed = applicationReady.Value - startedAt
                };
            }

            await Task.Delay(options.CpuSampleIntervalMs, cancellationToken).ConfigureAwait(false);
        }

        return new ApplicationReadyResult
        {
            ProcessStartTime = startedAt,
            MainWindowDetected = mainWindowDetected,
            InputIdleReached = inputIdleReached,
            FailureReason = "Application ready timeout."
        };
    }

    private static bool TryMarkInputIdle(Process process, ref DateTimeOffset? inputIdleReached)
    {
        try
        {
            if (process.WaitForInputIdle(0))
            {
                inputIdleReached = DateTimeOffset.Now;
                return true;
            }
        }
        catch
        {
            // Process may not have a message pump yet.
        }

        return false;
    }

    private static bool IsCpuStable(
        Process process,
        ApplicationReadyOptions options,
        ref TimeSpan? previousCpuTime,
        ref DateTimeOffset? previousSampleAt)
    {
        try
        {
            process.Refresh();
            var now = DateTimeOffset.Now;
            var cpuTime = process.TotalProcessorTime;

            if (!previousCpuTime.HasValue || !previousSampleAt.HasValue)
            {
                previousCpuTime = cpuTime;
                previousSampleAt = now;
                return false;
            }

            var elapsedMs = (now - previousSampleAt.Value).TotalMilliseconds;
            if (elapsedMs <= 0)
            {
                return false;
            }

            var cpuDeltaMs = (cpuTime - previousCpuTime.Value).TotalMilliseconds;
            var cpuPercent = cpuDeltaMs / elapsedMs / Environment.ProcessorCount * 100.0;

            previousCpuTime = cpuTime;
            previousSampleAt = now;

            return cpuPercent <= options.CpuIdleThresholdPercent;
        }
        catch
        {
            return false;
        }
    }

    private static bool HasVisibleMainWindow(int processId)
    {
        return GetTopLevelWindows(processId).Any(NativeMethods.IsWindowVisible);
    }

    private static bool IsMainWindowResponding(int processId)
    {
        foreach (var hwnd in GetTopLevelWindows(processId).Where(NativeMethods.IsWindowVisible))
        {
            if (NativeMethods.IsWindowResponding(hwnd))
            {
                return true;
            }
        }

        return false;
    }

    private static List<IntPtr> GetTopLevelWindows(int processId)
    {
        var windows = new List<IntPtr>();
        var target = (uint)processId;

        NativeMethods.EnumWindows((hwnd, _) =>
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out var windowPid);
            if (windowPid == target)
            {
                windows.Add(hwnd);
            }

            return true;
        }, IntPtr.Zero);

        return windows;
    }

    private static void Report(IProgress<MonitorProgressReport>? progress, string message)
    {
        progress?.Report(new MonitorProgressReport(message, DateTime.Now));
    }
}
