using System.Diagnostics;

namespace KikusuiLog.Core;

public enum SessionState
{
    Idle,
    Connecting,
    Running,
    Reconnecting,
    Stopped,
}

public sealed class LoggingOptions
{
    public required string Host { get; init; }
    public required int Port { get; init; }
    public required string OutputFolder { get; init; }
    public required string FilePrefix { get; init; }
    public required int IntervalMs { get; init; }
    public bool WriteMetaComments { get; init; } = true;
    public bool AutoReconnect { get; init; } = true;

    /// <summary>テスト注入用。null なら ScpiSocketClient を生成する。</summary>
    public IScpiTransport? Transport { get; init; }

    /// <summary>テスト注入用。null なら DateTimeOffset.Now を使う。</summary>
    public Func<DateTimeOffset>? Clock { get; init; }

    /// <summary>テスト注入用の再接続バックオフ列。null なら 1s,2s,5s(以降5s繰り返し)。</summary>
    public IReadOnlyList<TimeSpan>? ReconnectBackoff { get; init; }

    /// <summary>テスト注入用の待機関数。null なら Task.Delay。</summary>
    public Func<TimeSpan, CancellationToken, Task>? DelayFunc { get; init; }
}

public sealed class LoggingSession
{
    private static readonly TimeSpan[] DefaultBackoff =
    {
        TimeSpan.FromSeconds(1),
        TimeSpan.FromSeconds(2),
        TimeSpan.FromSeconds(5),
    };

    private static readonly TimeSpan MinStatusPollInterval = TimeSpan.FromSeconds(1);

    private CancellationTokenSource? _cts;
    private Task? _runTask;
    private IScpiTransport? _transport;
    private PmxDevice? _device;
    private CsvLogWriter? _csvWriter;
    private EventLogWriter? _eventWriter;
    private int _reconnectAttempt;
    private SegmentTracker _tracker = new();
    private readonly System.Collections.Concurrent.ConcurrentQueue<string> _pendingMarkers = new();

    public event EventHandler<Sample>? SampleRecorded;
    public event EventHandler<string>? EventLogged;
    public event EventHandler<SessionState>? StateChanged;

    public long RecordedRows { get; private set; }
    public long ErrorCount { get; private set; }
    public SessionState State { get; private set; } = SessionState.Idle;
    public string? CsvFilePath => _csvWriter?.FilePath;

    /// <summary>記録開始からの積算エネルギー(J)。</summary>
    public double TotalEnergyJoules => _tracker.TotalEnergyJoules;

    /// <summary>次のサンプルにマーカー(区間の区切り)を付ける。記録中のみ有効。</summary>
    public void AddMarker(string label)
    {
        if (_runTask is null || string.IsNullOrWhiteSpace(label))
        {
            return;
        }

        _pendingMarkers.Enqueue(label.Trim());
    }

    /// <summary>記録中に接続されている機器。電圧・電流の設定変更などに使う。未接続時は null。</summary>
    public PmxDevice? Device => _device;

    public async Task StartAsync(LoggingOptions options, CancellationToken ct = default)
    {
        if (_runTask is not null)
        {
            throw new InvalidOperationException("既に記録中です。");
        }

        RecordedRows = 0;
        ErrorCount = 0;
        _reconnectAttempt = 0;
        _tracker = new SegmentTracker();
        _pendingMarkers.Clear();
        _cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var token = _cts.Token;
        var clock = options.Clock ?? (() => DateTimeOffset.Now);

        SetState(SessionState.Connecting);

        try
        {
            _transport = options.Transport ?? new ScpiSocketClient(options.Host, options.Port);
            _device = new PmxDevice(_transport);

            await _transport.ConnectAsync(token).ConfigureAwait(false);
            var idn = await _device.IdentifyAsync(token).ConfigureAwait(false);
            await _device.InitializeAsync(token).ConfigureAwait(false);

            var startedAt = clock();
            _csvWriter = new CsvLogWriter(
                options.OutputFolder, options.FilePrefix, startedAt,
                options.WriteMetaComments, idn, $"{options.Host}:{options.Port}", options.IntervalMs);
            _eventWriter = new EventLogWriter(_csvWriter.FilePath);

            RaiseEvent($"接続しました ({idn})");
            _eventWriter.Log($"接続しました ({idn})", startedAt);
            var fileName = Path.GetFileName(_csvWriter.FilePath);
            RaiseEvent($"記録開始: {fileName}");
            _eventWriter.Log($"記録開始: {fileName}", clock());
        }
        catch
        {
            await DisposeResourcesAsync().ConfigureAwait(false);
            _cts.Dispose();
            _cts = null;
            SetState(SessionState.Idle);
            throw;
        }

        SetState(SessionState.Running);

        var backoff = options.ReconnectBackoff ?? DefaultBackoff;
        var delayFunc = options.DelayFunc ?? Task.Delay;
        _runTask = RunLoopAsync(options, clock, backoff, delayFunc, token);
    }

    public async Task StopAsync()
    {
        if (_cts is null)
        {
            return;
        }

        _cts.Cancel();

        if (_runTask is not null)
        {
            try
            {
                await _runTask.ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // 停止要求による正常終了
            }
        }

        _runTask = null;
        _cts.Dispose();
        _cts = null;
    }

