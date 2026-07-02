namespace IFCMonitor.Timing.Models;

/// <summary>
/// Root persistence document for all property timing profiles.
/// </summary>
public sealed class TimingProfilesDocument
{
    public List<PropertyTimingProfile> Profiles { get; set; } = [];
}
