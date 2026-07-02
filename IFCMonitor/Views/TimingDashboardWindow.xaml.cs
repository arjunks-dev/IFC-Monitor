using System.Windows;
using IFCMonitor.Timing.Interfaces;
using IFCMonitor.ViewModels;

namespace IFCMonitor.Views;

/// <summary>
/// Dashboard for adaptive timing learning statistics.
/// </summary>
public partial class TimingDashboardWindow : Window
{
    public TimingDashboardWindow(ITimingEngine timingEngine)
    {
        InitializeComponent();
        DataContext = new TimingDashboardViewModel(timingEngine);
    }
}
