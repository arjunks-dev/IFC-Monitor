using IFCMonitor.Timing.Interfaces;
using IFCMonitor.Timing.Models;
using IFCMonitor.Timing.Services;
using IFCMonitor.Timing.Statistics;

namespace IFCMonitor.Timing.Tests;

public class TimingEngineTests
{
    [Fact]
    public async Task RecordSuccessfulRestart_UpdatesPredictionAndPersists()
    {
        var repository = new InMemoryTimingRepository();
        var engine = new TimingEngine(repository, new PredictionCalculator());
        await engine.InitializeAsync(["Olhuveli"]);

        var record = CreateSuccessfulRecord(12.0);
        await engine.RecordSuccessfulRestartAsync("Olhuveli", record);

        var profile = engine.GetProfile("Olhuveli");
        Assert.Equal(1, profile.SuccessfulRestarts);
        Assert.True(profile.CurrentPredictionSeconds > 0);
        Assert.True(repository.SaveCount > 0);
    }

    [Fact]
    public async Task RecordFailedRestart_IncreasesSafetyMargin()
    {
        var repository = new InMemoryTimingRepository();
        var engine = new TimingEngine(repository, new PredictionCalculator());
        await engine.InitializeAsync(["Vilureef"]);

        await engine.RecordFailedRestartAsync("Vilureef");

        var profile = engine.GetProfile("Vilureef");
        Assert.Equal(1, profile.FailedRestarts);
        Assert.True(profile.CurrentSafetyMarginSeconds > TimingConstants.InitialSafetyMarginSeconds);
    }

    [Fact]
    public async Task CalibrationMode_SwitchesToAdaptiveAfterFiveSuccesses()
    {
        var repository = new InMemoryTimingRepository();
        var engine = new TimingEngine(repository, new PredictionCalculator());
        await engine.InitializeAsync(["Test"]);

        for (var i = 0; i < 5; i++)
        {
            await engine.RecordSuccessfulRestartAsync("Test", CreateSuccessfulRecord(10 + i));
        }

        Assert.Equal(LearningMode.Adaptive, engine.GetProfile("Test").Mode);
    }

    private static TimingRestartRecord CreateSuccessfulRecord(double startupSeconds)
    {
        var start = DateTimeOffset.Now;
        return new TimingRestartRecord
        {
            ProcessStartTime = start,
            ApplicationReady = start.AddSeconds(startupSeconds * 0.5),
            DialogDetected = start.AddSeconds(startupSeconds * 0.6),
            DialogClicked = start.AddSeconds(startupSeconds * 0.65),
            TcpConnected = start.AddSeconds(startupSeconds * 0.8),
            ExpectedConnectionsReached = start.AddSeconds(startupSeconds),
            RestartCompleted = start.AddSeconds(startupSeconds),
            Succeeded = true
        };
    }

    private sealed class InMemoryTimingRepository : ITimingRepository
    {
        private TimingProfilesDocument _document = new();
        public int SaveCount { get; private set; }

        public Task<TimingProfilesDocument> LoadAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(_document);

        public Task SaveAsync(TimingProfilesDocument document, CancellationToken cancellationToken = default)
        {
            _document = document;
            SaveCount++;
            return Task.CompletedTask;
        }
    }
}
