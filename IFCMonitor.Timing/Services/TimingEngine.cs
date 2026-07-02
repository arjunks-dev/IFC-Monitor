using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using IFCMonitor.Timing.Interfaces;
using IFCMonitor.Timing.Models;
using IFCMonitor.Timing.Statistics;
using Newtonsoft.Json;

namespace IFCMonitor.Timing.Services;

/// <summary>
/// Learns per-property startup timing and provides adaptive delays.
/// </summary>
public sealed class TimingEngine : ITimingEngine
{
    private readonly ITimingRepository _repository;
    private readonly ITimingPredictor _predictor;
    private readonly ConcurrentDictionary<string, PropertyTimingProfile> _profiles = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _persistLock = new(1, 1);

    public TimingEngine(ITimingRepository repository, ITimingPredictor? predictor = null)
    {
        _repository = repository;
        _predictor = predictor ?? new PredictionCalculator();
    }

    public event EventHandler? ProfilesChanged;

    public IReadOnlyDictionary<string, PropertyTimingProfile> Profiles => _profiles;

    public async Task InitializeAsync(IEnumerable<string> propertyNames, CancellationToken cancellationToken = default)
    {
        var document = await _repository.LoadAsync(cancellationToken).ConfigureAwait(false);

        foreach (var profile in document.Profiles)
        {
            _profiles[profile.PropertyName] = profile;
        }

        foreach (var propertyName in propertyNames)
        {
            _profiles.TryAdd(propertyName, CreateDefaultProfile(propertyName));
        }

        foreach (var profile in _profiles.Values)
        {
            TrimHistory(profile);
            UpdatePrediction(profile.PropertyName);
        }
    }

    public TimeSpan GetCooldownDelay(string propertyName)
    {
        var profile = GetProfile(propertyName);
        var seconds = AdaptiveDelayCalculator.GetDefaultDelay(
            profile.EmaCooldownSeconds,
            TimingConstants.DefaultCooldownSeconds);

        return TimeSpan.FromSeconds(seconds);
    }

    public TimeSpan GetApplicationReadyDelay(string propertyName)
    {
        var profile = GetProfile(propertyName);
        var predicted = AdaptiveDelayCalculator.GetDefaultDelay(
            profile.EmaApplicationReadySeconds,
            TimingConstants.DefaultApplicationReadySeconds);

        return AdaptiveDelayCalculator.WithSafetyMargin(predicted, profile);
    }

    public TimeSpan GetDialogDelay(string propertyName)
    {
        var profile = GetProfile(propertyName);
        var predicted = AdaptiveDelayCalculator.GetDefaultDelay(
            profile.EmaDialogDelaySeconds,
            TimingConstants.DefaultDialogDelaySeconds);

        return TimeSpan.FromSeconds(Math.Max(0.5, predicted));
    }

    public TimeSpan GetProtocolDelay(string propertyName)
    {
        var profile = GetProfile(propertyName);
        var predicted = AdaptiveDelayCalculator.GetDefaultDelay(
            profile.EmaProtocolReadySeconds,
            TimingConstants.DefaultProtocolDelaySeconds);

        return AdaptiveDelayCalculator.WithSafetyMargin(predicted, profile);
    }

    public TimeSpan GetConnectionWaitTimeout(string propertyName)
    {
        var profile = GetProfile(propertyName);
        var predicted = AdaptiveDelayCalculator.GetDefaultDelay(
            profile.EmaRecoverySeconds,
            TimingConstants.DefaultConnectionWaitSeconds);

        return AdaptiveDelayCalculator.WithSafetyMargin(predicted, profile);
    }

    public PropertyTimingProfile GetProfile(string propertyName)
    {
        return _profiles.GetOrAdd(propertyName, CreateDefaultProfile);
    }

