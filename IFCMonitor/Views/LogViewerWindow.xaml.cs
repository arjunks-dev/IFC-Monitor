using System.Windows;
using IFCMonitor.Services;
using IFCMonitor.ViewModels;

namespace IFCMonitor.Views;

/// <summary>
/// Per-property log viewer dialog.
/// </summary>
public partial class LogViewerWindow : Window
{
    public LogViewerWindow(string propertyName, ILoggingService loggingService)
    {
        InitializeComponent();
        DataContext = new LogViewerViewModel(propertyName, loggingService);
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
