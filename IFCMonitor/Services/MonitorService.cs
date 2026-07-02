using System.Collections.Concurrent;
using IFCMonitor.Models;
using IFCMonitor.Timing.Interfaces;
using Serilog;

namespace IFCMonitor.Services;

/// <summary>
/// Background monitoring loop with non-overlapping scans and per-property health actions.
/// </summary>
public sealed class MonitorService : IMonitorService, IDisposable
{
    private readonly IConfigService _configService;
    private readonly IProcessService _processService;
    private readonly INetworkService _networkService;
    private readonly ILoggingService _loggingService;
    private readonly IRestartCoordinator _restartCoordinator;
    private readonly ITimingEngine _timingEngine;
    private readonly IProtocolHealthService _protocolHealthService;
    private readonly ILogger _logger = Log.ForContext<MonitorService>();
    private readonly SemaphoreSlim _scanLock = new(1, 1);
    private readonly ConcurrentDictionary<string, PropertyMonitorState> _states = new(StringComparer.OrdinalIgnoreCase);

    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;
    private bool _disposed;

    public MonitorService(
        IConfigService configService,
        IProcessService processService,
        INetworkService networkService,
        ILoggingService loggingService,
        IRestartCoordinator restartCoordinator,
        ITimingEngine timingEngine,
        IProtocolHealthService protocolHealthService)
    {
        _configService = configService;
        _processService = processService;
        _networkService = networkService;
        _loggingService = loggingService;
        _restartCoordinator = restartCoordinator;
        _timingEngine = timingEngine;
        _protocolHealthService = protocolHealthService;

        _configService.ConfigurationChanged += OnConfigurationChanged;
        SyncStates(_configService.Current);
    }

    public bool IsScanning { get; private set; }

    public DateTime? LastScanCompleted { get; private set; }

    public DateTime? NextScanScheduled { get; private set; }

    public IReadOnlyDictionary<string, PropertyMonitorState> States => _states;

    public event EventHandler? StatesChanged;

    public event EventHandler<DateTime>? NextScanChanged;

    public event EventHandler<PropertyXmlCheckReport>? PropertyXmlCheckCompleted;

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        if (_loopTask is not null)
        {
            return Task.CompletedTask;
        }

