using KikusuiLog.Core;

namespace KikusuiLog.Core.Tests;

public class LoggingSessionTests : IDisposable
{
    private readonly string _tempDir;

    public LoggingSessionTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "KikusuiLogTests_" + Guid.NewGuid());
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private static FakeTransport CreateHappyPathTransport() => new()
    {
        DefaultResponder = cmd => cmd switch
        {
            "*IDN?" => "KIKUSUI,PMX18-5A,ZH000123,IFC01",
            "MEAS:VOLT?;:MEAS:CURR?" => "0.0000E+00", // 単値応答 → 複合クエリ非対応と判定させる
            "MEAS:VOLT?" => "1.2000E+01",
            "MEAS:CURR?" => "2.0000E+00",
            "STAT:OPER:COND?" => "768",
            "STAT:QUES:COND?" => "0",
            _ => "0.0000E+00",
        },
    };

    private static LoggingOptions BuildOptions(string folder, IScpiTransport transport, Func<DateTimeOffset>? clock = null, bool autoReconnect = true, Func<TimeSpan, CancellationToken, Task>? delayFunc = null)
    {
        return new LoggingOptions
        {
            Host = "127.0.0.1",
            Port = 5025,
            OutputFolder = folder,
            FilePrefix = "test",
            IntervalMs = 5,
            Transport = transport,
            Clock = clock ?? (() => DateTimeOffset.Now),
            AutoReconnect = autoReconnect,
            DelayFunc = delayFunc,
            WriteMetaComments = false,
        };
    }

    private static async Task WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();
        while (!condition())
        {
            if (sw.Elapsed > timeout)
            {
                throw new TimeoutException("条件が満たされる前にタイムアウトしました。");
            }
            await Task.Delay(10);
        }
    }

    [Fact]
    public async Task TenTicks_ProduceTenCsvRows()
    {
        var transport = CreateHappyPathTransport();
        var session = new LoggingSession();
        var count = 0;
        session.SampleRecorded += (_, _) => count++;

        await session.StartAsync(BuildOptions(_tempDir, transport));
        await WaitUntil(() => count >= 10, TimeSpan.FromSeconds(5));
        var path = session.CsvFilePath!;
        await session.StopAsync();

        var lines = File.ReadAllLines(path);
        // ヘッダ1行 + データ10行以上（タイマー精度次第で多少超過する可能性はあるが最低10行は保証される）
        Assert.True(lines.Length - 1 >= 10);
        Assert.True(session.RecordedRows >= 10);
    }

    [Fact]
    public async Task Errors_AreSkipped_ButDoNotStopLogging()
    {
        var voltCalls = 0;
        var errorAtCalls = new HashSet<int> { 3, 6, 9 };
        var transport = new FakeTransport
        {
            DefaultResponder = cmd =>
            {
                if (cmd == "*IDN?") return "KIKUSUI,PMX18-5A,ZH000123,IFC01";
                if (cmd == "MEAS:VOLT?;:MEAS:CURR?") return "0.0000E+00";
                if (cmd == "MEAS:VOLT?")
                {
                    voltCalls++;
                    if (errorAtCalls.Contains(voltCalls))
                    {
                        throw new PmxIoException("simulated failure");
                    }
                    return "1.2000E+01";
                }
                if (cmd == "MEAS:CURR?") return "2.0000E+00";
                if (cmd == "STAT:OPER:COND?") return "768";
                if (cmd == "STAT:QUES:COND?") return "0";
                return "0.0000E+00";
            },
        };

        var session = new LoggingSession();
        var successCount = 0;
        string? path = null;
        using var stopCts = new CancellationTokenSource();
        session.SampleRecorded += (_, _) =>
        {
            successCount++;
            // 10 件目が記録された直後、次のティックが走る前に確実に止める（タイマーの
            // ポーリングでは実行タイミング次第で余分なティックが入ってしまうため）。
            // パスはここで確保する。StopAsync 完了後は CsvFilePath が null になる。
            if (successCount == 10)
            {
                path = session.CsvFilePath;
                stopCts.Cancel();
            }
        };

        var options = BuildOptions(_tempDir, transport, delayFunc: (_, _) => Task.CompletedTask);
        await session.StartAsync(options, stopCts.Token);
        await WaitUntil(() => successCount >= 10, TimeSpan.FromSeconds(5));
        await session.StopAsync();

        var lines = File.ReadAllLines(path!);
        Assert.Equal(10, lines.Length - 1);
        Assert.Equal(3, session.ErrorCount);
    }

    [Fact]
    public async Task ReconnectBackoff_FollowsExpectedSequence()
    {
        var allowFail = false;
        var transport = new FakeTransport
        {
            DefaultResponder = cmd =>
            {
                if (cmd == "*IDN?") return "KIKUSUI,PMX18-5A,ZH000123,IFC01";
                if (cmd == "MEAS:VOLT?;:MEAS:CURR?") return "0.0000E+00";
                if (cmd == "MEAS:VOLT?")
                {
                    if (allowFail)
                    {
                        allowFail = false;
                        throw new PmxIoException("boom");
                    }
                    return "1.2000E+01";
                }
                if (cmd == "MEAS:CURR?") return "2.0000E+00";
                if (cmd == "STAT:OPER:COND?") return "768";
                if (cmd == "STAT:QUES:COND?") return "0";
                return "0.0000E+00";
            },
        };

        var delays = new List<TimeSpan>();
        var session = new LoggingSession();

        // 最初のサンプルが記録された時点（同一バックグラウンドタスク上・非並行）で、
        // 再接続失敗を予約してから障害を有効化する。こうすることで StartAsync 内の
        // 最初の接続がこの例外を誤って消費する競合を避けられる。
        var setupDone = false;
        session.SampleRecorded += (_, _) =>
        {
            if (setupDone) return;
            setupDone = true;
            transport.ConnectExceptions.Enqueue(new PmxIoException("reconnect fail 1"));
            transport.ConnectExceptions.Enqueue(new PmxIoException("reconnect fail 2"));
            transport.ConnectExceptions.Enqueue(new PmxIoException("reconnect fail 3"));
            allowFail = true;
        };

        var options = BuildOptions(_tempDir, transport, delayFunc: (d, _) =>
        {
            delays.Add(d);
            return Task.CompletedTask;
        });

        await session.StartAsync(options);
        await WaitUntil(() => delays.Count >= 4, TimeSpan.FromSeconds(5));
        await session.StopAsync();

        Assert.Equal(
            new[] { TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5) },
            delays);
    }

    [Fact]
    public async Task StopAsync_ReleasesCsvFileLock()
    {
        var transport = CreateHappyPathTransport();
        var session = new LoggingSession();
        var count = 0;
        session.SampleRecorded += (_, _) => count++;

        await session.StartAsync(BuildOptions(_tempDir, transport));
        await WaitUntil(() => count >= 3, TimeSpan.FromSeconds(5));
        var path = session.CsvFilePath!;
        await session.StopAsync();

        using var exclusive = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
        Assert.True(exclusive.CanWrite);
    }

    [Fact]
    public async Task Status_IsPolledAtMostOncePerSecond()
    {
        var transport = CreateHappyPathTransport();
        var session = new LoggingSession();
        var count = 0;
        session.SampleRecorded += (_, _) => count++;

        await session.StartAsync(BuildOptions(_tempDir, transport));
        await WaitUntil(() => count >= 15, TimeSpan.FromSeconds(5));
        await session.StopAsync();

        var statusQueries = transport.ReceivedCommands.Count(c => c == "STAT:OPER:COND?");
        Assert.Equal(1, statusQueries);
    }
}
