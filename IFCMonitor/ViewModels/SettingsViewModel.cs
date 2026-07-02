using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IFCMonitor.Models;
using IFCMonitor.Services;
using Newtonsoft.Json;

namespace IFCMonitor.ViewModels;

/// <summary>
/// View model for editing application and property settings.
/// </summary>
public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly IConfigService _configService;

    public SettingsViewModel(IConfigService configService)
    {
        _configService = configService;
        LoadFromConfig(_configService.Current);
    }

    [ObservableProperty]
    private int _scanIntervalMinutes;

    [ObservableProperty]
    private int _connectionCheckIntervalSeconds;

    [ObservableProperty]
    private int _connectionWaitSeconds;

    [ObservableProperty]
    private int _killWaitSeconds;

    [ObservableProperty]
    private int _retryCount;

    [ObservableProperty]
    private int _dialogMonitorTimeoutSeconds;

    [ObservableProperty]
    private bool _verifyUiHealth;

    [ObservableProperty]
    private int _uiHealthTimeoutSeconds;

    [ObservableProperty]
    private bool _verifyProtocolHealth;

    [ObservableProperty]
    private int _protocolHealthTimeoutMs;

    [ObservableProperty]
    private int _protocolHealthRetryCount;

    [ObservableProperty]
    private int _monitorProtocolWakeAttempts;

    [ObservableProperty]
    private int _propertyScanDelaySeconds;

    public ObservableCollection<PropertyConfig> Properties { get; } = [];

    [ObservableProperty]
    private PropertyConfig? _selectedProperty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [RelayCommand]
    private void AddProperty()
    {
        var property = new PropertyConfig
        {
            Name = "New Property",
            Ip = "127.0.0.1",
            Port = 5001,
            ExpectedConnections = 1,
            ExecutablePath = string.Empty,
            XmlConfigPath = string.Empty,
            HealthCheckUseLocalHost = true,
            InterfaceFamily = "PO"
        };

        Properties.Add(property);
        SelectedProperty = property;
    }

    [RelayCommand]
    private void RemoveProperty()
    {
        if (SelectedProperty is null)
        {
            return;
        }

        Properties.Remove(SelectedProperty);
        SelectedProperty = Properties.FirstOrDefault();
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        try
        {
            var current = _configService.Current;
            var settings = new AppSettings
            {
                ScanIntervalMinutes = ScanIntervalMinutes,
                ConnectionCheckIntervalSeconds = ConnectionCheckIntervalSeconds,
                ConnectionWaitSeconds = ConnectionWaitSeconds,
                KillWaitSeconds = KillWaitSeconds,
                RetryCount = RetryCount,
                DialogMonitorTimeoutSeconds = DialogMonitorTimeoutSeconds,
                CpuSampleIntervalMs = current.CpuSampleIntervalMs,
                CpuIdleThresholdPercent = current.CpuIdleThresholdPercent,
                CpuIdleRequiredSeconds = current.CpuIdleRequiredSeconds,
                VerifyUiHealth = VerifyUiHealth,
                UiHealthTimeoutSeconds = UiHealthTimeoutSeconds,
                UiHealthCheckIntervalSeconds = current.UiHealthCheckIntervalSeconds,
                VerifyProtocolHealth = VerifyProtocolHealth,
                ProtocolHealthTimeoutMs = ProtocolHealthTimeoutMs,
                ProtocolHealthRetryCount = ProtocolHealthRetryCount,
                ProtocolHealthRetryDelayMs = current.ProtocolHealthRetryDelayMs,
                MonitorProtocolWakeAttempts = MonitorProtocolWakeAttempts,
                PropertyScanDelaySeconds = PropertyScanDelaySeconds,
                Properties = Properties.ToList()
            };

            await _configService.SaveAsync(settings).ConfigureAwait(true);
            StatusMessage = $"Saved to {_configService.ConfigFilePath}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Save failed: {ex.Message}";
        }
    }

    [RelayCommand]
    private async Task ReloadAsync()
    {
        try
        {
            var settings = await _configService.LoadAsync().ConfigureAwait(true);
            LoadFromConfig(settings);
            StatusMessage = "Reloaded from disk";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Reload failed: {ex.Message}";
        }
    }

    private void LoadFromConfig(AppSettings settings)
    {
        ScanIntervalMinutes = settings.ScanIntervalMinutes;
        ConnectionCheckIntervalSeconds = settings.ConnectionCheckIntervalSeconds;
        ConnectionWaitSeconds = settings.ConnectionWaitSeconds;
        KillWaitSeconds = settings.KillWaitSeconds;
        RetryCount = settings.RetryCount;
        DialogMonitorTimeoutSeconds = settings.DialogMonitorTimeoutSeconds;
        VerifyUiHealth = settings.VerifyUiHealth;
        UiHealthTimeoutSeconds = settings.UiHealthTimeoutSeconds;
        VerifyProtocolHealth = settings.VerifyProtocolHealth;
        ProtocolHealthTimeoutMs = settings.ProtocolHealthTimeoutMs;
        ProtocolHealthRetryCount = settings.ProtocolHealthRetryCount;
        MonitorProtocolWakeAttempts = settings.MonitorProtocolWakeAttempts;
        PropertyScanDelaySeconds = settings.PropertyScanDelaySeconds;

        Properties.Clear();
        foreach (var property in settings.Properties)
        {
            Properties.Add(CloneProperty(property));
        }

        SelectedProperty = Properties.FirstOrDefault();
        StatusMessage = string.Empty;
    }

    private static PropertyConfig CloneProperty(PropertyConfig source)
    {
        var json = JsonConvert.SerializeObject(source);
        return JsonConvert.DeserializeObject<PropertyConfig>(json) ?? new PropertyConfig();
    }
}
