using IFCMonitor.Models;
using IFCMonitor.Services;

namespace IFCMonitor.Tests;

public class DialogAutomationServiceTests
{
    [Theory]
    [InlineData("Error in [IFC8MDI]", "Error in [IFC8MDI]", DialogMatchKind.Contains, true)]
    [InlineData("Application Error in [IFC8MDI] - IFC", "Error in [IFC8MDI]", DialogMatchKind.Contains, true)]
    [InlineData("Other Dialog", "Error in [IFC8MDI]", DialogMatchKind.Contains, false)]
    [InlineData("Error in [IFC8MDI]", "Error in [IFC8MDI]", DialogMatchKind.Exact, true)]
    public void TitleMatching_WorksAsExpected(
        string title,
        string pattern,
        DialogMatchKind matchKind,
        bool expected)
    {
        var definition = new DialogDefinition
        {
            TitlePattern = pattern,
            TitleMatchKind = matchKind
        };

        var actual = DialogAutomationService.MatchesDialogDefinition(
            definition,
            title,
            "#32770",
            "SessionId=123");

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void RequiredText_MustBePresent()
    {
        var definition = new DialogDefinition
        {
            TitlePattern = "Error in [IFC8MDI]",
            RequiredText = "SessionId"
        };

        Assert.True(DialogAutomationService.MatchesDialogDefinition(
            definition,
            "Error in [IFC8MDI]",
            "#32770",
            "Existing SessionId conflict"));

        Assert.False(DialogAutomationService.MatchesDialogDefinition(
            definition,
            "Error in [IFC8MDI]",
            "#32770",
            "Unrelated message"));
    }
}
