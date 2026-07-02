using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IFCMonitor.Services;

namespace IFCMonitor.ViewModels;

/// <summary>
/// View model for the per-property log viewer dialog.
/// </summary>
public sealed partial class LogViewerViewModel : ObservableObject
{
    private readonly ILoggingService _loggingService;
    private readonly string _propertyName;

    public LogViewerViewModel(string propertyName, ILoggingService loggingService)
    {
        _propertyName = propertyName;
        _loggingService = loggingService;
        LogLines = new ObservableCollection<string>();
        Refresh();
    }

    public string Title => $"{_propertyName} — Log";

    public string LogFilePath => _loggingService.GetLogFilePath(_propertyName);

    public ObservableCollection<string> LogLines { get; }

    [RelayCommand]
    private void Refresh()
    {
        LogLines.Clear();
        foreach (var line in _loggingService.GetRecentLogLines(_propertyName))
        {
            LogLines.Add(line);
        }
    }
}
