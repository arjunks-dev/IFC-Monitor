using System.Text;
using IFCMonitor.Helpers;
using IFCMonitor.Models;
using Serilog;

namespace IFCMonitor.Services;

/// <summary>
/// Captures each IFC8 link window and inspects the bottom status-bar strip for
/// green (healthy) versus red (failed) indicator squares — the same
/// Ref# / Link / Comm boxes shown in the IFC8 UI.
/// </summary>
public sealed class UiHealthService : IUiHealthService
{
    public enum ColorClass
    {
        Other,
        Green,
        Red
    }

    // Indicator squares are small; ignore hairline noise and large solid fills.
    private const int MinRunPixels = 5;
    private const int MaxRunPixels = 60;

    // Bottom strip of the window where the status indicators live.
    private const int StripHeightPixels = 34;
    private const int StripRowStep = 2;

    private readonly ILoggingService _loggingService;
    private readonly ILogger _logger = Log.ForContext<UiHealthService>();

    public UiHealthService(ILoggingService loggingService)
    {
        _loggingService = loggingService;
    }

    public Task<UiHealthResult> CheckAsync(
        int processId,
        string propertyName,
        int expectedGreenIndicators,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() => Check(processId, propertyName, expectedGreenIndicators, cancellationToken), cancellationToken);
    }

    private UiHealthResult Check(
        int processId,
        string propertyName,
        int expectedGreenIndicators,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var windows = FindInterfaceWindows(processId);
        var perWindow = new List<UiWindowHealth>();
        var healthyWindowCount = 0;
        const int indicatorsPerLinkWindow = 3;

        foreach (var hwnd in windows)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var title = NativeMethods.GetWindowText(hwnd);
            var (green, red) = InspectWindow(hwnd);
            var windowHealthy = green >= indicatorsPerLinkWindow && red == 0;
            if (windowHealthy)
            {
                healthyWindowCount++;
            }

            perWindow.Add(new UiWindowHealth(title, green, red));
        }

        var totalGreen = perWindow.Sum(w => w.GreenIndicators);
        var totalRed = perWindow.Sum(w => w.RedIndicators);
        var requiredWindows = expectedGreenIndicators > 0
            ? (int)Math.Ceiling(expectedGreenIndicators / (double)indicatorsPerLinkWindow)
            : 1;

        var inconclusive = windows.Count == 0 || (totalGreen == 0 && totalRed == 0);

        bool isHealthy;
        if (inconclusive)
        {
            isHealthy = false;
        }
        else
        {
            // Each link window must have 3 green / 0 red; parent MDI frames are excluded.
            isHealthy = healthyWindowCount >= requiredWindows &&
                        perWindow.All(w => w.RedIndicators == 0);
        }

        var summary = inconclusive
            ? $"UI health inconclusive (link windows={windows.Count}, no colored indicators detected)"
            : $"UI link windows healthy={healthyWindowCount}/{requiredWindows} " +
              $"(green={totalGreen} red={totalRed} across {windows.Count} link window(s))";

        _logger.Debug("[{Property}] {Summary}", propertyName, summary);

        return new UiHealthResult
        {
            IsHealthy = isHealthy,
            Inconclusive = inconclusive,
            GreenIndicators = totalGreen,
            RedIndicators = totalRed,
            WindowCount = windows.Count,
            Windows = perWindow,
            Summary = summary
        };
    }

    /// <summary>
    /// Finds visible IFC8 link child windows only (titles contain "TCP:"),
    /// excluding the parent MDI frame and modal dialogs.
    /// </summary>
    private static List<IntPtr> FindInterfaceWindows(int processId)
    {
        var results = new List<IntPtr>();
        var target = (uint)processId;
        var visited = new HashSet<IntPtr>();

        void Consider(IntPtr hwnd)
        {
            if (!visited.Add(hwnd) || !NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd))
            {
                return;
            }

            var className = NativeMethods.GetClassName(hwnd);
            if (className is "#32770" or "ConsoleWindowClass")
            {
                return;
            }

            if (!NativeMethods.GetWindowRect(hwnd, out var rect) || rect.Width < 200 || rect.Height < 120)
            {
                return;
            }

            var title = NativeMethods.GetWindowText(hwnd);
            // Only actual link panes — not the parent MDI shell.
            if (title.Contains("TCP:", StringComparison.OrdinalIgnoreCase))
            {
                results.Add(hwnd);
            }
        }

        NativeMethods.EnumWindows((hwnd, _) =>
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid != target)
            {
                return true;
            }

            Consider(hwnd);

            NativeMethods.EnumChildWindows(hwnd, (child, _) =>
            {
                Consider(child);
                return true;
            }, IntPtr.Zero);

            return true;
        }, IntPtr.Zero);

        return results;
    }

    private (int Green, int Red) InspectWindow(IntPtr hwnd)
    {
        if (!NativeMethods.GetWindowRect(hwnd, out var rect))
        {
            return (0, 0);
        }

        var width = rect.Width;
        var height = rect.Height;
        if (width <= 0 || height <= 0)
        {
            return (0, 0);
        }

        var screenDc = NativeMethods.GetWindowDC(hwnd);
        if (screenDc == IntPtr.Zero)
        {
            return (0, 0);
        }

        var memDc = NativeMethods.CreateCompatibleDC(screenDc);
        var bitmap = NativeMethods.CreateCompatibleBitmap(screenDc, width, height);
        var previous = NativeMethods.SelectObject(memDc, bitmap);

        try
        {
            if (!NativeMethods.PrintWindow(hwnd, memDc, NativeMethods.PwRenderFullContent))
            {
                return (0, 0);
            }

            var maxGreen = 0;
            var maxRed = 0;
            var startY = Math.Max(0, height - StripHeightPixels);

            for (var y = startY; y < height; y += StripRowStep)
            {
                var row = new ColorClass[width];
                for (var x = 0; x < width; x++)
                {
                    var color = NativeMethods.GetPixel(memDc, x, y);
                    row[x] = color == NativeMethods.ColorRefInvalid
                        ? ColorClass.Other
                        : ClassifyColorRef(color);
                }

                var (green, red) = CountIndicatorRuns(row, MinRunPixels, MaxRunPixels);
                maxGreen = Math.Max(maxGreen, green);
                maxRed = Math.Max(maxRed, red);
            }

            return (maxGreen, maxRed);
        }
        finally
        {
            NativeMethods.SelectObject(memDc, previous);
            NativeMethods.DeleteObject(bitmap);
            NativeMethods.DeleteDC(memDc);
            NativeMethods.ReleaseDC(hwnd, screenDc);
        }
    }

    /// <summary>
    /// Classifies a Win32 COLORREF (0x00BBGGRR) as green, red, or other.
    /// </summary>
    internal static ColorClass ClassifyColorRef(uint colorRef)
    {
        var r = (int)(colorRef & 0xFF);
        var g = (int)((colorRef >> 8) & 0xFF);
        var b = (int)((colorRef >> 16) & 0xFF);
        return Classify(r, g, b);
    }

    internal static ColorClass Classify(int r, int g, int b)
    {
        if (g > 90 && g > r + 40 && g > b + 40)
        {
            return ColorClass.Green;
        }

        if (r > 110 && r > g + 45 && r > b + 45)
        {
            return ColorClass.Red;
        }

        return ColorClass.Other;
    }

    /// <summary>
    /// Counts distinct green and red indicator runs in a scan line, ignoring runs
    /// that are too small (noise/anti-aliasing) or too large (backgrounds).
    /// </summary>
    internal static (int Green, int Red) CountIndicatorRuns(ColorClass[] row, int minRun, int maxRun)
    {
        var green = 0;
        var red = 0;
        var index = 0;

        while (index < row.Length)
        {
            var current = row[index];
            var runLength = 1;
            while (index + runLength < row.Length && row[index + runLength] == current)
            {
                runLength++;
            }

            if (runLength >= minRun && runLength <= maxRun)
            {
                if (current == ColorClass.Green)
                {
                    green++;
                }
                else if (current == ColorClass.Red)
                {
                    red++;
                }
            }

            index += runLength;
        }

        return (green, red);
    }
}
