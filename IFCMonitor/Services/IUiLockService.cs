namespace IFCMonitor.Services;

/// <summary>
/// Protects destructive UI actions behind a PIN and auto-locks after user inactivity.
/// </summary>
public interface IUiLockService
{
    bool IsLocked { get; }

    event EventHandler? LockStateChanged;

    bool TryUnlock(string pin);

    void Lock();

    void RegisterActivity();
}
