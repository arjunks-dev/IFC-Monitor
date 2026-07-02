namespace IFCMonitor.Timing;

/// <summary>
/// Global defaults for the adaptive timing engine.
/// </summary>
public static class TimingConstants
{
    public const int HistoryCapacity = 30;
    public const int CalibrationRestartCount = 5;
    public const double DefaultDialogDelaySeconds = 5.0;
    public const double DefaultCooldownSeconds = 5.0;
    public const double DefaultConnectionWaitSeconds = 30.0;
    public const double DefaultApplicationReadySeconds = 10.0;
    public const double DefaultProtocolDelaySeconds = 3.0;
    public const double MinSafetyMarginSeconds = 1.0;
    public const double MaxSafetyMarginSeconds = 3.0;
    public const double InitialSafetyMarginSeconds = 2.0;
    public const double SafetyMarginIncreaseOnFailureSeconds = 0.5;
    public const double SafetyMarginDecreaseOnSuccessSeconds = 0.1;
    public const int ConsecutiveSuccessesBeforeMarginReduction = 3;
    public const double EmaSmoothingFactor = 0.3;
    public const double OutlierModifiedZThreshold = 3.5;
}
