using IFCMonitor.Models;
using IFCMonitor.Services;

namespace IFCMonitor.Tests;

public class ProtocolHealthServiceTests
{
    private sealed class FakeNetworkService : INetworkService
    {
        private readonly IReadOnlyList<int> _ports;

        public FakeNetworkService(params int[] ports) => _ports = ports;

        public int CountEstablishedConnections(string ip, int port) => 0;

        public Task<int> CountEstablishedConnectionsAsync(string ip, int port, CancellationToken cancellationToken = default)
            => Task.FromResult(0);

        public IReadOnlyList<int> GetListeningPortsForProcess(int processId) => _ports;
    }

    [Fact]
    public void BuildLinkAlivePayload_UsesYyMmDdAndHhMmSs()
    {
        var now = new DateTimeOffset(2026, 7, 2, 11, 45, 48, TimeSpan.Zero);
        var payload = ProtocolHealthService.BuildLinkAlivePayload(now);

        Assert.Equal("<LinkAlive Date=\"260702\" Time=\"114548\"/>", payload);
    }

    [Fact]
    public void BuildLinkStartPayload_MatchesIfc8Format()
    {
        var now = new DateTimeOffset(2026, 7, 2, 13, 47, 26, TimeSpan.Zero);
        Assert.Equal("<LinkStart Date=\"260702\" Time=\"134726\"/>", ProtocolHealthService.BuildLinkStartPayload(now));
    }

    [Fact]
    public void BuildLinkDescriptionPayload_IncludesInterfaceFamily()
    {
        var now = new DateTimeOffset(2026, 7, 2, 13, 47, 26, TimeSpan.Zero);
        var payload = ProtocolHealthService.BuildLinkDescriptionPayload(now, "PO");

        Assert.Equal("<LinkDescription Date=\"260702\" Time=\"134726\" VerNum=\"1.0\" InterfaceFamily=\"PO\"/>", payload);
    }

    [Fact]
    public void FrameMessage_WrapsWithStxAndEtx()
    {
        var framed = ProtocolHealthService.FrameMessage("<LinkAlive Date=\"260702\" Time=\"114548\"/>");

        Assert.Equal(0x02, framed[0]);
        Assert.Equal(0x03, framed[^1]);
        Assert.Contains("LinkAlive", System.Text.Encoding.ASCII.GetString(framed));
    }

    [Theory]
    [InlineData("<LinkAlive Date=\"260702\" Time=\"114548\"/>", true)]
    [InlineData("<LinkStart Date=\"260702\" Time=\"114549\"/>", true)]
    [InlineData("<LinkPmsConf Date=\"260702\" Time=\"114409\"/>", true)]
    [InlineData("ChangeLinkState:Alive", true)]
    [InlineData("<Answer AnswerStatus=\"OK\"/>", true)]
    [InlineData("<Answer AnswerStatus=\"NG\" ResponseText=\"INVALID\"/>", false)]
    [InlineData("<LinkEnd/>", false)]
    [InlineData("", false)]
    public void IsPositiveResponse_DetectsExpectedPatterns(string response, bool expected)
    {
        Assert.Equal(expected, ProtocolHealthService.IsPositiveResponse(response));
    }

    [Fact]
    public void ResolveProbeTargets_UsesExplicitPortOverride()
    {
        var service = new ProtocolHealthService(new FakeNetworkService(5505));
        var property = new PropertyConfig { Ip = "192.0.2.10", HealthCheckPort = 6000, HealthCheckUseLocalHost = true };

        var targets = service.ResolveProbeTargets(property, processId: 1234);

        Assert.Single(targets);
        Assert.Equal(("127.0.0.1", 6000), targets[0]);
    }

    [Fact]
    public void ResolveProbeTargets_AutoDetectsLocalListenersOnLoopback()
    {
        var service = new ProtocolHealthService(new FakeNetworkService(5505, 5001));
        var property = new PropertyConfig { Ip = "192.0.2.10", Port = 5001 };

        var targets = service.ResolveProbeTargets(property, processId: 1234);

        Assert.Equal(2, targets.Count);
        Assert.All(targets, t => Assert.Equal("127.0.0.1", t.Host));
        Assert.Contains((("127.0.0.1", 5505)), targets);
    }

    [Fact]
    public void ResolveProbeTargets_EmptyWhenNoListenersAndNoOverride()
    {
        var service = new ProtocolHealthService(new FakeNetworkService());
        var property = new PropertyConfig { Ip = "192.0.2.10", Port = 5001 };

        var targets = service.ResolveProbeTargets(property, processId: 1234);

        Assert.Empty(targets);
    }
}
