namespace KikusuiLog.Core;

public interface IScpiTransport : IAsyncDisposable
{
    bool IsConnected { get; }

    Task ConnectAsync(CancellationToken ct);

    Task<string> QueryAsync(string command, CancellationToken ct);

    /// <summary>応答を伴わないコマンド（VOLT, CURR など）を送信する。</summary>
    Task WriteAsync(string command, CancellationToken ct);

    Task DisconnectAsync();
}
