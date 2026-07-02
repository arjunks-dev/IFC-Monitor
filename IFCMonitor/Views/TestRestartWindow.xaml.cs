using System.Windows;
using IFCMonitor.Services;
using IFCMonitor.ViewModels;

namespace IFCMonitor.Views;

/// <summary>
/// Diagnostic window for step-by-step test restarts.
/// </summary>
public partial class TestRestartWindow : Window
{
    public TestRestartWindow(string propertyName, IMonitorService monitorService)
    {
        InitializeComponent();
        DataContext = new TestRestartViewModel(propertyName, monitorService);
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        Loaded -= OnLoaded;
        if (DataContext is TestRestartViewModel viewModel)
        {
            await viewModel.RunCommand.ExecuteAsync(null);
        }
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
