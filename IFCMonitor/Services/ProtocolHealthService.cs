using System.IO;
using System.Net.Sockets;
using System.Text;
using IFCMonitor.Models;
using Serilog;

namespace IFCMonitor.Services;

/// <summary>
/// Verifies IFC8 is genuinely serving XML by connecting to its own LOCAL listener
/// (the XML_POS server port, e.g. <c>TCP=5505:LOCAL</c>) and confirming a
/// LinkStart / LinkAlive handshake. This is the non-destructive equivalent of the
/// green Link:Alive / Comm:Sync indicators shown in the IFC8 UI.
///
/// NOTE: The remote OPERA endpoint (the monitored Ip:Port) is intentionally never
/// probed — that link is a persistent single-client connection and connecting to it
/// would disrupt the live PMS session.
/// </summary>
public sealed class ProtocolHealthService : IProtocolHealthService
{
    private const byte Stx = 0x02;
    private const byte Etx = 0x03;

    private readonly INetworkService _networkService;
    private readonly ILogger _logger = Log.ForContext<ProtocolHealthService>();

    public ProtocolHealthService(INetworkService networkService)
    {
        _networkService = networkService;
    }

    public async Task<ProtocolHealthResult> CheckAsync(
        PropertyConfig property,
        AppSettings settings,
        int? processId,
        CancellationToken cancellationToken = default,
        int? maxAttemptsOverride = null)
    {
        if (!settings.VerifyProtocolHealth)
        {
            return new ProtocolHealthResult { IsHealthy = true, Summary = "Protocol health check disabled" };
        }

        var targets = ResolveProbeTargets(property, processId);
        if (targets.Count == 0)
        {
            return new ProtocolHealthResult
            {
                Inconclusive = true,
                Summary = "No local XML listener port found for the IFC8 process"
            };
        }

        var maxAttempts = Math.Max(1, maxAttemptsOverride ?? settings.ProtocolHealthRetryCount);
        var timeoutMs = Math.Max(500, settings.ProtocolHealthTimeoutMs);
        var retryDelay = TimeSpan.FromMilliseconds(Math.Max(100, settings.ProtocolHealthRetryDelayMs));

        string? lastFailure = null;
        string? lastSnippet = null;

        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var interfaceFamily = string.IsNullOrWhiteSpace(property.InterfaceFamily)
                ? "PO"
                : property.InterfaceFamily.Trim();

            foreach (var (host, port) in targets)
            {
                try
                {
                    var response = await HandshakeAsync(host, port, interfaceFamily, timeoutMs, cancellationToken)
                        .ConfigureAwait(false);
                    lastSnippet = Truncate(response, 200);

                    if (IsPositiveResponse(response))
                    {
                        var summary = $"XML link alive on attempt {attempt}/{maxAttempts} ({host}:{port})";
                        _logger.Debug("[{Property}] {Summary} | {Snippet}", property.Name, summary, lastSnippet);

                        return new ProtocolHealthResult
                        {
                            IsHealthy = true,
                            Attempts = attempt,
                            ResponseSnippet = lastSnippet,
                            Summary = summary
                        };
                    }

                    lastFailure = $"No LinkStart/LinkAlive from {host}:{port} (attempt {attempt}/{maxAttempts})";
                }
                catch (Exception ex) when (ex is SocketException or IOException or TimeoutException or OperationCanceledException)
                {
                    lastFailure = $"{host}:{port} — {ex.GetType().Name}: {ex.Message}";
                    _logger.Debug(ex, "[{Property}] XML handshake {Host}:{Port} attempt {Attempt} failed", property.Name, host, port, attempt);
                }
            }

            if (attempt < maxAttempts)
            {
                await Task.Delay(retryDelay, cancellationToken).ConfigureAwait(false);
            }
        }