        _loopCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _loopTask = Task.Run(() => MonitorLoopAsync(_loopCts.Token), CancellationToken.None);
        _logger.Information("Monitor background loop started");
        return Task.CompletedTask;
    }

    public async Task StopAsync(CancellationToken cancellationToken = default)
    {
        if (_loopCts is null || _loopTask is null)
        {
            return;
        }

        await _loopCts.CancelAsync().ConfigureAwait(false);

        try
        {
            await _loopTask.ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Expected during shutdown.
        }

        _loopCts.Dispose();
        _loopCts = null;
        _loopTask = null;
        _logger.Information("Monitor background loop stopped");
    }

    public async Task RunScanAsync(CancellationToken cancellationToken = default)
    {
        if (!await _scanLock.WaitAsync(0, cancellationToken).ConfigureAwait(false))
        {
            _logger.Debug("Scan skipped because another scan is already running");
            return;
        }

        try
        {
            IsScanning = true;
            RaiseStatesChanged();

            var settings = _configService.Current;
            SyncStates(settings);

            var propertyList = settings.Properties.ToList();
            for (var index = 0; index < propertyList.Count; index++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                var property = propertyList[index];
                if (!_states.TryGetValue(property.Name, out var state))
                {
                    continue;
                }

                await CheckPropertyAsync(state, settings, cancellationToken).ConfigureAwait(false);

                if (index < propertyList.Count - 1 && settings.PropertyScanDelaySeconds > 0)
                {
                    var delay = TimeSpan.FromSeconds(settings.PropertyScanDelaySeconds);
                    _logger.Debug(
                        "Waiting {DelaySeconds}s before next property scan ({Current}/{Total})",
                        settings.PropertyScanDelaySeconds,
                        index + 1,
                        propertyList.Count);
                    await Task.Delay(delay, cancellationToken).ConfigureAwait(false);
                }
            }

            LastScanCompleted = DateTime.Now;
        }
        finally
        {
            IsScanning = false;
            RaiseStatesChanged();
            _scanLock.Release();
        }
    }

    public async Task RestartPropertyAsync(string propertyName, CancellationToken cancellationToken = default)
    {
        if (!_states.TryGetValue(propertyName, out var state))
        {
            throw new InvalidOperationException($"Unknown property '{propertyName}'.");
        }

        await _scanLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            IsScanning = true;
            RaiseStatesChanged();

            var settings = _configService.Current;
            _loggingService.Log(propertyName, "Manual restart requested");
            await RestartPropertyInternalAsync(state, settings, cancellationToken, isManual: true)
                .ConfigureAwait(false);
        }
        finally
        {
            IsScanning = false;
            RaiseStatesChanged();
            _scanLock.Release();
        }
    }

    public async Task<bool> TestRestartPropertyAsync(
        string propertyName,
        IProgress<MonitorProgressReport> progress,
        CancellationToken cancellationToken = default)
    {
        if (!_states.TryGetValue(propertyName, out var state))
        {
            throw new InvalidOperationException($"Unknown property '{propertyName}'.");
        }

        await _scanLock.WaitAsync(cancellationToken).ConfigureAwait(false);

        try
        {
            IsScanning = true;
            RaiseStatesChanged();

            var settings = _configService.Current;
            var property = state.Config;

            Report(progress, "Test restart initiated");
            _loggingService.Log(propertyName, "Test restart initiated");

            var processes = await _processService
                .FindProcessesByXmlConfigAsync(property.XmlConfigPath, cancellationToken)
                .ConfigureAwait(false);

            var oldPid = processes.FirstOrDefault()?.ProcessId;

            if (processes.Count > 0)
            {
                Report(progress, "Stopping process");
                UpdateState(state, MonitorStatus.Restarting, oldPid, state.ConnectionCount, "Stopping process (test)");
                await _processService.StopProcessesAsync(processes, property.Name, cancellationToken)
                    .ConfigureAwait(false);
                await Task.Delay(_timingEngine.GetCooldownDelay(propertyName), cancellationToken)
                    .ConfigureAwait(false);
                Report(progress, "Process stopped");
            }
            else
            {
                Report(progress, "No running process found");
            }

            state.RecordRestart();
            UpdateState(state, MonitorStatus.Waiting, null, 0, "Starting process (test)");

            var result = await _restartCoordinator.ExecuteRestartAsync(
                property,
                oldPid,
                settings,
                attemptNumber: 1,
                maxAttempts: 1,
                progress,
                cancellationToken).ConfigureAwait(false);

            state.ProcessId = result.ProcessId;
            state.ConnectionCount = result.ConnectionCount;

            UpdateState(
                state,
                result.Succeeded ? MonitorStatus.Healthy : MonitorStatus.Failed,
                result.ProcessId,
                result.ConnectionCount,
                result.Succeeded ? "Test restart successful" : result.FailureReason ?? "Test restart failed");

            if (result.Succeeded)
            {
                Report(progress, "Test restart completed successfully");
            }
            else
            {
                Report(progress, result.FailureReason ?? "Test restart failed");
            }

            return result.Succeeded;
        }
        finally
        {
            IsScanning = false;
            RaiseStatesChanged();
            _scanLock.Release();
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _configService.ConfigurationChanged -= OnConfigurationChanged;
        _loopCts?.Cancel();
        _loopCts?.Dispose();
        _scanLock.Dispose();
    }

    private async Task MonitorLoopAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                var settings = _configService.Current;
                var interval = TimeSpan.FromMinutes(settings.ScanIntervalMinutes);
                NextScanScheduled = DateTime.Now.Add(interval);
                RaiseNextScanChanged(NextScanScheduled.Value);

                await RunScanAsync(cancellationToken).ConfigureAwait(false);

                NextScanScheduled = DateTime.Now.Add(interval);
                RaiseNextScanChanged(NextScanScheduled.Value);

                await Task.Delay(interval, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Unexpected error in monitor loop");
                await Task.Delay(TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private async Task CheckPropertyAsync(
        PropertyMonitorState state,
        AppSettings settings,
        CancellationToken cancellationToken)
    {
        var property = state.Config;
        state.ResetRestartCountIfNewDay();
        state.LastCheck = DateTime.Now;

        _loggingService.Log(property.Name, "Checking property health...");
        UpdateState(state, state.Status, state.ProcessId, message: "Checking...");

        var processes = await _processService
            .FindProcessesByXmlConfigAsync(property.XmlConfigPath, cancellationToken)
            .ConfigureAwait(false);

        if (processes.Count > 1)
        {
            _loggingService.Log(
                property.Name,
                $"Duplicate IFC instances detected ({processes.Count}). Stopping extras.",
                oldPid: processes.First().ProcessId);

            var duplicates = processes.Skip(1).ToList();
            await _processService.StopProcessesAsync(duplicates, property.Name, cancellationToken)
                .ConfigureAwait(false);

            await Task.Delay(_timingEngine.GetCooldownDelay(property.Name), cancellationToken)
                .ConfigureAwait(false);

            processes = await _processService
                .FindProcessesByXmlConfigAsync(property.XmlConfigPath, cancellationToken)
                .ConfigureAwait(false);
        }

        var connectionCount = await _networkService
            .CountEstablishedConnectionsAsync(property.Ip, property.Port, cancellationToken)
            .ConfigureAwait(false);

        state.ConnectionCount = connectionCount;

        if (processes.Count == 0)
        {
            _loggingService.Log(property.Name, "Process not found. Starting...");
            UpdateState(state, MonitorStatus.Waiting, null, connectionCount, "Process missing - starting");

            var success = await StartAndVerifyAsync(state, settings, oldPid: null, cancellationToken)
                .ConfigureAwait(false);

            UpdateState(
                state,
                success ? MonitorStatus.Healthy : MonitorStatus.Failed,
                state.ProcessId,
                connectionCount,
                success ? "Started and connected" : "Failed to establish connections after retries");

            return;
        }

        var process = processes[0];
        state.ProcessId = process.ProcessId;
        UpdateLocalXmlPort(state, process.ProcessId);

        if (connectionCount >= property.ExpectedConnections)
        {
            var xmlSuffix = await VerifyOrWakeXmlLinkAsync(
                property,
                settings,
                process.ProcessId,
                cancellationToken).ConfigureAwait(false);

            if (xmlSuffix is null)
            {
                _loggingService.Log(
                    property.Name,
                    $"XML link wake failed after {settings.MonitorProtocolWakeAttempts} attempt(s). Restarting.",
                    oldPid: process.ProcessId);

                await RestartPropertyInternalAsync(state, settings, cancellationToken, isManual: false)
                    .ConfigureAwait(false);
                return;
            }

            _loggingService.Log(
                property.Name,
                $"Healthy ({connectionCount}/{property.ExpectedConnections}){xmlSuffix}",
                newPid: process.ProcessId);

            UpdateState(
                state,
                MonitorStatus.Healthy,
                process.ProcessId,
                connectionCount,
                $"Healthy ({connectionCount}/{property.ExpectedConnections}){xmlSuffix}");
            return;
        }

        if (settings.VerifyProtocolHealth)
        {
            _loggingService.Log(
                property.Name,
                $"TCP below expected ({connectionCount}/{property.ExpectedConnections}). Attempting XML wake before restart.",
                oldPid: process.ProcessId);

            var woke = await TryXmlWakeAsync(property, settings, process.ProcessId, cancellationToken)
                .ConfigureAwait(false);

            if (woke)
            {
                connectionCount = await _networkService
                    .CountEstablishedConnectionsAsync(property.Ip, property.Port, cancellationToken)
                    .ConfigureAwait(false);

                state.ConnectionCount = connectionCount;

                if (connectionCount >= property.ExpectedConnections)
                {
                    var xmlSuffix = await VerifyOrWakeXmlLinkAsync(
                        property,
                        settings,
                        process.ProcessId,
                        cancellationToken).ConfigureAwait(false);

                    if (xmlSuffix is not null)
                    {
                        _loggingService.Log(
                            property.Name,
                            $"Recovered via XML wake ({connectionCount}/{property.ExpectedConnections}){xmlSuffix}",
                            newPid: process.ProcessId);

                        UpdateState(
                            state,
                            MonitorStatus.Healthy,
                            process.ProcessId,
                            connectionCount,
                            $"Recovered via XML wake ({connectionCount}/{property.ExpectedConnections}){xmlSuffix}");
                        return;
                    }
                }
            }
        }

        _loggingService.Log(
            property.Name,
            $"Connection count below expected ({connectionCount}/{property.ExpectedConnections}). Restarting.",
            oldPid: process.ProcessId);

        await RestartPropertyInternalAsync(state, settings, cancellationToken, isManual: false)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// When protocol health is enabled, confirms the XML link is alive on the local listener.
    /// If not, attempts wake handshakes before reporting failure.
    /// Returns a log suffix on success, or null when wake failed and a restart is needed.
    /// </summary>
    private async Task<string?> VerifyOrWakeXmlLinkAsync(
        PropertyConfig property,
        AppSettings settings,
        int processId,
        CancellationToken cancellationToken)
    {
        if (!settings.VerifyProtocolHealth)
        {
            return string.Empty;
        }

        var quickCheck = await RunXmlCheckAsync(
                property,
                settings,
                processId,
                maxAttempts: 1,
                cancellationToken)
            .ConfigureAwait(false);

        if (quickCheck.IsHealthy)
        {
            return $" | XmlLink=yes ({quickCheck.Summary})";
        }

        if (quickCheck.Inconclusive)
        {
            return " | XmlLink=inconclusive";
        }

        _loggingService.Log(
            property.Name,
            $"XML link not alive ({quickCheck.Summary}). Attempting wake via LinkStart/LinkDescription/LinkAlive...",
            failureReason: quickCheck.FailureReason);

        var wakeResult = await RunXmlCheckAsync(
                property,
                settings,
                processId,
                maxAttempts: Math.Max(1, settings.MonitorProtocolWakeAttempts),
                cancellationToken)
            .ConfigureAwait(false);

        if (wakeResult.IsHealthy || wakeResult.Inconclusive)
        {
            if (wakeResult.IsHealthy)
            {
                _loggingService.Log(property.Name, $"XML link wake succeeded | {wakeResult.Summary}");
            }
            else
            {
                _loggingService.Log(property.Name, $"XML link wake inconclusive, accepting | {wakeResult.Summary}");
            }

            return " | XmlLink=woke";
        }

        _loggingService.Log(
            property.Name,
            $"XML link wake failed after {settings.MonitorProtocolWakeAttempts} attempt(s) | {wakeResult.Summary}",
            failureReason: wakeResult.FailureReason);
        return null;
    }

    private async Task<ProtocolHealthResult> RunXmlCheckAsync(
        PropertyConfig property,
        AppSettings settings,
        int processId,
        int maxAttempts,
        CancellationToken cancellationToken)
    {
        var result = await _protocolHealthService
            .CheckAsync(property, settings, processId, cancellationToken, maxAttemptsOverride: maxAttempts)
            .ConfigureAwait(false);

        if (_states.TryGetValue(property.Name, out var state))
        {
            state.LastProtocolResult = result;
            state.LocalXmlPort ??= ResolveLocalXmlPort(property, processId);
            PublishXmlCheck(state, result);
        }

        return result;
    }

    private void UpdateLocalXmlPort(PropertyMonitorState state, int processId)
    {
        state.LocalXmlPort = ResolveLocalXmlPort(state.Config, processId);
    }

    private int? ResolveLocalXmlPort(PropertyConfig property, int processId)
    {
        if (property.HealthCheckPort > 0)
        {
            return property.HealthCheckPort;
        }

        var ports = _networkService.GetListeningPortsForProcess(processId);
        return ports.Count > 0 ? ports[0] : null;
    }

    private void PublishXmlCheck(PropertyMonitorState state, ProtocolHealthResult result)
    {
        PropertyXmlCheckCompleted?.Invoke(
            this,
            new PropertyXmlCheckReport
            {
                PropertyName = state.Config.Name,
                LocalPort = state.LocalXmlPort,
                Result = result
            });
    }

    private async Task<bool> TryXmlWakeAsync(
        PropertyConfig property,
        AppSettings settings,
        int processId,
        CancellationToken cancellationToken)
    {
        var wakeAttempts = Math.Max(1, settings.MonitorProtocolWakeAttempts);
        var result = await RunXmlCheckAsync(
                property,
                settings,
                processId,
                wakeAttempts,
                cancellationToken)
            .ConfigureAwait(false);

        return result.IsHealthy || result.Inconclusive;
    }

    private async Task RestartPropertyInternalAsync(
        PropertyMonitorState state,
        AppSettings settings,
        CancellationToken cancellationToken,
        bool isManual)
    {
        var property = state.Config;
        var processes = await _processService
            .FindProcessesByXmlConfigAsync(property.XmlConfigPath, cancellationToken)
            .ConfigureAwait(false);

        var oldPid = processes.FirstOrDefault()?.ProcessId;

        UpdateState(state, MonitorStatus.Restarting, oldPid, state.ConnectionCount, "Restarting process");

        if (processes.Count > 0)
        {
            await _processService.StopProcessesAsync(processes, property.Name, cancellationToken)
                .ConfigureAwait(false);
            await Task.Delay(_timingEngine.GetCooldownDelay(property.Name), cancellationToken)
                .ConfigureAwait(false);
        }

        state.RecordRestart();

        UpdateState(state, MonitorStatus.Waiting, null, 0, "Waiting for connections");

        var success = await StartAndVerifyAsync(state, settings, oldPid, cancellationToken)
            .ConfigureAwait(false);

        var connectionCount = await _networkService
            .CountEstablishedConnectionsAsync(property.Ip, property.Port, cancellationToken)
            .ConfigureAwait(false);

        state.ConnectionCount = connectionCount;

        UpdateState(
            state,
            success ? MonitorStatus.Healthy : MonitorStatus.Failed,
            state.ProcessId,
            connectionCount,
            success ? "Recovery successful" : "Failed after retry");
    }

    private async Task<bool> StartAndVerifyAsync(
        PropertyMonitorState state,
        AppSettings settings,
        int? oldPid,
        CancellationToken cancellationToken)
    {
        var property = state.Config;
        var maxAttempts = settings.RetryCount + 1;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = await _restartCoordinator.ExecuteRestartAsync(
                property,
                oldPid,
                settings,
                attempt,
                maxAttempts,
                progress: null,
                cancellationToken).ConfigureAwait(false);

            state.ProcessId = result.ProcessId;
            state.ConnectionCount = result.ConnectionCount;
            RaiseStatesChanged();

            if (result.Succeeded)
            {
                return true;
            }

            if (attempt < maxAttempts)
            {
                _loggingService.Log(
                    property.Name,
                    $"Restart attempt {attempt} failed, retrying",
                    oldPid: oldPid,
                    newPid: result.ProcessId,
                    retryCount: attempt,
                    failureReason: result.FailureReason);
            }
        }

        _loggingService.Log(property.Name, "***** FAILED AFTER RETRY *****", oldPid: oldPid);
        return false;
    }

    private void OnConfigurationChanged(object? sender, AppSettings settings)
    {
        SyncStates(settings);
        RaiseStatesChanged();
    }

    private void SyncStates(AppSettings settings)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var property in settings.Properties)
        {
            names.Add(property.Name);

            _states.AddOrUpdate(
                property.Name,
                _ => new PropertyMonitorState(property),
                (_, existing) =>
                {
                    existing.Config.Name = property.Name;
                    existing.Config.Ip = property.Ip;
                    existing.Config.Port = property.Port;
                    existing.Config.ExpectedConnections = property.ExpectedConnections;
                    existing.Config.ExecutablePath = property.ExecutablePath;
                    existing.Config.XmlConfigPath = property.XmlConfigPath;
                    existing.Config.ExpectedGreenIndicators = property.ExpectedGreenIndicators;
                    existing.Config.HealthCheckHost = property.HealthCheckHost;
                    existing.Config.HealthCheckPort = property.HealthCheckPort;
                    existing.Config.HealthCheckUseLocalHost = property.HealthCheckUseLocalHost;
                    existing.Config.InterfaceFamily = property.InterfaceFamily;
                    return existing;
                });
        }

        foreach (var key in _states.Keys.ToList())
        {
            if (!names.Contains(key))
            {
                _states.TryRemove(key, out _);
            }
        }
    }

    private void UpdateState(
        PropertyMonitorState state,
        MonitorStatus status,
        int? processId,
        int? connectionCount = null,
        string? message = null)
    {
        state.Status = status;
        state.ProcessId = processId;

        if (connectionCount.HasValue)
        {
            state.ConnectionCount = connectionCount.Value;
        }

        if (message is not null)
        {
            state.LastMessage = message;
        }

        RaiseStatesChanged();
    }

    private void RaiseStatesChanged() => StatesChanged?.Invoke(this, EventArgs.Empty);

    private void RaiseNextScanChanged(DateTime nextScan) => NextScanChanged?.Invoke(this, nextScan);

    private static void Report(IProgress<MonitorProgressReport>? progress, string message)
    {
        progress?.Report(new MonitorProgressReport(message, DateTime.Now));
    }
}
