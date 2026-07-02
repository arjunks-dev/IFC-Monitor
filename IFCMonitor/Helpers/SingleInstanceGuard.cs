namespace IFCMonitor.Helpers;

/// <summary>
/// Ensures only one IFC Monitor instance runs per machine session.
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    private readonly Mutex _mutex;
    private readonly bool _ownsMutex;

    private SingleInstanceGuard(Mutex mutex, bool ownsMutex)
    {
        _mutex = mutex;
        _ownsMutex = ownsMutex;
    }

    public static bool TryAcquire(out SingleInstanceGuard? guard)
    {
        var mutex = new Mutex(true, @"Global\IFCMonitor_SingleInstance", out var createdNew);
        guard = new SingleInstanceGuard(mutex, createdNew);

        if (createdNew)
        {
            return true;
        }

        guard.Dispose();
        guard = null;
        return false;
    }

    public void Dispose()
    {
        if (_ownsMutex)
        {
            _mutex.ReleaseMutex();
        }

        _mutex.Dispose();
    }
}
