using System.Net;
using System.Net.Sockets;

namespace CallPeek.Core.N1mm;

/// <summary>One received datagram, for the diagnostics window.</summary>
public sealed record ReceivedDatagram(DateTime Utc, string From, int Bytes, string Kind, string Preview);

/// <summary>
/// Listens for N1MM UDP packets on CallPeek's own port (12062 by default).
/// The port is opened EXCLUSIVELY: a shared UDP port silently hands each packet to only
/// one of the programs, so a conflict must be visible instead of losing lookups.
/// </summary>
public sealed class N1mmUdpListener : IAsyncDisposable
{
    private readonly IPEndPoint _endPoint;
    private Socket? _socket;
    private CancellationTokenSource? _cts;
    private Task? _loop;

    public event Action<N1mmPacket>? PacketReceived;
    public event Action<Exception>? ListenerFaulted;

    private readonly object _logGate = new();
    private readonly LinkedList<ReceivedDatagram> _log = new();
    private long _datagrams;
    private long _valid;

    public DateTime? LastPacketUtc { get; private set; }
    public long DatagramCount => Interlocked.Read(ref _datagrams);
    public long ValidCount => Interlocked.Read(ref _valid);
    public string EndPointText => _endPoint.ToString();

    /// <summary>Last 30 datagrams, newest first.</summary>
    public IReadOnlyList<ReceivedDatagram> RecentDatagrams
    {
        get { lock (_logGate) return _log.ToList(); }
    }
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
        if (OperatingSystem.IsWindows())
            socket.ExclusiveAddressUse = true;
        socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.Broadcast, true);
        try
        {
            socket.Bind(_endPoint);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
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
                Interlocked.Increment(ref _datagrams);
                var n = Math.Min(result.ReceivedBytes, N1mmParser.MaxPacketBytes + 1);
                N1mmPacket packet = new();
                var ok = n <= N1mmParser.MaxPacketBytes && N1mmParser.TryParse(buffer.AsSpan(0, n), out packet);
                Log(result.RemoteEndPoint, buffer, n, ok ? packet.Kind + " " + packet.Call : "ignored");
                if (ok)
                {
                    Interlocked.Increment(ref _valid);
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

    private void Log(EndPoint from, byte[] buffer, int n, string kind)
    {
        var preview = System.Text.Encoding.UTF8.GetString(buffer, 0, Math.Min(n, 400));
        preview = new string(preview.Select(c => char.IsControl(c) ? ' ' : c).ToArray());
        var entry = new ReceivedDatagram(DateTime.UtcNow, from.ToString() ?? "", n, kind, preview);
        lock (_logGate)
        {
            _log.AddFirst(entry);
            while (_log.Count > 30) _log.RemoveLast();
        }
    }

    /// <summary>Sends a sample lookup packet to this listener (diagnostics self-test).</summary>
    public async Task SendTestPacketAsync()
    {
        const string xml = "<?xml version=\"1.0\" encoding=\"utf-8\"?><lookupinfo><app>CallPeek test</app><call>W1AW</call><countryprefix>K</countryprefix><continent>NA</continent></lookupinfo>";
        using var client = new UdpClient(AddressFamily.InterNetwork);
        var bytes = System.Text.Encoding.UTF8.GetBytes(xml);
        var target = _endPoint.Address.Equals(IPAddress.Any) ? IPAddress.Loopback : _endPoint.Address;
        await client.SendAsync(bytes, bytes.Length, new IPEndPoint(target, _endPoint.Port)).ConfigureAwait(false);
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