    private async Task RunLoopAsync(
        LoggingOptions options,
        Func<DateTimeOffset> clock,
        IReadOnlyList<TimeSpan> backoff,
        Func<TimeSpan, CancellationToken, Task> delayFunc,
        CancellationToken token)
    {
        var sw = Stopwatch.StartNew();
        var interval = TimeSpan.FromMilliseconds(Math.Max(1, options.IntervalMs));
        var lastStatus = DeviceStatus.Unknown;
        TimeSpan? lastStatusPoll = null;

        try
        {
            using var timer = new PeriodicTimer(interval);
            while (await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
            {
                try
                {
                    var (v, i) = await _device!.ReadMeasurementAsync(token).ConfigureAwait(false);

                    if (lastStatusPoll is null || sw.Elapsed - lastStatusPoll.Value >= MinStatusPollInterval)
                    {
                        lastStatus = await _device.ReadStatusAsync(token).ConfigureAwait(false);
                        lastStatusPoll = sw.Elapsed;
                    }

                    var elapsed = sw.Elapsed.TotalSeconds;
                    _pendingMarkers.TryDequeue(out var marker);
                    marker ??= string.Empty;
                    var energy = _tracker.Add(elapsed, v * i, marker);
                    var sample = new Sample(clock(), elapsed, v, i, lastStatus, energy, marker);
                    _csvWriter!.WriteSample(sample);
                    RecordedRows++;

                    if (State != SessionState.Running)
                    {
                        SetState(SessionState.Running);
                    }

                    if (marker.Length > 0)
                    {
                        var markMsg = $"マーカー: {marker} (t={elapsed:F1}s)";
                        RaiseEvent(markMsg);
                        _eventWriter?.Log(markMsg, sample.Timestamp);
                    }

                    SampleRecorded?.Invoke(this, sample);

                    if (lastStatus.HasAlarm)
                    {
                        var msg = $"アラーム検出: {lastStatus.AlarmText}";
                        RaiseEvent(msg);
                        _eventWriter?.Log(msg, clock());
                    }

                    if (token.IsCancellationRequested)
                    {
                        // イベント購読者がこのサンプルを見て停止を要求した場合、次のティックを待たずに終了する。
                        break;
                    }
                }
                catch (PmxIoException ex)
                {
                    ErrorCount++;
                    var msg = $"通信エラー: {ex.Message}";
                    RaiseEvent(msg);
                    _eventWriter?.Log(msg, clock());

                    if (!options.AutoReconnect)
                    {
                        break;
                    }

                    await ReconnectLoopAsync(backoff, delayFunc, clock, token).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // 停止要求による正常終了
        }
        finally
        {
            await DisposeResourcesAsync().ConfigureAwait(false);
            SetState(SessionState.Stopped);
        }
    }

    private async Task ReconnectLoopAsync(
        IReadOnlyList<TimeSpan> backoff,
        Func<TimeSpan, CancellationToken, Task> delayFunc,
        Func<DateTimeOffset> clock,
        CancellationToken token)
    {
        SetState(SessionState.Reconnecting);
        await _transport!.DisconnectAsync().ConfigureAwait(false);

        while (true)
        {
            token.ThrowIfCancellationRequested();

            var delayIndex = Math.Min(_reconnectAttempt, backoff.Count - 1);
            var delay = backoff[delayIndex];
            _reconnectAttempt++;

            RaiseEvent($"再接続します ({_reconnectAttempt} 回目、{delay.TotalSeconds:0}秒後)");
            await delayFunc(delay, token).ConfigureAwait(false);

            try
            {
                await _transport.ConnectAsync(token).ConfigureAwait(false);
                var idn = await _device!.IdentifyAsync(token).ConfigureAwait(false);
                var msg = $"再接続しました ({idn})";
                RaiseEvent(msg);
                _eventWriter?.Log(msg, clock());
                _reconnectAttempt = 0;
                SetState(SessionState.Running);
                return;
            }
            catch (PmxIoException)
            {
                ErrorCount++;
            }
        }
    }

    private async Task DisposeResourcesAsync()
    {
        WriteSummary();
        _csvWriter?.Dispose();
        _csvWriter = null;
        _eventWriter?.Dispose();
        _eventWriter = null;

        if (_transport is not null)
        {
            await _transport.DisposeAsync().ConfigureAwait(false);
            _transport = null;
        }

        _device = null;
    }

    private void WriteSummary()
    {
        if (_csvWriter is null)
        {
            return;
        }

        var summary = _tracker.GetSummary();
        if (summary.Count == 0)
        {
            return;
        }

        try
        {
            var path = SummaryCsvWriter.GetSummaryPath(_csvWriter.FilePath);
            SummaryCsvWriter.Write(path, summary);
            RaiseEvent($"サマリ出力: {Path.GetFileName(path)} (積算 {_tracker.TotalEnergyJoules:F2} J)");
        }
        catch (IOException ex)
        {
            RaiseEvent($"サマリ出力に失敗: {ex.Message}");
        }
    }

    private void SetState(SessionState state)
    {
        State = state;
        StateChanged?.Invoke(this, state);
    }

    private void RaiseEvent(string message)
    {
        EventLogged?.Invoke(this, message);
    }
}
