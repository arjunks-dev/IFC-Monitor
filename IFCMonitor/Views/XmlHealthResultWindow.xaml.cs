using System.Windows;
using System.Windows.Threading;
using IFCMonitor.Models;

namespace IFCMonitor.Views;

public partial class XmlHealthResultWindow : Window
{
    private readonly DispatcherTimer _autoCloseTimer = new();

    public XmlHealthResultWindow(PropertyXmlCheckReport report)
    {
        InitializeComponent();

        TitleText.Text = report.PropertyName;
        PortText.Text = report.LocalPort is int port
            ? $"Local XML port: 127.0.0.1:{port}"
            : "Local XML port: auto-detected / not configured";

        AttemptText.Text = $"Attempts: {report.Result.Attempts}";

        var result = report.Result;
        if (result.IsHealthy)
        {
            StatusText.Text = "XML link alive";
            StatusText.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0x4A, 0xDE, 0x80));
        }
        else if (result.Inconclusive)
        {
            StatusText.Text = "XML check inconclusive";
            StatusText.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0xF9, 0xA8, 0x25));
        }
        else
        {
            StatusText.Text = "XML link not alive";
            StatusText.Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0xF8, 0x71, 0x71));
        }

        var snippet = string.IsNullOrWhiteSpace(result.ResponseSnippet)
            ? result.Summary
            : result.ResponseSnippet;
        ResponseText.Text = string.IsNullOrWhiteSpace(snippet) ? "(no response)" : snippet;

        _autoCloseTimer.Tick += (_, _) =>
        {
            _autoCloseTimer.Stop();
            Close();
        };
    }

    public void StartAutoClose(TimeSpan delay)
    {
        AutoCloseText.Text = $"Auto-closing in {delay.TotalSeconds:0} seconds...";
        _autoCloseTimer.Interval = delay;
        _autoCloseTimer.Start();
    }

    private void Close_OnClick(object sender, RoutedEventArgs e)
    {
        _autoCloseTimer.Stop();
        Close();
    }
}
