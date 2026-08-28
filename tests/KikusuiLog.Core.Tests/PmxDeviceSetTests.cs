using KikusuiLog.Core;

namespace KikusuiLog.Core.Tests;

public class PmxDeviceSetTests
{
    [Fact]
    public async Task SetVoltage_SendsVoltCommand_WithThreeDecimals()
    {
        var transport = new FakeTransport();
        var device = new PmxDevice(transport);

        await device.SetVoltageAsync(12.3456, CancellationToken.None);

        Assert.Equal(new[] { "VOLT 12.346" }, transport.ReceivedCommands);
    }

    [Fact]
    public async Task SetCurrent_SendsCurrCommand_WithFourDecimals()
    {
        var transport = new FakeTransport();
        var device = new PmxDevice(transport);

        await device.SetCurrentAsync(1.23456, CancellationToken.None);

        Assert.Equal(new[] { "CURR 1.2346" }, transport.ReceivedCommands);
    }

    [Fact]
    public async Task SetVoltage_ClampsToRatedRange()
    {
        var transport = new FakeTransport();
        var device = new PmxDevice(transport);

        await device.SetVoltageAsync(-5, CancellationToken.None);
        await device.SetVoltageAsync(999, CancellationToken.None);

        Assert.Equal(new[] { "VOLT 0.000", $"VOLT {PmxDevice.MaxVoltage:0.000}" }, transport.ReceivedCommands);
    }

    [Fact]
    public async Task SetCurrent_ClampsToRatedRange()
    {
        var transport = new FakeTransport();
        var device = new PmxDevice(transport);

        await device.SetCurrentAsync(-1, CancellationToken.None);
        await device.SetCurrentAsync(999, CancellationToken.None);

        Assert.Equal(new[] { "CURR 0.0000", $"CURR {PmxDevice.MaxCurrent:0.0000}" }, transport.ReceivedCommands);
    }

    [Fact]
    public async Task SetOutput_SendsOutpOnOrOff()
    {
        var transport = new FakeTransport();
        var device = new PmxDevice(transport);

        await device.SetOutputAsync(true, CancellationToken.None);
        await device.SetOutputAsync(false, CancellationToken.None);

        Assert.Equal(new[] { "OUTP ON", "OUTP OFF" }, transport.ReceivedCommands);
    }
}
