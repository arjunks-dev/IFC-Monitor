using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using IFCMonitor.Models;
using IFCMonitor.Services;

namespace IFCMonitor.ViewModels;

/// <summary>
/// Live step-by-step view model for the test restart diagnostic flow.
/// </summary>
public sealed partial class TestRestartViewModel : ObservableObject
{
    private readonly IMonitorService _monitorService;
    private readonly string _propertyName;
    private CancellationTokenSource? _cts;

    public TestRestartViewModel(string propertyName, IMonitorService monitorService)
    {
        _propertyName = propertyName;
        _monitorService = monitorService;
        Title = $"Test Restart — {propertyName}";
    }

    public string Title { get; }

    public ObservableCollection<string> Steps { get; } = [];

    [ObservableProperty]
    private bool _isRunning;

    [ObservableProperty]
    private bool _isCompleted;

    [ObservableProperty]
    private bool _succeeded;

    [ObservableProperty]
    private string _statusMessage = "Ready to run test restart.";

    public string ResultText => IsCompleted ? (Succeeded ? "Result: Success" : "Result: Failed") : string.Empty;

    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task RunAsync()
    {
        Steps.Clear();
        IsCompleted = false;
        Succeeded = false;
        IsRunning = true;
        StatusMessage = "Running test restart...";

        _cts = new CancellationTokenSource();
        var progress = new Progress<MonitorProgressReport>(report =>
        {
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                Steps.Add($"{report.Timestamp:HH:mm:ss}  {report.Message}");
                StatusMessage = report.Message;
            });
        });

        try
        {
            Succeeded = await _monitorService
                .TestRestartPropertyAsync(_propertyName, progress, _cts.Token)
                .ConfigureAwait(true);

            StatusMessage = Succeeded
                ? "Test restart completed successfully."
                : "Test restart finished without a healthy connection.";
        }
        catch (OperationCanceledException)
        {
            StatusMessage = "Test restart cancelled.";
            Steps.Add($"{DateTime.Now:HH:mm:ss}  Cancelled");
        }
        catch (Exception ex)
        {
            StatusMessage = $"Test restart failed: {ex.Message}";
            Steps.Add($"{DateTime.Now:HH:mm:ss}  ERROR: {ex.Message}");
        }
        finally
        {
            IsRunning = false;
            IsCompleted = true;
            OnPropertyChanged(nameof(ResultText));
            _cts?.Dispose();
            _cts = null;
        }
    }

    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel()
    {
        _cts?.Cancel();
    }

    private bool CanRun() => !IsRunning;

    private bool CanCancel() => IsRunning;

    partial void OnIsRunningChanged(bool value)
    {
        RunCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }
}
