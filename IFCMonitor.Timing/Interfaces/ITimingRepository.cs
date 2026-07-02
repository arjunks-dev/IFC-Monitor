using IFCMonitor.Timing.Models;

namespace IFCMonitor.Timing.Interfaces;

/// <summary>
/// Persists timing profiles to disk.
/// </summary>
public interface ITimingRepository
{
    Task<TimingProfilesDocument> LoadAsync(CancellationToken cancellationToken = default);

    Task SaveAsync(TimingProfilesDocument document, CancellationToken cancellationToken = default);
}
