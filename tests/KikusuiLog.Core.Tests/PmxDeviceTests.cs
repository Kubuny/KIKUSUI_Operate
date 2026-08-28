using KikusuiLog.Core;

namespace KikusuiLog.Core.Tests;

public class PmxDeviceTests
{
    [Fact]
    public async Task Initialize_DetectsCompoundQuerySupport_WhenTwoValuesReturned()
    {
        var transport = new FakeTransport();
        transport.EnqueueResponse("1.0E+01;2.0E+00");
        var device = new PmxDevice(transport);

        await device.InitializeAsync(CancellationToken.None);

        Assert.True(device.UseCompoundQuery);
        Assert.Equal(new[] { "MEAS:VOLT?;:MEAS:CURR?" }, transport.ReceivedCommands);
    }

    [Fact]
    public async Task Initialize_FallsBack_WhenSingleValueReturned()
    {
        var transport = new FakeTransport();
        transport.EnqueueResponse("0.0000E+00");
        var device = new PmxDevice(transport);

        await device.InitializeAsync(CancellationToken.None);

        Assert.False(device.UseCompoundQuery);
    }

    [Fact]
    public async Task Initialize_FallsBack_WhenExceptionThrown()
    {
        var transport = new FakeTransport();
        transport.EnqueueException(new PmxIoException("boom"));
        var device = new PmxDevice(transport);

        await device.InitializeAsync(CancellationToken.None);

        Assert.False(device.UseCompoundQuery);
    }

    [Fact]
    public async Task ReadMeasurement_UsesCompoundQuery_WhenSupported()
    {
        var transport = new FakeTransport();
        transport.EnqueueResponse("1.0E+01;2.0E+00");
        var device = new PmxDevice(transport);
        await device.InitializeAsync(CancellationToken.None);
        transport.ReceivedCommands.Clear();

        transport.EnqueueResponse("1.2000E+01;2.5000E+00");
        var (v, i) = await device.ReadMeasurementAsync(CancellationToken.None);

        Assert.Equal(12.0, v, precision: 6);
        Assert.Equal(2.5, i, precision: 6);
        Assert.Equal(new[] { "MEAS:VOLT?;:MEAS:CURR?" }, transport.ReceivedCommands);
    }

    [Fact]
    public async Task ReadMeasurement_QueriesSeparately_WhenCompoundNotSupported()
    {
        var transport = new FakeTransport();
        transport.EnqueueResponse("0.0000E+00"); // 初期化判定用（単値）
        var device = new PmxDevice(transport);

        transport.EnqueueResponse("1.2000E+01");
        transport.EnqueueResponse("2.5000E+00");
        var (v, i) = await device.ReadMeasurementAsync(CancellationToken.None);

        Assert.Equal(12.0, v, precision: 6);
        Assert.Equal(2.5, i, precision: 6);
        Assert.Equal(new[] { "MEAS:VOLT?;:MEAS:CURR?", "MEAS:VOLT?", "MEAS:CURR?" }, transport.ReceivedCommands);
    }

    [Fact]
    public async Task ReadStatus_QueriesOperAndQues()
    {
        var transport = new FakeTransport();
        transport.EnqueueResponse("768");
        transport.EnqueueResponse("1");
        var device = new PmxDevice(transport);

        var status = await device.ReadStatusAsync(CancellationToken.None);

        Assert.Equal(768, status.OperCondition);
        Assert.Equal(1, status.QuesCondition);
        Assert.Equal(new[] { "STAT:OPER:COND?", "STAT:QUES:COND?" }, transport.ReceivedCommands);
    }

    [Fact]
    public async Task Identify_ReturnsTrimmedIdn()
    {
        var transport = new FakeTransport();
        transport.EnqueueResponse("KIKUSUI,PMX18-5A,ZH000123,IFC01.52.0011 IOC01.10.0070");
        var device = new PmxDevice(transport);

        var idn = await device.IdentifyAsync(CancellationToken.None);

        Assert.Equal("KIKUSUI,PMX18-5A,ZH000123,IFC01.52.0011 IOC01.10.0070", idn);
        Assert.Equal(new[] { "*IDN?" }, transport.ReceivedCommands);
    }
}
