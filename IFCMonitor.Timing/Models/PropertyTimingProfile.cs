namespace IFCMonitor.Timing.Models;

/// <summary>
/// Per-property learned timing profile with rolling history.
/// </summary>
public sealed class PropertyTimingProfile
{
    public string PropertyName { get; set; } = string.Empty;

    public LearningMode Mode { get; set; } = LearningMode.Calibrating;

    public double AverageStartupSeconds { get; set; }

    public double AverageInputIdleSeconds { get; set; }

    public double AverageDialogDelaySeconds { get; set; } = TimingConstants.DefaultDialogDelaySeconds;

    public double AverageProtocolReadySeconds { get; set; }

    public double AverageHealthyTimeSeconds { get; set; }

    public double AverageRecoverySeconds { get; set; }

    public int SuccessfulRestarts { get; set; }

    public int FailedRestarts { get; set; }

    public int ConsecutiveSuccesses { get; set; }

    public double CurrentPredictionSeconds { get; set; }

    public double ConfidenceScore { get; set; }

    public double CurrentSafetyMarginSeconds { get; set; } = TimingConstants.InitialSafetyMarginSeconds;

    public double EmaApplicationReadySeconds { get; set; }

    public double EmaDialogDelaySeconds { get; set; } = TimingConstants.DefaultDialogDelaySeconds;

    public double EmaProtocolReadySeconds { get; set; }

    public double EmaTcpConnectedSeconds { get; set; }

    public double EmaRecoverySeconds { get; set; }

    public double EmaCooldownSeconds { get; set; } = TimingConstants.DefaultCooldownSeconds;

    public DateTimeOffset LastUpdated { get; set; }

    public List<TimingRestartRecord> History { get; set; } = [];

    public LearningStatus GetLearningStatus()
    {
        if (Mode == LearningMode.Calibrating)
        {
            return LearningStatus.Calibrating;
        }

        if (SuccessfulRestarts < TimingConstants.CalibrationRestartCount)
        {
            return LearningStatus.Learning;
        }

        if (ConfidenceScore >= 85)
        {
            return LearningStatus.HighConfidence;
        }

        if (ConfidenceScore < 40)
        {
            return LearningStatus.LowConfidence;
        }

        if (ConfidenceScore >= 70 && FailedRestarts == 0)
        {
            return LearningStatus.HealthyPrediction;
        }

        return LearningStatus.Stable;
    }
}
