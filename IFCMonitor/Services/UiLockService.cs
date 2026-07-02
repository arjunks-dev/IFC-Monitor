using System.Windows.Threading;

namespace IFCMonitor.Services;

/// <summary>
/// Starts locked; unlocks with PIN <see cref="UnlockPin"/>; re-locks after idle timeout.
/// </summary>
public sealed class UiLockService : IUiLockService
{
    public const string UnlockPin = "1994";
    public static readonly TimeSpan IdleLockTimeout = TimeSpan.FromMinutes(2);

    private readonly DispatcherTimer _idleTimer;
    private bool _isLocked = true;

    public UiLockService()
    {
        _idleTimer = new DispatcherTimer { Interval = IdleLockTimeout };
        _idleTimer.Tick += (_, _) => Lock();
    }

    public bool IsLocked => _isLocked;

    public event EventHandler? LockStateChanged;

    public bool TryUnlock(string pin)
    {
        if (!string.Equals(pin?.Trim(), UnlockPin, StringComparison.Ordinal))
        {
            return false;
        }

        _isLocked = false;
        ResetIdleTimer();
        LockStateChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Lock()
    {
        _idleTimer.Stop();

        if (_isLocked)
        {
            return;
        }

        _isLocked = true;
        LockStateChanged?.Invoke(this, EventArgs.Empty);
    }

    public void RegisterActivity()
    {
        if (_isLocked)
        {
            return;
        }

        ResetIdleTimer();
    }

    private void ResetIdleTimer()
    {
        _idleTimer.Stop();
        _idleTimer.Start();
    }
}
