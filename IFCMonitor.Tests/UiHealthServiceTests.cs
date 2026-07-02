using IFCMonitor.Services;

namespace IFCMonitor.Tests;

public class UiHealthServiceTests
{
    [Theory]
    [InlineData(0, 200, 0, UiHealthService.ColorClass.Green)]   // bright green
    [InlineData(0, 128, 0, UiHealthService.ColorClass.Green)]   // darker green
    [InlineData(220, 0, 0, UiHealthService.ColorClass.Red)]     // bright red
    [InlineData(200, 200, 200, UiHealthService.ColorClass.Other)] // gray toolbar
    [InlineData(255, 255, 255, UiHealthService.ColorClass.Other)] // white log area
    [InlineData(0, 0, 0, UiHealthService.ColorClass.Other)]     // black text
    public void Classify_ReturnsExpectedClass(int r, int g, int b, UiHealthService.ColorClass expected)
    {
        Assert.Equal(expected, UiHealthService.Classify(r, g, b));
    }

    [Fact]
    public void ClassifyColorRef_DecodesBgrOrder()
    {
        // COLORREF is 0x00BBGGRR: pure green => 0x0000FF00.
        Assert.Equal(UiHealthService.ColorClass.Green, UiHealthService.ClassifyColorRef(0x0000FF00));
        // Pure red => 0x000000FF.
        Assert.Equal(UiHealthService.ColorClass.Red, UiHealthService.ClassifyColorRef(0x000000FF));
    }

    [Fact]
    public void CountIndicatorRuns_CountsThreeGreenBoxes()
    {
        var row = BuildRow(
            (UiHealthService.ColorClass.Other, 20),
            (UiHealthService.ColorClass.Green, 12),
            (UiHealthService.ColorClass.Other, 40),
            (UiHealthService.ColorClass.Green, 12),
            (UiHealthService.ColorClass.Other, 40),
            (UiHealthService.ColorClass.Green, 12),
            (UiHealthService.ColorClass.Other, 20));

        var (green, red) = UiHealthService.CountIndicatorRuns(row, 5, 60);

        Assert.Equal(3, green);
        Assert.Equal(0, red);
    }

    [Fact]
    public void CountIndicatorRuns_DetectsRedIndicator()
    {
        var row = BuildRow(
            (UiHealthService.ColorClass.Other, 20),
            (UiHealthService.ColorClass.Green, 12),
            (UiHealthService.ColorClass.Other, 40),
            (UiHealthService.ColorClass.Red, 12),
            (UiHealthService.ColorClass.Other, 20));

        var (green, red) = UiHealthService.CountIndicatorRuns(row, 5, 60);

        Assert.Equal(1, green);
        Assert.Equal(1, red);
    }

    [Fact]
    public void CountIndicatorRuns_IgnoresNoiseAndLargeFills()
    {
        var row = BuildRow(
            (UiHealthService.ColorClass.Green, 2),    // too small (anti-aliasing)
            (UiHealthService.ColorClass.Other, 10),
            (UiHealthService.ColorClass.Green, 200),  // too large (background fill)
            (UiHealthService.ColorClass.Other, 10),
            (UiHealthService.ColorClass.Green, 12));  // valid indicator

        var (green, red) = UiHealthService.CountIndicatorRuns(row, 5, 60);

        Assert.Equal(1, green);
        Assert.Equal(0, red);
    }

    private static UiHealthService.ColorClass[] BuildRow(params (UiHealthService.ColorClass Class, int Count)[] segments)
    {
        var list = new List<UiHealthService.ColorClass>();
        foreach (var (cls, count) in segments)
        {
            for (var i = 0; i < count; i++)
            {
                list.Add(cls);
            }
        }

        return [.. list];
    }
}
