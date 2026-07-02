namespace IFCMonitor.Timing.Models;

/// <summary>
/// Learning phase for a property timing profile.
/// </summary>
public enum LearningMode
{
    Calibrating,
    Adaptive
}

/// <summary>
/// Human-readable learning status for UI display.
/// </summary>
public enum LearningStatus
{
    Learning,
    Calibrating,
    Stable,
    LowConfidence,
    HighConfidence,
    HealthyPrediction
}
