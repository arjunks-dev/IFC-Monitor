using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IFCMonitor.Models;
using IFCMonitor.Services;
using IFCMonitor.Views;

namespace IFCMonitor.ViewModels;

/// <summary>
/// View model for a single property dashboard card.
/// </summary>
public sealed partial class PropertyCardViewModel : ObservableObject
{
    private readonly IMonitorService _monitorService;
    private readonly ILoggingService _loggingService;
    private readonly IUiLockService _uiLockService;

    public PropertyCardViewModel(
        PropertyMonitorState state,
        IMonitorService monitorService,
        ILoggingService loggingService,
        IUiLockService uiLockService)
    {
        State = state;
        _monitorService = monitorService;
        _loggingService = loggingService;
        _uiLockService = uiLockService;
        RefreshFromState();
        UpdateLockState(_uiLockService.IsLocked);
    }

    public PropertyMonitorState State { get; }

    [ObservableProperty]
    private string _name = string.Empty;

    [ObservableProperty]
    private MonitorStatus _status;

    [ObservableProperty]
    private string? _processIdDisplay;

    [ObservableProperty]
    private int _connectionCount;

    [ObservableProperty]
    private int _expectedConnections;

    [ObservableProperty]
    private string _lastCheckDisplay = "—";

    [ObservableProperty]
    private string _lastRestartDisplay = "—";

    [ObservableProperty]
    private int _restartCountToday;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private string _localXmlPortDisplay = "—";

    [ObservableProperty]
    private bool _restrictedActionsEnabled = true;

    public void RefreshFromState()
    {
        Name = State.Config.Name;
        Status = State.Status;
        ProcessIdDisplay = State.ProcessId?.ToString() ?? "—";
        ConnectionCount = State.ConnectionCount;
        ExpectedConnections = State.Config.ExpectedConnections;
        LastCheckDisplay = State.LastCheck?.ToString("yyyy-MM-dd HH:mm:ss") ?? "—";
        LastRestartDisplay = State.LastRestart?.ToString("yyyy-MM-dd HH:mm:ss") ?? "—";
        RestartCountToday = State.RestartCountToday;
        StatusMessage = State.LastMessage ?? Status.ToString();

        LocalXmlPortDisplay = State.LocalXmlPort is int port
            ? $"127.0.0.1:{port}"
            : State.Config.HealthCheckPort > 0
                ? $"127.0.0.1:{State.Config.HealthCheckPort} (configured)"
                : "auto-detect";
    }

    public void UpdateLockState(bool isLocked)
    {
        RestrictedActionsEnabled = !isLocked;
        TestRestartCommand.NotifyCanExecuteChanged();
        RestartCommand.NotifyCanExecuteChanged();
    }

    private bool CanRunRestrictedActions() => RestrictedActionsEnabled;

    [RelayCommand(CanExecute = nameof(CanRunRestrictedActions))]
    private void TestRestart()
    {
        var window = new TestRestartWindow(Name, _monitorService)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        window.ShowDialog();
    }

    [RelayCommand(CanExecute = nameof(CanRunRestrictedActions))]
    private async Task RestartAsync()
    {
        await _monitorService.RestartPropertyAsync(Name).ConfigureAwait(true);
        RefreshFromState();
    }

    [RelayCommand]
    private void ViewLog()
    {
        var window = new LogViewerWindow(Name, _loggingService)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        window.ShowDialog();
    }
}
