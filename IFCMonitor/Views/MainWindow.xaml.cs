using System.Windows;
using System.Windows.Input;
using IFCMonitor.ViewModels;

namespace IFCMonitor.Views;

/// <summary>
/// Main dashboard window.
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = _viewModel;
        ScanStatusText.Text = _viewModel.IsScanning ? "Scanning..." : "Idle";
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(MainViewModel.IsScanning))
            {
                ScanStatusText.Text = _viewModel.IsScanning ? "Scanning..." : "Idle";
                ScanStatusText.Foreground = _viewModel.IsScanning
                    ? new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0xF9, 0xA8, 0x25))
                    : (System.Windows.Media.Brush)FindResource("PrimaryTextBrush");
            }
        };

        PreviewMouseMove += OnUserActivity;
        PreviewKeyDown += OnUserActivity;
        PreviewMouseDown += OnUserActivity;

        Loaded += (_, _) =>
        {
            if (_viewModel.IsUiLocked)
            {
                _viewModel.PromptUnlock();
            }
        };

        Closed += (_, _) => _viewModel.Dispose();
    }

    private void OnUserActivity(object sender, InputEventArgs e) => _viewModel.RegisterUserActivity();
}
