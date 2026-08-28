using KikusuiLog.Core;

namespace KikusuiLog.Core.Tests;

public sealed class FakeTransport : IScpiTransport
{
    private readonly Queue<Func<string, string>> _responders = new();

    public List<string> ReceivedCommands { get; } = new();
    public bool IsConnected { get; private set; }
    public int ConnectCallCount { get; private set; }
    public int DisconnectCallCount { get; private set; }

    /// <summary>コマンドに対する既定の応答。個別キューが空のときに使われる。</summary>
    public Func<string, string> DefaultResponder { get; set; } = _ => "0.0000E+00";

    /// <summary>ConnectAsync 呼び出し時に順番に投げる例外。空になれば通常どおり接続に成功する。</summary>
    public Queue<Exception> ConnectExceptions { get; } = new();

    /// <summary>次の QueryAsync 呼び出しで固定の応答を返すよう予約する。</summary>
    public void EnqueueResponse(string response) => _responders.Enqueue(_ => response);

    /// <summary>次の QueryAsync 呼び出しで例外を投げるよう予約する。</summary>
    public void EnqueueException(Exception ex) => _responders.Enqueue(_ => throw ex);

    public void EnqueueResponder(Func<string, string> responder) => _responders.Enqueue(responder);

    public Task ConnectAsync(CancellationToken ct)
    {
        ConnectCallCount++;
        if (ConnectExceptions.Count > 0)
        {
            throw ConnectExceptions.Dequeue();
        }
        IsConnected = true;
        return Task.CompletedTask;
    }

    public Task<string> QueryAsync(string command, CancellationToken ct)
    {
        ReceivedCommands.Add(command);
        var responder = _responders.Count > 0 ? _responders.Dequeue() : DefaultResponder;
        return Task.FromResult(responder(command));
    }

    public Task WriteAsync(string command, CancellationToken ct)
    {
        ReceivedCommands.Add(command);
        return Task.CompletedTask;
    }

    public Task DisconnectAsync()
    {
        DisconnectCallCount++;
        IsConnected = false;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        IsConnected = false;
        return ValueTask.CompletedTask;
    }
}
