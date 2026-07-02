namespace IFCMonitor.Models;

/// <summary>
/// Describes a known modal dialog and the automated response to apply.
/// </summary>
public sealed class DialogDefinition
{
    public string TitlePattern { get; init; } = string.Empty;

    public DialogMatchKind TitleMatchKind { get; init; } = DialogMatchKind.Contains;

    public string? WindowClass { get; init; }

    public string? RequiredText { get; init; }

    public string ButtonText { get; init; } = "Yes";
}
