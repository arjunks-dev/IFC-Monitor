namespace IFCMonitor.Services;

/// <summary>
/// Inspects TCP connection health for monitored endpoints.
/// </summary>
public interface INetworkService
{
    int CountEstablishedConnections(string ip, int port);

    Task<int> CountEstablishedConnectionsAsync(
        string ip,
        int port,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Returns the local TCP ports the given process is actively listening on
    /// (e.g. IFC8's XML_POS server port).
    /// </summary>
    IReadOnlyList<int> GetListeningPortsForProcess(int processId);
}
