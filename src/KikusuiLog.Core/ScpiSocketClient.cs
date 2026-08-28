using System.Net.Sockets;
using System.Text;

namespace KikusuiLog.Core;

public sealed class ScpiSocketClient : IScpiTransport
{
    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan IoTimeout = TimeSpan.FromSeconds(2);

    private readonly string _host;
    private readonly int _port;
    private TcpClient? _client;
    private NetworkStream? _stream;
    private readonly List<byte> _readBuffer = new();
    private readonly byte[] _recvChunk = new byte[4096];

    public ScpiSocketClient(string host, int port)
    {
        _host = host;
        _port = port;
    }

    public bool IsConnected => _client?.Connected ?? false;

    public async Task ConnectAsync(CancellationToken ct)
    {
        var client = new TcpClient();
        using var timeoutCts = new CancellationTokenSource(ConnectTimeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);
        try
        {
            await client.ConnectAsync(_host, _port, linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            client.Dispose();
            throw new PmxIoException($"{_host}:{_port} に接続できません。IP アドレスと、電源の LAN ランプ点灯を確認してください。");
        }
        catch (SocketException ex)
        {
            client.Dispose();
            throw new PmxIoException($"{_host}:{_port} に接続できません。IP アドレスと、電源の LAN ランプ点灯を確認してください。", ex);
        }

        client.NoDelay = true;
        _client = client;
        _stream = client.GetStream();
        _readBuffer.Clear();
    }

    public async Task<string> QueryAsync(string command, CancellationToken ct)
    {
        using var timeoutCts = new CancellationTokenSource(IoTimeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);

        await SendAsync(command, linkedCts.Token, ct).ConfigureAwait(false);
        return await ReadLineAsync(linkedCts.Token, ct).ConfigureAwait(false);
    }

    public async Task WriteAsync(string command, CancellationToken ct)
    {
        using var timeoutCts = new CancellationTokenSource(IoTimeout);
        using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, timeoutCts.Token);

        await SendAsync(command, linkedCts.Token, ct).ConfigureAwait(false);
    }

    private async Task SendAsync(string command, CancellationToken timeoutToken, CancellationToken userToken)
    {
        if (_stream is null || _client is null || !_client.Connected)
        {
            throw new PmxIoException("機器に接続されていません。");
        }

        var payload = Encoding.ASCII.GetBytes(command + "\n");

        try
        {
            await _stream.WriteAsync(payload, timeoutToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or SocketException || (ex is OperationCanceledException && !userToken.IsCancellationRequested))
        {
            throw new PmxIoException($"{_host}:{_port} への送信に失敗しました。", ex);
        }
    }

    private async Task<string> ReadLineAsync(CancellationToken timeoutToken, CancellationToken userToken)
    {
        while (true)
        {
            var newlineIndex = _readBuffer.IndexOf((byte)'\n');
            if (newlineIndex >= 0)
            {
                var lineBytes = _readBuffer.GetRange(0, newlineIndex).ToArray();
                _readBuffer.RemoveRange(0, newlineIndex + 1);
                return Encoding.ASCII.GetString(lineBytes).TrimEnd('\r');
            }

            int read;
            try
            {
                read = await _stream!.ReadAsync(_recvChunk, timeoutToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or SocketException || (ex is OperationCanceledException && !userToken.IsCancellationRequested))
            {
                throw new PmxIoException($"{_host}:{_port} からの応答がありません。", ex);
            }

            if (read == 0)
            {
                throw new PmxIoException($"{_host}:{_port} との接続が切断されました。");
            }

            for (var i = 0; i < read; i++)
            {
                _readBuffer.Add(_recvChunk[i]);
            }
        }
    }

    public Task DisconnectAsync()
    {
        _stream?.Dispose();
        _client?.Dispose();
        _stream = null;
        _client = null;
        _readBuffer.Clear();
        return Task.CompletedTask;
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync().ConfigureAwait(false);
    }
}
