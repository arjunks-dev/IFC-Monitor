using IFCMonitor.Models;
using IFCMonitor.Timing.Interfaces;
using IFCMonitor.Timing.Models;
using Serilog;

namespace IFCMonitor.Services;

/// <summary>
/// Executes restart steps using adaptive delays from <see cref="ITimingEngine"/>.
/// </summary>
public sealed class RestartCoordinator : IRestartCoordinator
{
    private readonly IProcessService _processService;
    private readonly INetworkService _networkService;
    private readonly ILoggingService _loggingService;
    private readonly IDialogAutomationService _dialogAutomationService;
    private readonly IApplicationReadyService _applicationReadyService;
    private readonly IUiHealthService _uiHealthService;
    private readonly IProtocolHealthService _protocolHealthService;
    private readonly ITimingEngine _timingEngine;
    private readonly ILogger _logger = Log.ForContext<RestartCoordinator>();

    public RestartCoordinator(
        IProcessService processService,
        INetworkService networkService,
        ILoggingService loggingService,
        IDialogAutomationService dialogAutomationService,
        IApplicationReadyService applicationReadyService,
        IUiHealthService uiHealthService,
        IProtocolHealthService protocolHealthService,
        ITimingEngine timingEngine)
    {
        _processService = processService;
        _networkService = networkService;
        _loggingService = loggingService;
        _dialogAutomationService = dialogAutomationService;
        _applicationReadyService = applicationReadyService;
        _uiHealthService = uiHealthService;
        _protocolHealthService = protocolHealthService;
        _timingEngine = timingEngine;
    }

