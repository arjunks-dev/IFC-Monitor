using System.Diagnostics;
using System.Text;
using System.Windows.Automation;
using IFCMonitor.Helpers;
using IFCMonitor.Models;
using Serilog;

namespace IFCMonitor.Services;

/// <summary>
/// Post-launch dialog watcher using UI Automation with Win32 and keyboard fallbacks.
/// </summary>
public sealed class DialogAutomationService : IDialogAutomationService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    private static readonly IReadOnlyList<DialogDefinition> KnownDialogs =
    [
        new DialogDefinition
        {
            TitlePattern = "Error in [IFC8MDI]",
            TitleMatchKind = DialogMatchKind.Contains,
            RequiredText = "SessionId",
            ButtonText = "Yes"
        }
    ];

    private readonly ILoggingService _loggingService;
    private readonly ILogger _logger = Log.ForContext<DialogAutomationService>();

    public DialogAutomationService(ILoggingService loggingService)
    {
        _loggingService = loggingService;
    }

    public async Task<DialogAutomationResult> MonitorAndHandleDialogsAsync(
        int processId,
        string propertyName,
        int timeoutSeconds,
        TimeSpan preClickDelay,
        IProgress<MonitorProgressReport>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (timeoutSeconds < 1)
        {
            timeoutSeconds = 10;
        }

        var startedAt = DateTime.UtcNow;
        var timeout = TimeSpan.FromSeconds(timeoutSeconds);
        Report(progress, $"Monitoring for dialogs (PID {processId}, timeout {timeoutSeconds}s)...");

        while (DateTime.UtcNow - startedAt < timeout)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!IsProcessAlive(processId))
            {
                Report(progress, "Target process exited before dialog monitoring completed.");
                return new DialogAutomationResult
                {
                    FailureReason = "Process exited during dialog monitoring."
                };
            }

            foreach (var hwnd in GetTopLevelWindowsForProcess(processId))
            {
                if (!NativeMethods.IsWindowVisible(hwnd))
                {
                    continue;
                }

                var title = NativeMethods.GetWindowText(hwnd);
                var className = NativeMethods.GetClassName(hwnd);
                var dialogText = CollectDialogText(hwnd);

                foreach (var definition in KnownDialogs)
                {
                    if (!MatchesDefinition(definition, title, className, dialogText))
                    {
                        continue;
                    }

                    var detectedAt = DateTimeOffset.Now;
                    Report(progress, $"Confirmation dialog detected: \"{title}\"");

                    if (preClickDelay > TimeSpan.Zero)
                    {
                        Report(progress, $"Waiting adaptive dialog delay ({preClickDelay.TotalSeconds:0.1}s)...");
                        await Task.Delay(preClickDelay, cancellationToken).ConfigureAwait(false);
                    }

                    _loggingService.Log(
                        propertyName,
                        $"Dialog detected | Title=\"{title}\" | Class=\"{className}\" | Text=\"{Truncate(dialogText, 300)}\"");

                    var handled = TryDismissDialog(hwnd, definition, progress, out var actionTaken);
                    var clickedAt = handled ? DateTimeOffset.Now : (DateTimeOffset?)null;

                    if (handled)
                    {
                        var dismissTime = clickedAt!.Value - detectedAt;
                        Report(progress, $"Clicked {definition.ButtonText} ({actionTaken})");
                        _loggingService.Log(
                            propertyName,
                            $"Dialog dismissed | Action={actionTaken} | TimeToDismiss={dismissTime.TotalSeconds:0.###}s | Text=\"{Truncate(dialogText, 300)}\"");

                        _logger.Information(
                            "Dismissed dialog for {Property} (PID {Pid}) via {Action} in {ElapsedMs}ms",
                            propertyName,
                            processId,
                            actionTaken,
                            dismissTime.TotalMilliseconds);

                        return new DialogAutomationResult
                        {
                            DialogDetected = true,
                            DialogHandled = true,
                            DialogTitle = title,
                            DialogText = dialogText,
                            ActionTaken = actionTaken,
                            TimeToDismiss = dismissTime,
                            DetectedAt = detectedAt,
                            ClickedAt = clickedAt
                        };
                    }

                    Report(progress, "Dialog matched but could not be dismissed yet; retrying...");
                    _loggingService.Log(
                        propertyName,
                        $"Dialog detected but not dismissed | Title=\"{title}\" | Text=\"{Truncate(dialogText, 300)}\"");
                }
            }

            await Task.Delay(PollInterval, cancellationToken).ConfigureAwait(false);
        }

        Report(progress, "Dialog monitoring timed out with no handled dialog.");
        return new DialogAutomationResult
        {
            FailureReason = "No known dialog detected within timeout."
        };
    }

    private bool TryDismissDialog(
        IntPtr dialogHwnd,
        DialogDefinition definition,
        IProgress<MonitorProgressReport>? progress,
        out string actionTaken)
    {
        if (TryDismissWithUiAutomation(dialogHwnd, definition.ButtonText))
        {
            actionTaken = "UI Automation Invoke";
            return true;
        }

        Report(progress, "UI Automation unavailable; trying Win32 button click...");
        if (TryDismissWithWin32(dialogHwnd, definition.ButtonText))
        {
            actionTaken = "Win32 BM_CLICK";
            return true;
        }

        Report(progress, "Win32 click failed; trying keyboard fallback...");
        if (TryDismissWithKeyboard(dialogHwnd, definition.ButtonText))
        {
            actionTaken = "Keyboard fallback";
            return true;
        }

        actionTaken = string.Empty;
        return false;
    }

    private static bool TryDismissWithUiAutomation(IntPtr dialogHwnd, string buttonText)
    {
        try
        {
            var root = AutomationElement.FromHandle(dialogHwnd);
            if (root is null)
            {
                return false;
            }

            var candidates = new[] { buttonText, $"&{buttonText}" };
            foreach (var candidate in candidates)
            {
                var button = root.FindFirst(
                    TreeScope.Descendants,
                    new AndCondition(
                        new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button),
                        new PropertyCondition(AutomationElement.NameProperty, candidate)));

                if (button is null)
                {
                    continue;
                }

                if (button.TryGetCurrentPattern(InvokePattern.Pattern, out var patternObject))
                {
                    ((InvokePattern)patternObject).Invoke();
                    return true;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "UI Automation dismiss failed for HWND {Hwnd}", dialogHwnd);
        }

        return false;
    }

    private static bool TryDismissWithWin32(IntPtr dialogHwnd, string buttonText)
    {
        var candidates = new[] { buttonText, $"&{buttonText}" };
        foreach (var candidate in candidates)
        {
            var buttonHwnd = NativeMethods.FindWindowEx(dialogHwnd, IntPtr.Zero, "Button", candidate);
            if (buttonHwnd == IntPtr.Zero)
            {
                buttonHwnd = FindButtonByText(dialogHwnd, candidate);
            }

            if (buttonHwnd == IntPtr.Zero)
            {
                continue;
            }

            _ = NativeMethods.SendMessage(buttonHwnd, NativeMethods.BmClick, IntPtr.Zero, IntPtr.Zero);
            return true;
        }

        return false;
    }

    private static bool TryDismissWithKeyboard(IntPtr dialogHwnd, string buttonText)
    {
        try
        {
            if (!NativeMethods.SetForegroundWindow(dialogHwnd))
            {
                return false;
            }

            Thread.Sleep(150);

            if (buttonText.Equals("Yes", StringComparison.OrdinalIgnoreCase))
            {
                SendKeyChord(NativeMethods.VkMenu, NativeMethods.VkY);
            }
            else
            {
                SendKeyPress(NativeMethods.VkReturn);
            }

            return true;
        }
        catch (Exception ex)
        {
            Log.Debug(ex, "Keyboard fallback failed for HWND {Hwnd}", dialogHwnd);
            return false;
        }
    }

    private static void SendKeyPress(byte virtualKey)
    {
        NativeMethods.keybd_event(virtualKey, 0, 0, UIntPtr.Zero);
        NativeMethods.keybd_event(virtualKey, 0, NativeMethods.KeyeventfKeyup, UIntPtr.Zero);
    }

    private static void SendKeyChord(byte modifierKey, byte key)
    {
        NativeMethods.keybd_event(modifierKey, 0, 0, UIntPtr.Zero);
        NativeMethods.keybd_event(key, 0, 0, UIntPtr.Zero);
        NativeMethods.keybd_event(key, 0, NativeMethods.KeyeventfKeyup, UIntPtr.Zero);
        NativeMethods.keybd_event(modifierKey, 0, NativeMethods.KeyeventfKeyup, UIntPtr.Zero);
    }

    private static IntPtr FindButtonByText(IntPtr parentHwnd, string buttonText)
    {
        IntPtr found = IntPtr.Zero;

        NativeMethods.EnumChildWindows(parentHwnd, (hwnd, _) =>
        {
            if (!NativeMethods.GetClassName(hwnd).Equals("Button", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            var text = NativeMethods.GetWindowText(hwnd);
            if (text.Equals(buttonText, StringComparison.OrdinalIgnoreCase) ||
                text.Equals($"&{buttonText}", StringComparison.OrdinalIgnoreCase))
            {
                found = hwnd;
                return false;
            }

            return true;
        }, IntPtr.Zero);

        return found;
    }

    private static bool MatchesDefinition(
        DialogDefinition definition,
        string title,
        string className,
        string dialogText)
    {
        return MatchesDialogDefinition(definition, title, className, dialogText);
    }

    internal static bool MatchesDialogDefinition(
        DialogDefinition definition,
        string title,
        string className,
        string dialogText)
    {
        if (!TitleMatches(definition, title))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(definition.WindowClass) &&
            !className.Contains(definition.WindowClass, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(definition.RequiredText) &&
            !dialogText.Contains(definition.RequiredText, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return true;
    }

    private static bool TitleMatches(DialogDefinition definition, string title)
    {
        return definition.TitleMatchKind switch
        {
            DialogMatchKind.Exact => title.Equals(definition.TitlePattern, StringComparison.OrdinalIgnoreCase),
            DialogMatchKind.Contains => title.Contains(definition.TitlePattern, StringComparison.OrdinalIgnoreCase),
            _ => false
        };
    }

    private static string CollectDialogText(IntPtr hwnd)
    {
        var builder = new StringBuilder();
        AppendWindowTextRecursive(hwnd, builder);

        try
        {
            var element = AutomationElement.FromHandle(hwnd);
            if (element is not null)
            {
                AppendAutomationText(element, builder);
            }
        }
        catch
        {
            // UI Automation text is optional enrichment.
        }

        return builder.ToString().Trim();
    }

    private static void AppendWindowTextRecursive(IntPtr hwnd, StringBuilder builder)
    {
        var text = NativeMethods.GetWindowText(hwnd);
        if (!string.IsNullOrWhiteSpace(text))
        {
            builder.AppendLine(text);
        }

        NativeMethods.EnumChildWindows(hwnd, (child, _) =>
        {
            AppendWindowTextRecursive(child, builder);
            return true;
        }, IntPtr.Zero);
    }

    private static void AppendAutomationText(AutomationElement element, StringBuilder builder)
    {
        try
        {
            var name = element.Current.Name;
            if (!string.IsNullOrWhiteSpace(name))
            {
                builder.AppendLine(name);
            }
        }
        catch
        {
            // Ignore stale elements.
        }

        AutomationElementCollection children;
        try
        {
            children = element.FindAll(TreeScope.Children, Condition.TrueCondition);
        }
        catch
        {
            return;
        }

        foreach (AutomationElement child in children)
        {
            AppendAutomationText(child, builder);
        }
    }

    private static List<IntPtr> GetTopLevelWindowsForProcess(int processId)
    {
        var windows = new List<IntPtr>();
        var target = (uint)processId;

        NativeMethods.EnumWindows((hwnd, _) =>
        {
            NativeMethods.GetWindowThreadProcessId(hwnd, out var windowPid);
            if (windowPid == target)
            {
                windows.Add(hwnd);
            }

            return true;
        }, IntPtr.Zero);

        return windows;
    }

    private static bool IsProcessAlive(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch
        {
            return false;
        }
    }

    private static void Report(IProgress<MonitorProgressReport>? progress, string message)
    {
        progress?.Report(new MonitorProgressReport(message, DateTime.Now));
    }

    private static string Truncate(string value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength)
        {
            return value;
        }

        return value[..maxLength] + "...";
    }
}
