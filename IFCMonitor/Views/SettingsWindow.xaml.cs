using System.Windows;
using IFCMonitor.Services;
using IFCMonitor.ViewModels;

namespace IFCMonitor.Views;

/// <summary>
/// Settings editor dialog.
/// </summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow(IConfigService configService)
    {
        InitializeComponent();
        DataContext = new SettingsViewModel(configService);
    }
}
