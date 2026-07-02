using System.Windows;
using System.Windows.Input;
using IFCMonitor.Services;

namespace IFCMonitor.Views;

public partial class PinUnlockWindow : Window
{
    public PinUnlockWindow()
    {
        InitializeComponent();
        Loaded += (_, _) =>
        {
            PinBox.Focus();
            PinBox.Password = string.Empty;
        };
    }

    public bool Unlocked { get; private set; }

    private void Unlock_OnClick(object sender, RoutedEventArgs e) => AttemptUnlock();

    private void Cancel_OnClick(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void PinBox_OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            AttemptUnlock();
        }
    }

    private void AttemptUnlock()
    {
        if (string.Equals(PinBox.Password.Trim(), UiLockService.UnlockPin, StringComparison.Ordinal))
        {
            Unlocked = true;
            DialogResult = true;
            Close();
            return;
        }

        ErrorText.Text = "Incorrect PIN";
        ErrorText.Visibility = Visibility.Visible;
        PinBox.SelectAll();
        PinBox.Focus();
    }
}
