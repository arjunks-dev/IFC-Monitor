using System.Net;
using System.Net.NetworkInformation;
using IFCMonitor.Helpers;

namespace IFCMonitor.Services;

/// <summary>
/// Counts ESTABLISHED TCP connections to a configured remote endpoint.
/// </summary>
public sealed class NetworkService : INetworkService
{
    public int CountEstablishedConnections(string ip, int port)
    {
        if (!IPAddress.TryParse(ip, out var targetAddress))
        {
            return 0;
        }

        var properties = IPGlobalProperties.GetIPGlobalProperties();
        var connections = properties.GetActiveTcpConnections();

        return connections.Count(connection =>
            connection.State == TcpState.Established &&
            connection.RemoteEndPoint.Port == port &&
            EndpointsMatch(connection.RemoteEndPoint.Address, targetAddress));
    }

    public Task<int> CountEstablishedConnectionsAsync(
        string ip,
        int port,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(CountEstablishedConnections(ip, port));
    }

    public IReadOnlyList<int> GetListeningPortsForProcess(int processId)
    {
        return NativeMethods.GetListeningPortsForProcess(processId);
    }

    private static bool EndpointsMatch(IPAddress remote, IPAddress target)
    {
        if (remote.Equals(target))
        {
            return true;
        }

        if (remote.IsIPv4MappedToIPv6 && target.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            return remote.MapToIPv4().Equals(target);
        }

        if (target.IsIPv4MappedToIPv6 && remote.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)
        {
            return target.MapToIPv4().Equals(remote);
        }

        return false;
    }
}