        return new ProtocolHealthResult
        {
            IsHealthy = false,
            Attempts = maxAttempts,
            ResponseSnippet = lastSnippet,
            FailureReason = lastFailure,
            Summary = $"Protocol unhealthy after {maxAttempts} attempt(s) on {string.Join(", ", targets.Select(t => $"{t.Host}:{t.Port}"))}"
        };
    }

    /// <summary>
    /// Chooses probe targets. Prefers an explicit per-property override, otherwise
    /// auto-detects the IFC8 process's own local listening ports (loopback only).
    /// </summary>
    internal List<(string Host, int Port)> ResolveProbeTargets(PropertyConfig property, int? processId)
    {
        var targets = new List<(string Host, int Port)>();

        if (property.HealthCheckPort > 0)
        {
            var host = !string.IsNullOrWhiteSpace(property.HealthCheckHost)
                ? property.HealthCheckHost.Trim()
                : property.HealthCheckUseLocalHost ? "127.0.0.1" : property.Ip;
            targets.Add((host, property.HealthCheckPort));
            return targets;
        }

        if (processId is int pid)
        {
            foreach (var port in _networkService.GetListeningPortsForProcess(pid))
            {
                // Only loopback probes — never touch the remote OPERA link.
                targets.Add(("127.0.0.1", port));
            }
        }

        return targets;
    }

    internal static string BuildLinkAlivePayload(DateTimeOffset now)
    {
        return $"<LinkAlive Date=\"{now:yyMMdd}\" Time=\"{now:HHmmss}\"/>";
    }

    internal static string BuildLinkStartPayload(DateTimeOffset now)
    {
        return $"<LinkStart Date=\"{now:yyMMdd}\" Time=\"{now:HHmmss}\"/>";
    }

    internal static string BuildLinkDescriptionPayload(DateTimeOffset now, string interfaceFamily)
    {
        return $"<LinkDescription Date=\"{now:yyMMdd}\" Time=\"{now:HHmmss}\" VerNum=\"1.0\" InterfaceFamily=\"{interfaceFamily}\"/>";
    }

    internal static byte[] FrameMessage(string xmlPayload)
    {
        var payload = Encoding.ASCII.GetBytes(xmlPayload);
        var framed = new byte[payload.Length + 2];
        framed[0] = Stx;
        Buffer.BlockCopy(payload, 0, framed, 1, payload.Length);
        framed[^1] = Etx;
        return framed;
    }

    internal static bool IsPositiveResponse(string? response)
    {
        if (string.IsNullOrWhiteSpace(response))
        {
            return false;
        }

        var normalized = response.Replace('\0', ' ');

        if (normalized.Contains("AnswerStatus=\"NG\"", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("AnswerStatus='NG'", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("<LinkEnd", StringComparison.OrdinalIgnoreCase) ||
            normalized.Contains("Err_Global", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        return normalized.Contains("LinkAlive", StringComparison.OrdinalIgnoreCase) ||
               normalized.Contains("LinkStart", StringComparison.OrdinalIgnoreCase) ||
               normalized.Contains("LinkDescription", StringComparison.OrdinalIgnoreCase) ||
               normalized.Contains("LinkPmsConf", StringComparison.OrdinalIgnoreCase) ||
               normalized.Contains("ChangeLinkState:Alive", StringComparison.OrdinalIgnoreCase) ||
               normalized.Contains("Comm:Sync", StringComparison.OrdinalIgnoreCase) ||
               normalized.Contains("AnswerStatus=\"OK\"", StringComparison.OrdinalIgnoreCase) ||
               normalized.Contains("AnswerStatus='OK'", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Acts as an XML_POS vendor client to drive the IFC8 link to the "Alive" state and
    /// confirm health, replaying the exact handshake the real POS tool uses:
    ///   Client → LinkStart   (IFC8 replies LinkAlive)
    ///   Client → LinkDescription
    ///   Client → LinkAlive   (IFC8 → ChangeLinkState:Alive)
    /// Returns the accumulated transcript of what IFC8 sent back.
    /// </summary>
    private static async Task<string> HandshakeAsync(
        string host,
        int port,
        string interfaceFamily,
        int timeoutMs,
        CancellationToken cancellationToken)
    {
        using var client = new TcpClient();
        using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        connectCts.CancelAfter(timeoutMs);

        await client.ConnectAsync(host, port, connectCts.Token).ConfigureAwait(false);

        await using var stream = client.GetStream();
        var transcript = new StringBuilder();

        // A read window long enough for IFC8 to respond, but bounded by the overall timeout.
        var stepMs = Math.Clamp(timeoutMs / 3, 750, 4000);

        // 1) LinkStart — IFC8 answers with LinkAlive.
        await WriteFrameAsync(stream, BuildLinkStartPayload(DateTimeOffset.Now), cancellationToken).ConfigureAwait(false);
        transcript.Append(await ReadForAsync(stream, stepMs, cancellationToken).ConfigureAwait(false));

        // 2) LinkDescription — moves IFC8 into AliveReq.
        await WriteFrameAsync(stream, BuildLinkDescriptionPayload(DateTimeOffset.Now, interfaceFamily), cancellationToken)
            .ConfigureAwait(false);
        transcript.Append(await ReadForAsync(stream, stepMs / 2, cancellationToken).ConfigureAwait(false));

        // 3) LinkAlive — drives IFC8 to ChangeLinkState:Alive.
        await WriteFrameAsync(stream, BuildLinkAlivePayload(DateTimeOffset.Now), cancellationToken).ConfigureAwait(false);
        transcript.Append(await ReadForAsync(stream, stepMs, cancellationToken).ConfigureAwait(false));

        return transcript.ToString();
    }

    private static async Task WriteFrameAsync(NetworkStream stream, string payload, CancellationToken cancellationToken)
    {
        try
        {
            var framed = FrameMessage(payload);
            await stream.WriteAsync(framed, cancellationToken).ConfigureAwait(false);
            await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            // Peer may have closed between steps; the transcript we already have decides health.
        }
    }

    /// <summary>Reads whatever IFC8 sends within <paramref name="windowMs"/> and decodes it.</summary>
    private static async Task<string> ReadForAsync(NetworkStream stream, int windowMs, CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        var buffer = new byte[4096];
        using var readCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        readCts.CancelAfter(windowMs);

        try
        {
            while (builder.Length < 16384)
            {
                var bytesRead = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), readCts.Token)
                    .ConfigureAwait(false);
                if (bytesRead <= 0)
                {
                    break;
                }

                builder.Append(DecodeResponse(buffer, bytesRead));
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // Read window elapsed — return what we have.
        }
        catch (Exception ex) when (ex is IOException or SocketException or ObjectDisposedException)
        {
            // Connection closed — return what we have.
        }

        return builder.ToString();
    }

    private static string DecodeResponse(byte[] buffer, int length)
    {
        var text = Encoding.ASCII.GetString(buffer, 0, length);
        return text.Trim((char)Stx, (char)Etx, '\r', '\n', ' ');
    }

    private static string Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        var normalized = value.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return normalized.Length <= maxLength ? normalized : normalized[..maxLength] + "...";
    }
}
