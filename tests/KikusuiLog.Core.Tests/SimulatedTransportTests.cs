using KikusuiLog.Core;

namespace KikusuiLog.Core.Tests;

public class SimulatedTransportTests
{
    [Fact]
    public async Task Idn_ContainsModelName()
    {
        var transport = new SimulatedTransport();
        await transport.ConnectAsync(CancellationToken.None);

        var idn = await transport.QueryAsync("*IDN?", CancellationToken.None);

        Assert.Contains("PMX18-5A", idn);
    }

    [Fact]
    public async Task Voltage_IsWithinRatedRange()
    {
        var transport = new SimulatedTransport();
        await transport.ConnectAsync(CancellationToken.None);

        for (var n = 0; n < 50; n++)
        {
            var resp = await transport.QueryAsync("MEAS:VOLT?", CancellationToken.None);
            var v = ScpiResponseParser.ParseNr3(resp);
            Assert.InRange(v, 0.0, 18.0);
        }
    }

    [Fact]
    public async Task Current_IsWithinRatedRange()
    {
        var transport = new SimulatedTransport();
        await transport.ConnectAsync(CancellationToken.None);

        for (var n = 0; n < 50; n++)
        {
            var resp = await transport.QueryAsync("MEAS:CURR?", CancellationToken.None);
            var i = ScpiResponseParser.ParseNr3(resp);
            Assert.InRange(i, 0.0, 5.0);
        }
    }

    [Fact]
    public async Task Status_ReportsCvAndOutputOn()
    {
        var transport = new SimulatedTransport();
        await transport.ConnectAsync(CancellationToken.None);

        var oper = ScpiResponseParser.ParseNr1(await transport.QueryAsync("STAT:OPER:COND?", CancellationToken.None));
        var ques = ScpiResponseParser.ParseNr1(await transport.QueryAsync("STAT:QUES:COND?", CancellationToken.None));

        var status = new DeviceStatus(oper, ques);
        Assert.True(status.IsCv);
        Assert.True(status.IsOutputOn);
        Assert.False(status.HasAlarm);
    }

    [Fact]
    public async Task QueryBeforeConnect_Throws()
    {
        var transport = new SimulatedTransport();
        await Assert.ThrowsAsync<PmxIoException>(() => transport.QueryAsync("*IDN?", CancellationToken.None));
    }

    [Fact]
    public async Task SetVoltage_ShiftsSubsequentMeasurements()
    {
        var transport = new SimulatedTransport();
        await transport.ConnectAsync(CancellationToken.None);

        await transport.WriteAsync("VOLT 8.5", CancellationToken.None);
        var resp = await transport.QueryAsync("MEAS:VOLT?", CancellationToken.None);
        var v = ScpiResponseParser.ParseNr3(resp);

        Assert.InRange(v, 8.3, 8.7);
    }

    [Fact]
    public async Task SetCurrent_ShiftsSubsequentMeasurements()
    {
        var transport = new SimulatedTransport();
        await transport.ConnectAsync(CancellationToken.None);

        await transport.WriteAsync("CURR 3.2", CancellationToken.None);
        var resp = await transport.QueryAsync("MEAS:CURR?", CancellationToken.None);
        var i = ScpiResponseParser.ParseNr3(resp);

        Assert.InRange(i, 3.1, 3.3);
    }

    [Fact]
    public async Task WriteBeforeConnect_Throws()
    {
        var transport = new SimulatedTransport();
        await Assert.ThrowsAsync<PmxIoException>(() => transport.WriteAsync("VOLT 5", CancellationToken.None));
    }
}
