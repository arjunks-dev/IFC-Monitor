using System.Collections.ObjectModel;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IFCMonitor.Models;
using IFCMonitor.Services;
using IFCMonitor.Timing.Interfaces;
using IFCMonitor.Views;

namespace IFCMonitor.ViewModels;

/// <summary>
/// Main dashboard view model coordinating cards, countdown, monitor actions, and UI lock state.
/// </summary>
public sealed partial class MainViewModel : ObservableObject, IDisposable
{
    private readonly IMonitorService _monitorService;
    private readonly IConfigService _configService;
    private readonly ILoggingService _loggingService;
    private readonly ITimingEngine _timingEngine;
    private readonly IUiLockService _uiLockService;
    private readonly DispatcherTimer _countdownTimer;
    private XmlHealthResultWindow? _xmlResultWindow;
    private bool _disposed;

    public MainViewModel(
        IMonitorService monitorService,
        IConfigService configService,
        ILoggingService loggingService,
        ITimingEngine timingEngine,
        IUiLockService uiLockService)
    {
        _monitorService = monitorService;
        _configService = configService;
        _loggingService = loggingService;
        _timingEngine = timingEngine;
        _uiLockService = uiLockService;

        PropertyCards = new ObservableCollection<PropertyCardViewModel>();
        SyncCards();

        _monitorService.StatesChanged += OnStatesChanged;
        _monitorService.NextScanChanged += OnNextScanChanged;
        _monitorService.PropertyXmlCheckCompleted += OnPropertyXmlCheckCompleted;
        _configService.ConfigurationChanged += OnConfigurationChanged;
        _uiLockService.LockStateChanged += OnLockStateChanged;

        IsUiLocked = _uiLockService.IsLocked;
        LockButtonLabel = IsUiLocked ? "Unlock" : "Lock";

        _countdownTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(1)
        };
        _countdownTimer.Tick += (_, _) => UpdateCountdown();
        _countdownTimer.Start();

        UpdateCountdown();
    }

    public ObservableCollection<PropertyCardViewModel> PropertyCards { get; }

    [ObservableProperty]
    private string _nextScanCountdown = "—";

    [ObservableProperty]
    private string _lastScanDisplay = "—";

    [ObservableProperty]
    private bool _isScanning;

    [ObservableProperty]
    private bool _isUiLocked;

    [ObservableProperty]
    private string _lockButtonLabel = "Unlock";

    [ObservableProperty]
    private string _lockStatusMessage = "UI locked — enter PIN to restart or change settings";

    public void RegisterUserActivity() => _uiLockService.RegisterActivity();

    [RelayCommand]
    private async Task RefreshAsync()
    {
        if (IsUiLocked)
        {
            return;
        }

        await _monitorService.RunScanAsync().ConfigureAwait(true);
        RefreshDashboard();
    }

    [RelayCommand]
    private void OpenTimingDashboard()
    {
        if (IsUiLocked)
        {
            return;
        }

        var window = new TimingDashboardWindow(_timingEngine)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        window.ShowDialog();
    }

    [RelayCommand]
    private void OpenSettings()
    {
        if (IsUiLocked)
        {
            return;
        }

        var window = new SettingsWindow(_configService)
        {
            Owner = System.Windows.Application.Current.MainWindow
        };
        window.ShowDialog();
    }

    [RelayCommand]
    private void ToggleLock()
    {
        if (IsUiLocked)
        {
            PromptUnlock();
            return;
        }

        _uiLockService.Lock();
    }

    public void PromptUnlock()
    {
        var dialog = new PinUnlockWindow
        {
            Owner = System.Windows.Application.Current.MainWindow
        };

        if (dialog.ShowDialog() == true && dialog.Unlocked)
        {
            _uiLockService.TryUnlock(UiLockService.UnlockPin);
        }
    }

    public void RefreshDashboard()
    {
        SyncCards();

        IsScanning = _monitorService.IsScanning;
        LastScanDisplay = _monitorService.LastScanCompleted?.ToString("yyyy-MM-dd HH:mm:ss") ?? "—";
        UpdateCountdown();
        UpdateCardLockState();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _countdownTimer.Stop();
        _monitorService.StatesChanged -= OnStatesChanged;
        _monitorService.NextScanChanged -= OnNextScanChanged;
        _monitorService.PropertyXmlCheckCompleted -= OnPropertyXmlCheckCompleted;
        _configService.ConfigurationChanged -= OnConfigurationChanged;
        _uiLockService.LockStateChanged -= OnLockStateChanged;
        _xmlResultWindow?.Close();
    }

    private void OnStatesChanged(object? sender, EventArgs e)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(RefreshDashboard);
    }

    private void OnNextScanChanged(object? sender, DateTime nextScan)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(UpdateCountdown);
    }

    private void OnConfigurationChanged(object? sender, AppSettings e)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(RefreshDashboard);
    }

    private void OnLockStateChanged(object? sender, EventArgs e)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            IsUiLocked = _uiLockService.IsLocked;
            LockButtonLabel = IsUiLocked ? "Unlock" : "Lock";
            LockStatusMessage = IsUiLocked
                ? "UI locked — only View Log is available"
                : "UI unlocked — auto-locks after 2 minutes of inactivity";
            UpdateCardLockState();
        });
    }

    private void OnPropertyXmlCheckCompleted(object? sender, PropertyXmlCheckReport report)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            _xmlResultWindow?.Close();
            _xmlResultWindow = new XmlHealthResultWindow(report)
            {
                Owner = System.Windows.Application.Current.MainWindow
            };
            _xmlResultWindow.Closed += (_, _) => _xmlResultWindow = null;
            _xmlResultWindow.Show();

            var autoClose = report.Result.IsHealthy
                ? TimeSpan.FromSeconds(2)
                : TimeSpan.FromSeconds(8);
            _xmlResultWindow.StartAutoClose(autoClose);
        });
    }

    private void SyncCards()
    {
        var existing = PropertyCards.ToDictionary(card => card.Name, StringComparer.OrdinalIgnoreCase);

        foreach (var pair in _monitorService.States.OrderBy(p => p.Key))
        {
            if (existing.TryGetValue(pair.Key, out var card))
            {
                card.RefreshFromState();
                existing.Remove(pair.Key);
            }
            else
            {
                PropertyCards.Add(new PropertyCardViewModel(
                    pair.Value,
                    _monitorService,
                    _loggingService,
                    _uiLockService));
            }
        }

        foreach (var removed in existing.Values)
        {
            PropertyCards.Remove(removed);
        }

        UpdateCardLockState();
    }

    private void UpdateCardLockState()
    {
        foreach (var card in PropertyCards)
        {
            card.UpdateLockState(IsUiLocked);
        }
    }

    private void UpdateCountdown()
    {
        IsScanning = _monitorService.IsScanning;
        LastScanDisplay = _monitorService.LastScanCompleted?.ToString("yyyy-MM-dd HH:mm:ss") ?? "—";

        if (_monitorService.NextScanScheduled is null)
        {
            NextScanCountdown = "—";
            return;
        }

        var remaining = _monitorService.NextScanScheduled.Value - DateTime.Now;
        if (remaining < TimeSpan.Zero)
        {
            remaining = TimeSpan.Zero;
        }

        NextScanCountdown = remaining.ToString(@"mm\:ss");
    }
}