    public async Task RecordSuccessfulRestartAsync(
        string propertyName,
        TimingRestartRecord record,
        CancellationToken cancellationToken = default)
    {
        var profile = GetProfile(propertyName);
        record.Succeeded = true;
        record.PredictedStartupSeconds = profile.CurrentPredictionSeconds;
        record.ConfidenceScore = profile.ConfidenceScore;

        profile.History.Add(record);
        TrimHistory(profile);
        AdaptiveDelayCalculator.ApplySuccess(profile);
        UpdatePrediction(propertyName);
        profile.LastUpdated = DateTimeOffset.Now;

        await PersistAsync(cancellationToken).ConfigureAwait(false);
        ProfilesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task RecordFailedRestartAsync(
        string propertyName,
        TimingRestartRecord? record = null,
        CancellationToken cancellationToken = default)
    {
        var profile = GetProfile(propertyName);
        AdaptiveDelayCalculator.ApplyFailure(profile);

        if (record is not null)
        {
            record.Succeeded = false;
            record.PredictedStartupSeconds = profile.CurrentPredictionSeconds;
            record.ConfidenceScore = profile.ConfidenceScore;
            profile.History.Add(record);
            TrimHistory(profile);
        }

        UpdatePrediction(propertyName);
        profile.LastUpdated = DateTimeOffset.Now;

        await PersistAsync(cancellationToken).ConfigureAwait(false);
        ProfilesChanged?.Invoke(this, EventArgs.Empty);
    }

    public void UpdatePrediction(string propertyName)
    {
        var profile = GetProfile(propertyName);
        StartupAnalyzer.UpdateProfile(profile, _predictor);
    }

    public async Task ResetLearningAsync(string propertyName, CancellationToken cancellationToken = default)
    {
        _profiles[propertyName] = CreateDefaultProfile(propertyName);
        await PersistAsync(cancellationToken).ConfigureAwait(false);
        ProfilesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task ResetAllLearningAsync(CancellationToken cancellationToken = default)
    {
        foreach (var key in _profiles.Keys.ToList())
        {
            _profiles[key] = CreateDefaultProfile(key);
        }

        await PersistAsync(cancellationToken).ConfigureAwait(false);
        ProfilesChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task<string> ExportStatisticsAsync(
        string propertyName,
        TimingExportFormat format,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var profile = GetProfile(propertyName);
        var directory = Path.Combine(AppContext.BaseDirectory, "Exports");
        Directory.CreateDirectory(directory);

        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
        var safeName = SanitizeFileName(propertyName);

        if (format == TimingExportFormat.Json)
        {
            var path = Path.Combine(directory, $"{safeName}-timing-{timestamp}.json");
            var json = JsonConvert.SerializeObject(profile, Formatting.Indented);
            await File.WriteAllTextAsync(path, json, cancellationToken).ConfigureAwait(false);
            return path;
        }

        var csvPath = Path.Combine(directory, $"{safeName}-timing-{timestamp}.csv");
        await File.WriteAllTextAsync(csvPath, BuildCsv(profile), cancellationToken).ConfigureAwait(false);
        return csvPath;
    }

    private async Task PersistAsync(CancellationToken cancellationToken)
    {
        await _persistLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var document = new TimingProfilesDocument
            {
                Profiles = _profiles.Values.OrderBy(p => p.PropertyName).ToList()
            };

            await _repository.SaveAsync(document, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _persistLock.Release();
        }
    }

    private static PropertyTimingProfile CreateDefaultProfile(string propertyName)
    {
        return new PropertyTimingProfile
        {
            PropertyName = propertyName,
            Mode = LearningMode.Calibrating,
            CurrentPredictionSeconds = TimingConstants.DefaultApplicationReadySeconds,
            CurrentSafetyMarginSeconds = TimingConstants.InitialSafetyMarginSeconds,
            EmaDialogDelaySeconds = TimingConstants.DefaultDialogDelaySeconds,
            EmaCooldownSeconds = TimingConstants.DefaultCooldownSeconds,
            LastUpdated = DateTimeOffset.Now
        };
    }

    private static void TrimHistory(PropertyTimingProfile profile)
    {
        if (profile.History.Count <= TimingConstants.HistoryCapacity)
        {
            return;
        }

        profile.History = profile.History
            .OrderByDescending(h => h.RestartCompleted ?? h.ProcessStartTime)
            .Take(TimingConstants.HistoryCapacity)
            .OrderBy(h => h.ProcessStartTime)
            .ToList();
    }

    private static string BuildCsv(PropertyTimingProfile profile)
    {
        var builder = new StringBuilder();
        builder.AppendLine("ProcessStart,ApplicationReady,DialogDelay,ProtocolReady,TcpConnected,Recovery,Predicted,PredictionError,Confidence,Succeeded");

        foreach (var record in profile.History)
        {
            builder.AppendLine(string.Join(',',
                record.ProcessStartTime.ToString("O", CultureInfo.InvariantCulture),
                record.ApplicationReadySeconds.ToString("0.###", CultureInfo.InvariantCulture),
                record.DialogDelaySeconds.ToString("0.###", CultureInfo.InvariantCulture),
                record.ProtocolReadySeconds.ToString("0.###", CultureInfo.InvariantCulture),
                record.TcpConnectedSeconds.ToString("0.###", CultureInfo.InvariantCulture),
                record.RecoveryDurationSeconds.ToString("0.###", CultureInfo.InvariantCulture),
                record.PredictedStartupSeconds.ToString("0.###", CultureInfo.InvariantCulture),
                record.PredictionErrorSeconds.ToString("0.###", CultureInfo.InvariantCulture),
                record.ConfidenceScore.ToString("0.###", CultureInfo.InvariantCulture),
                record.Succeeded));
        }

        return builder.ToString();
    }

    private static string SanitizeFileName(string value)
    {
        foreach (var invalid in Path.GetInvalidFileNameChars())
        {
            value = value.Replace(invalid, '_');
        }

        return value;
    }
}
