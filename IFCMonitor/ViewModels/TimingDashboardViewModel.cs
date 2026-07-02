using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IFCMonitor.Timing.Interfaces;
using IFCMonitor.Timing.Models;

namespace IFCMonitor.ViewModels;

/// <summary>
/// View model for a single property on the timing dashboard.
/// </summary>
public sealed partial class TimingPropertyViewModel : ObservableObject
{
    public TimingPropertyViewModel(PropertyTimingProfile profile)
    {
        Refresh(profile);
    }

    public string PropertyName { get; private set; } = string.Empty;

    [ObservableProperty] private string _learningStatus = string.Empty;
    [ObservableProperty] private string _mode = string.Empty;
    [ObservableProperty] private double _averageStartup;
    [ObservableProperty] private double _predictedStartup;
    [ObservableProperty] private double _confidence;
    [ObservableProperty] private double _averageRecovery;
    [ObservableProperty] private double _fastestRestart;
    [ObservableProperty] private double _slowestRestart;
    [ObservableProperty] private double _averageDialogDelay;
    [ObservableProperty] private double _averageProtocolDelay;
    [ObservableProperty] private string _trend = string.Empty;
    [ObservableProperty] private int _successfulRestarts;
    [ObservableProperty] private int _failedRestarts;

    public void Refresh(PropertyTimingProfile profile)
    {
        PropertyName = profile.PropertyName;
        LearningStatus = profile.GetLearningStatus().ToString();
        Mode = profile.Mode.ToString();
        AverageStartup = profile.AverageStartupSeconds;
        PredictedStartup = profile.CurrentPredictionSeconds;
        Confidence = profile.ConfidenceScore;
        AverageRecovery = profile.AverageRecoverySeconds;
        AverageDialogDelay = profile.AverageDialogDelaySeconds;
        AverageProtocolDelay = profile.AverageProtocolReadySeconds;
        SuccessfulRestarts = profile.SuccessfulRestarts;
        FailedRestarts = profile.FailedRestarts;

        var successful = profile.History.Where(h => h.Succeeded).ToList();
        FastestRestart = successful.Count == 0 ? 0 : successful.Min(h => h.TotalStartupSeconds);
        SlowestRestart = successful.Count == 0 ? 0 : successful.Max(h => h.TotalStartupSeconds);
        Trend = CalculateTrend(successful);
    }

    private static string CalculateTrend(IReadOnlyList<TimingRestartRecord> successful)
    {
        var list = successful.ToList();
        if (list.Count < 3)
        {
            return "Calibrating";
        }

        var recent = list.Skip(list.Count - 3).Average(r => r.TotalStartupSeconds);
        var older = list.Count > 3
            ? list.Take(list.Count - 3).Average(r => r.TotalStartupSeconds)
            : recent;

        if (recent < older * 0.95)
        {
            return "Improving";
        }

        if (recent > older * 1.05)
        {
            return "Slowing";
        }

        return "Stable";
    }
}

/// <summary>
/// Timing dashboard with per-property learning statistics.
/// </summary>
public sealed partial class TimingDashboardViewModel : ObservableObject
{
    private readonly ITimingEngine _timingEngine;

    public TimingDashboardViewModel(ITimingEngine timingEngine)
    {
        _timingEngine = timingEngine;
        Properties = new ObservableCollection<TimingPropertyViewModel>();
        Refresh();

        _timingEngine.ProfilesChanged += (_, _) =>
        {
            System.Windows.Application.Current.Dispatcher.Invoke(Refresh);
        };
    }

    public ObservableCollection<TimingPropertyViewModel> Properties { get; }

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [RelayCommand]
    private void Refresh()
    {
        var existing = Properties.ToDictionary(p => p.PropertyName, StringComparer.OrdinalIgnoreCase);

        foreach (var profile in _timingEngine.Profiles.Values.OrderBy(p => p.PropertyName))
        {
            if (existing.TryGetValue(profile.PropertyName, out var vm))
            {
                vm.Refresh(profile);
                existing.Remove(profile.PropertyName);
            }
            else
            {
                Properties.Add(new TimingPropertyViewModel(profile));
            }
        }

        foreach (var removed in existing.Values)
        {
            Properties.Remove(removed);
        }

        StatusMessage = $"Updated {DateTime.Now:HH:mm:ss}";
    }

    [RelayCommand]
    private async Task ExportJsonAsync(TimingPropertyViewModel? property)
    {
        if (property is null)
        {
            return;
        }

        var path = await _timingEngine.ExportStatisticsAsync(
            property.PropertyName,
            TimingExportFormat.Json).ConfigureAwait(true);

        StatusMessage = $"Exported JSON: {path}";
    }

    [RelayCommand]
    private async Task ExportCsvAsync(TimingPropertyViewModel? property)
    {
        if (property is null)
        {
            return;
        }

        var path = await _timingEngine.ExportStatisticsAsync(
            property.PropertyName,
            TimingExportFormat.Csv).ConfigureAwait(true);

        StatusMessage = $"Exported CSV: {path}";
    }

    [RelayCommand]
    private async Task ResetPropertyAsync(TimingPropertyViewModel? property)
    {
        if (property is null)
        {
            return;
        }

        await _timingEngine.ResetLearningAsync(property.PropertyName).ConfigureAwait(true);
        Refresh();
        StatusMessage = $"Reset learning for {property.PropertyName}";
    }

    [RelayCommand]
    private async Task ResetAllAsync()
    {
        await _timingEngine.ResetAllLearningAsync().ConfigureAwait(true);
        Refresh();
        StatusMessage = "Reset all learning profiles";
    }
}
