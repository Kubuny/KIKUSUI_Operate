using System.Net;
using System.Net.Sockets;
using System.Text;
using KikusuiLog.Core;

namespace KikusuiLog.Core.Tests;

public class ScpiSocketClientTests
{
    [Fact]
    public async Task Query_SendsCommandWithNewline_AndReadsSingleLineResponse()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var serverTask = Task.Run(async () =>
        {
            using var server = await listener.AcceptTcpClientAsync();
            using var stream = server.GetStream();
            var buffer = new byte[1024];
            var read = await stream.ReadAsync(buffer);
            var received = Encoding.ASCII.GetString(buffer, 0, read);
            await stream.WriteAsync(Encoding.ASCII.GetBytes("KIKUSUI,PMX18-5A,ZH000123,IFC01\n"));
            return received;
        });

        await using var client = new ScpiSocketClient("127.0.0.1", port);
        await client.ConnectAsync(CancellationToken.None);
        var response = await client.QueryAsync("*IDN?", CancellationToken.None);

        var sent = await serverTask;
        Assert.Equal("*IDN?\n", sent);
        Assert.Equal("KIKUSUI,PMX18-5A,ZH000123,IFC01", response);
    }

    [Fact]
    public async Task Write_SendsCommand_WithoutWaitingForResponse()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var serverTask = Task.Run(async () =>
        {
            using var server = await listener.AcceptTcpClientAsync();
            using var stream = server.GetStream();
            var buffer = new byte[1024];
            var read = await stream.ReadAsync(buffer);
            return Encoding.ASCII.GetString(buffer, 0, read);
            // 応答は一切返さない（VOLT/CURR のような set コマンドの実際の挙動）
        });

        await using var client = new ScpiSocketClient("127.0.0.1", port);
        await client.ConnectAsync(CancellationToken.None);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        await client.WriteAsync("VOLT 12.000", CancellationToken.None);
        sw.Stop();

        var sent = await serverTask;
        Assert.Equal("VOLT 12.000\n", sent);
        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(1), "WriteAsync は応答を待たずに即座に完了するべき");
    }

    [Fact]
    public async Task Query_HandlesMultipleSequentialResponses()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var serverTask = Task.Run(async () =>
        {
            using var server = await listener.AcceptTcpClientAsync();
            using var stream = server.GetStream();
            var buffer = new byte[1024];

            await stream.ReadAsync(buffer);
            await stream.WriteAsync(Encoding.ASCII.GetBytes("1.0000E+01\n2.0000E+00\n"));

            await Task.Delay(100);
            await stream.ReadAsync(buffer);
        });

        await using var client = new ScpiSocketClient("127.0.0.1", port);
        await client.ConnectAsync(CancellationToken.None);

        var first = await client.QueryAsync("MEAS:VOLT?", CancellationToken.None);
        Assert.Equal("1.0000E+01", first);

        var second = await client.QueryAsync("MEAS:CURR?", CancellationToken.None);
        Assert.Equal("2.0000E+00", second);

        await serverTask;
    }

    [Fact]
    public async Task Connect_ToClosedPort_ThrowsPmxIoExceptionWithinTimeout()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        await using var client = new ScpiSocketClient("127.0.0.1", port);

        var sw = System.Diagnostics.Stopwatch.StartNew();
        await Assert.ThrowsAsync<PmxIoException>(() => client.ConnectAsync(CancellationToken.None));
        sw.Stop();

        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Query_TimesOut_WhenServerNeverResponds()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var serverTask = Task.Run(async () =>
        {
            using var server = await listener.AcceptTcpClientAsync();
            using var stream = server.GetStream();
            var buffer = new byte[1024];
            await stream.ReadAsync(buffer);
            await Task.Delay(TimeSpan.FromSeconds(10));
        });

        await using var client = new ScpiSocketClient("127.0.0.1", port);
        await client.ConnectAsync(CancellationToken.None);

        await Assert.ThrowsAsync<PmxIoException>(() => client.QueryAsync("MEAS:VOLT?", CancellationToken.None));
    }
}
