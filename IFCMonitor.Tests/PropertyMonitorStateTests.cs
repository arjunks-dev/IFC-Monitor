using IFCMonitor.Models;

namespace IFCMonitor.Tests;

public class PropertyMonitorStateTests
{
    [Fact]
    public void RecordRestart_IncrementsDailyCounter()
    {
        var state = new PropertyMonitorState(new PropertyConfig { Name = "Test" });
        state.RecordRestart();
        state.RecordRestart();

        Assert.Equal(2, state.RestartCountToday);
        Assert.NotNull(state.LastRestart);
    }

    [Fact]
    public void ResetRestartCountIfNewDay_ClearsCounter()
    {
        var state = new PropertyMonitorState(new PropertyConfig { Name = "Test" })
        {
            RestartCountToday = 3,
            RestartCountDate = DateTime.Today.AddDays(-1)
        };

        state.ResetRestartCountIfNewDay();

        Assert.Equal(0, state.RestartCountToday);
        Assert.Equal(DateTime.Today, state.RestartCountDate);
    }
}
