using System.Net;
using System.Net.Sockets;

namespace CallPeek.Core.N1mm;

/// <summary>
/// Listens for N1MM UDP broadcasts. Opens the port non-exclusively
/// (SO_REUSEADDR + SO_BROADCAST, as recommended in the N1MM developer notes)
/// so binding never fails because another tool opened the same port. Unicast datagrams on a
/// shared port reach only one of the listeners, so CallPeek uses its own port (12062 by default).
/// </summary>
public sealed class N1mmUdpListener : IAsyncDisposable
{
    private readonly IPEndPoint _endPoint;
    private Socket? _socket;
    private CancellationTokenSource? _cts;
    private Task? _loop;

    public event Action<N1mmPacket>? PacketReceived;
    public event Action<Exception>? ListenerFaulted;

    public DateTime? LastPacketUtc { get; private set; }
    public bool IsRunning => _loop is { IsCompleted: false };
    public int Port => _endPoint.Port;

    /// <param name="port">UDP port (CallPeek default 12062).</param>
    /// <param name="listenOnNetwork">False = loopback only (default, safest).</param>
    public N1mmUdpListener(int port, bool listenOnNetwork = false)
    {
        if (port is < 1 or > 65535) throw new ArgumentOutOfRangeException(nameof(port));
        _endPoint = new IPEndPoint(listenOnNetwork ? IPAddress.Any : IPAddress.Loopback, port);
    }

    public void Start()
    {
        if (IsRunning) return;
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
        socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Broadcast, true);
        socket.Bind(_endPoint);
        _socket = socket;
        _cts = new CancellationTokenSource();
        _loop = Task.Run(() => ReceiveLoop(socket, _cts.Token));
    }

    private async Task ReceiveLoop(Socket socket, CancellationToken ct)
    {
        var buffer = new byte[N1mmParser.MaxPacketBytes + 1];
        EndPoint any = new IPEndPoint(IPAddress.Any, 0);
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var result = await socket.ReceiveFromAsync(buffer, SocketFlags.None, any, ct).ConfigureAwait(false);
                if (result.ReceivedBytes > N1mmParser.MaxPacketBytes)
                    continue;
                if (N1mmParser.TryParse(buffer.AsSpan(0, result.ReceivedBytes), out var packet))
                {
                    LastPacketUtc = DateTime.UtcNow;
                    PacketReceived?.Invoke(packet);
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            catch (SocketException ex) when (ex.SocketErrorCode == SocketError.MessageSize || ex.SocketErrorCode == SocketError.ConnectionReset)
            {
                // Oversized datagram or ICMP noise: ignore and keep listening.
            }
            catch (Exception ex)
            {
                ListenerFaulted?.Invoke(ex);
                await Task.Delay(500, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        _cts?.Cancel();
        _socket?.Dispose();
        if (_loop is not null)
        {
            try { await _loop.ConfigureAwait(false); } catch { /* shutting down */ }
        }
        _cts?.Dispose();
    }
}
