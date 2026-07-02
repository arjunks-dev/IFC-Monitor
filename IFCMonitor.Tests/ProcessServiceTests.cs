using IFCMonitor.Services;

namespace IFCMonitor.Tests;

public class ProcessServiceTests
{
    [Theory]
    [InlineData(@"C:\IFC\OLH\Ifc8Config_XML.xml", @"D:\Fidelio\IFC8\Ifc8.exe ""C:\IFC\OLH\Ifc8Config_XML.xml""", true)]
    [InlineData(@"D:\Fidelio\IFC8\OLH\Ifc8Config_XML.xml", @"D:\Fidelio\IFC8\Ifc8.exe D:\Fidelio\IFC8\OLH\Ifc8Config_XML.xml", true)]
    [InlineData(@"D:\Fidelio\IFC8\VIL\Ifc8Config_XML.xml", @"D:\Fidelio\IFC8\Ifc8.exe D:\Fidelio\IFC8\OLH\Ifc8Config_XML.xml", false)]
    [InlineData(@"C:\Config.xml", "", false)]
    public void CommandLineContainsConfig_MatchesExpected(string configPath, string commandLine, bool expected)
    {
        var normalized = Path.GetFullPath(configPath);
        var actual = ProcessService.CommandLineContainsConfig(commandLine, normalized);
        Assert.Equal(expected, actual);
    }
}