    public async Task<RestartExecutionResult> ExecuteRestartAsync(
        PropertyConfig property,
        int? oldPid,
        AppSettings settings,
        int attemptNumber,
        int maxAttempts,
        IProgress<MonitorProgressReport>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var record = new TimingRestartRecord();
        int? newPid = null;

        try
        {
            newPid = await _processService
                .StartProcessAsync(property.ExecutablePath, property.XmlConfigPath, cancellationToken)
                .ConfigureAwait(false);

            record.ProcessStartTime = DateTimeOffset.Now;

            var profile = _timingEngine.GetProfile(property.Name);
            var predictedStartup = profile.CurrentPredictionSeconds;
            var confidence = profile.ConfidenceScore;

            _loggingService.Log(
                property.Name,
                $"Start attempt {attemptNumber}/{maxAttempts} | PredictedStartup={predictedStartup:0.###}s | Confidence={confidence:0}%",
                oldPid: oldPid,
                newPid: newPid,
                retryCount: attemptNumber - 1);

            Report(progress, $"Process started (PID {newPid})");

            var readyTimeout = _timingEngine.GetApplicationReadyDelay(property.Name);
            var readyResult = await _applicationReadyService.WaitUntilReadyAsync(
                newPid.Value,
                new ApplicationReadyOptions
                {
                    Timeout = readyTimeout,
                    CpuSampleIntervalMs = settings.CpuSampleIntervalMs,
                    CpuIdleThresholdPercent = settings.CpuIdleThresholdPercent,
                    CpuIdleRequiredSeconds = settings.CpuIdleRequiredSeconds
                },
                progress,
                cancellationToken).ConfigureAwait(false);

            record.MainWindowDetected = readyResult.MainWindowDetected;
            record.InputIdleReached = readyResult.InputIdleReached;
            record.ApplicationReady = readyResult.ApplicationReady;

            if (!readyResult.IsReady)
            {
                Report(progress, readyResult.FailureReason ?? "Application not ready in time");
            }
            else
            {
                Report(progress, "Application ready");
            }

            var dialogDelay = _timingEngine.GetDialogDelay(property.Name);
            var dialogTimeout = Math.Max(settings.DialogMonitorTimeoutSeconds, (int)Math.Ceiling(readyTimeout.TotalSeconds));

            var dialogResult = await _dialogAutomationService.MonitorAndHandleDialogsAsync(
                newPid.Value,
                property.Name,
                dialogTimeout,
                dialogDelay,
                progress,
                cancellationToken).ConfigureAwait(false);

            if (dialogResult.DialogDetected)
            {
                record.DialogDetected = dialogResult.DetectedAt;
                record.DialogClicked = dialogResult.ClickedAt;
                if (dialogResult.DialogHandled)
                {
                    Report(progress, "Clicked Yes");
                }
            }

            var protocolDelay = _timingEngine.GetProtocolDelay(property.Name);
            Report(progress, $"Waiting protocol delay ({protocolDelay.TotalSeconds:0.1}s)...");
            await Task.Delay(protocolDelay, cancellationToken).ConfigureAwait(false);

            var connectionTimeout = _timingEngine.GetConnectionWaitTimeout(property.Name);
            var checkInterval = TimeSpan.FromSeconds(settings.ConnectionCheckIntervalSeconds);
            var elapsed = TimeSpan.Zero;
            var connectionCount = 0;
            var failureReason = "Connection timeout";

            Report(progress, "Verifying TCP connection");
            while (elapsed < connectionTimeout)
            {
                cancellationToken.ThrowIfCancellationRequested();
                await Task.Delay(checkInterval, cancellationToken).ConfigureAwait(false);
                elapsed += checkInterval;

                connectionCount = await _networkService
                    .CountEstablishedConnectionsAsync(property.Ip, property.Port, cancellationToken)
                    .ConfigureAwait(false);

                Report(progress, $"Connection check: {connectionCount}/{property.ExpectedConnections}");

                if (connectionCount > 0 && record.TcpConnected is null)
                {
                    record.TcpConnected = DateTimeOffset.Now;
                }

                if (connectionCount >= property.ExpectedConnections)
                {
                    record.ExpectedConnectionsReached = DateTimeOffset.Now;
                    Report(progress, "Connection established");

                    var health = await VerifyInterfaceHealthAsync(
                        property, newPid.Value, settings, progress, cancellationToken).ConfigureAwait(false);

                    if (!health.Succeeded)
                    {
                        failureReason = health.FailureReason ?? "Interface health verification failed";
                        Report(progress, failureReason);
                        break;
                    }

                    record.UiHealthy = DateTimeOffset.Now;
                    record.RestartCompleted = record.UiHealthy;

                    var actualStartup = record.TotalStartupSeconds;
                    var predictionError = actualStartup - predictedStartup;
                    var updatedPrediction = _timingEngine.GetProfile(property.Name).CurrentPredictionSeconds;

                    _loggingService.Log(
                        property.Name,
                        $"Connected successfully | ActualStartup={actualStartup:0.###}s | Predicted={predictedStartup:0.###}s | Error={predictionError:0.###}s | Confidence={confidence:0}% | UpdatedPrediction={updatedPrediction:0.###}s | {health.Summary}",
                        oldPid: oldPid,
                        newPid: newPid,
                        retryCount: attemptNumber - 1,
                        elapsedConnectionTime: elapsed);

                    await _timingEngine.RecordSuccessfulRestartAsync(property.Name, record, cancellationToken)
                        .ConfigureAwait(false);

                    return new RestartExecutionResult
                    {
                        Succeeded = true,
                        ProcessId = newPid,
                        ConnectionCount = connectionCount,
                        Record = record
                    };
                }
            }

            record.RestartCompleted = DateTimeOffset.Now;
            await _timingEngine.RecordFailedRestartAsync(property.Name, record, cancellationToken)
                .ConfigureAwait(false);

            // Do not kill a running IFC when TCP is up — a failed pixel/UI check should not
            // destroy an interface that may already be green and serving traffic.
            if (newPid.HasValue && connectionCount < property.ExpectedConnections)
            {
                var cooldown = _timingEngine.GetCooldownDelay(property.Name);
                await _processService
                    .StopProcessesAsync([new ProcessInfo(newPid.Value, string.Empty)], property.Name, cancellationToken)
                    .ConfigureAwait(false);
                await Task.Delay(cooldown, cancellationToken).ConfigureAwait(false);
            }
            else if (newPid.HasValue && connectionCount >= property.ExpectedConnections)
            {
                _loggingService.Log(
                    property.Name,
                    $"Leaving process running (PID {newPid}) despite verification failure — TCP {connectionCount}/{property.ExpectedConnections} established",
                    newPid: newPid,
                    failureReason: failureReason);
            }

            return new RestartExecutionResult
            {
                Succeeded = false,
                ProcessId = newPid,
                ConnectionCount = connectionCount,
                Record = record,
                FailureReason = failureReason
            };
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Restart attempt failed for {Property}", property.Name);
            record.RestartCompleted = DateTimeOffset.Now;
            await _timingEngine.RecordFailedRestartAsync(property.Name, record, cancellationToken)
                .ConfigureAwait(false);

            if (newPid.HasValue)
            {
                try
                {
                    await _processService
                        .StopProcessesAsync([new ProcessInfo(newPid.Value, string.Empty)], property.Name, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch
                {
                    // Best effort cleanup.
                }
            }

            return new RestartExecutionResult
            {
                Succeeded = false,
                ProcessId = newPid,
                Record = record,
                FailureReason = ex.Message
            };
        }
    }

    private sealed record HealthVerificationResult(bool Succeeded, string Summary, string? FailureReason);

    /// <summary>
    /// Protocol XML LinkAlive is the primary health signal; UI pixel check is secondary.
    /// A positive XML reply means the interface is up even if the pixel scan disagrees.
    /// </summary>
    private async Task<HealthVerificationResult> VerifyInterfaceHealthAsync(
        PropertyConfig property,
        int processId,
        AppSettings settings,
        IProgress<MonitorProgressReport>? progress,
        CancellationToken cancellationToken)
    {
        if (settings.VerifyProtocolHealth)
        {
            Report(progress, "Verifying interface XML link (LinkAlive)...");
            var protocol = await _protocolHealthService
                .CheckAsync(property, settings, processId, cancellationToken)
                .ConfigureAwait(false);

            if (protocol.IsHealthy)
            {
                _loggingService.Log(property.Name, $"XML link healthy | {protocol.Summary} | {protocol.ResponseSnippet}");
                Report(progress, $"XML link healthy (attempt {protocol.Attempts})");
                return new HealthVerificationResult(true, $"XmlLinkHealthy=yes | {protocol.Summary}", null);
            }

            if (protocol.Inconclusive)
            {
                _loggingService.Log(property.Name, $"XML link check inconclusive, accepting TCP result | {protocol.Summary}");
                Report(progress, "XML link check inconclusive — accepting TCP result");
                return new HealthVerificationResult(true, $"XmlLink=inconclusive | {protocol.Summary}", null);
            }

            _loggingService.Log(
                property.Name,
                $"XML link check failed | {protocol.Summary}",
                failureReason: protocol.FailureReason);
            Report(progress, $"XML link check failed — {protocol.Summary}");

            // When the XML test is the chosen signal, a definitive failure fails the restart.
            if (!settings.VerifyUiHealth)
            {
                return new HealthVerificationResult(
                    false,
                    "XmlLinkHealthy=no",
                    "IFC8 XML link not alive (no LinkStart/LinkAlive from local listener)");
            }
        }

        if (settings.VerifyUiHealth)
        {
            var uiOk = await VerifyUiHealthAsync(property, processId, settings, progress, cancellationToken)
                .ConfigureAwait(false);

            if (uiOk)
            {
                return new HealthVerificationResult(true, "UIHealthy=yes", null);
            }

            return new HealthVerificationResult(
                false,
                "UIHealthy=no",
                "Interface UI not healthy (status indicators not green)");
        }

        return new HealthVerificationResult(true, "HealthChecks=disabled", null);
    }

    /// <summary>
    /// Polls on-screen status indicators as a secondary check when XML probe is inconclusive.
    /// </summary>
    private async Task<bool> VerifyUiHealthAsync(
        PropertyConfig property,
        int processId,
        AppSettings settings,
        IProgress<MonitorProgressReport>? progress,
        CancellationToken cancellationToken)
    {
        if (!settings.VerifyUiHealth)
        {
            return true;
        }

        Report(progress, "Verifying interface UI (status indicators)...");

        var timeout = TimeSpan.FromSeconds(Math.Max(1, settings.UiHealthTimeoutSeconds));
        var interval = TimeSpan.FromSeconds(Math.Max(1, settings.UiHealthCheckIntervalSeconds));
        var deadline = DateTimeOffset.Now + timeout;

        UiHealthResult? last = null;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            last = await _uiHealthService
                .CheckAsync(processId, property.Name, property.ExpectedGreenIndicators, cancellationToken)
                .ConfigureAwait(false);

            if (last.IsHealthy)
            {
                _loggingService.Log(property.Name, $"Interface UI healthy | {last.Summary}");
                Report(progress, $"Interface UI healthy ({last.GreenIndicators} green)");
                return true;
            }

            // Keep polling until timeout — a single red pixel read can be a false positive
            // from anti-aliasing or a partially painted status bar.
            if (DateTimeOffset.Now >= deadline)
            {
                break;
            }

            await Task.Delay(interval, cancellationToken).ConfigureAwait(false);
        }

        if (last is { Inconclusive: true })
        {
            // Windows minimized/off-session (common on a headless server): trust the TCP
            // result rather than produce a false negative from an uncapturable window.
            _loggingService.Log(property.Name, $"Interface UI check inconclusive, accepting TCP result | {last.Summary}");
            Report(progress, "Interface UI check inconclusive — accepting TCP result");
            return true;
        }

        _loggingService.Log(
            property.Name,
            $"Interface UI not healthy within {timeout.TotalSeconds:0}s | {last?.Summary}",
            failureReason: "UI indicators not green");
        Report(progress, $"Interface UI not healthy | {last?.Summary}");
        return false;
    }

    private static void Report(IProgress<MonitorProgressReport>? progress, string message)
    {
        progress?.Report(new MonitorProgressReport(message, DateTime.Now));
    }
}
