using KikusuiLog.Core;

namespace KikusuiLog.Core.Tests;

public class DeviceStatusTests
{
    [Fact]
    public void Cv_AndOutputOn_AreDetected()
    {
        var status = new DeviceStatus(768, 0); // 256(CV) + 512(OUTP)
        Assert.True(status.IsCv);
        Assert.True(status.IsOutputOn);
        Assert.False(status.IsCc);
        Assert.Equal("CV", status.ModeText);
        Assert.Equal("ON", status.OutputText);
    }

    [Fact]
    public void Cc_AndOutputOn_AreDetected()
    {
        var status = new DeviceStatus(1024 + 512, 0);
        Assert.True(status.IsCc);
        Assert.True(status.IsOutputOn);
        Assert.False(status.IsCv);
        Assert.Equal("CC", status.ModeText);
    }

    [Fact]
    public void Zero_MeansUnknownMode()
    {
        var status = new DeviceStatus(0, 0);
        Assert.Equal("--", status.ModeText);
        Assert.Equal("OFF", status.OutputText);
        Assert.Equal(string.Empty, status.AlarmText);
        Assert.False(status.HasAlarm);
    }

    [Theory]
    [InlineData(1, "OVP")]
    [InlineData(3, "OVP|OCP")]
    [InlineData(16, "OT")]
    [InlineData(4, "ACFAIL")]
    public void AlarmText_ReflectsQuesBits(int quesCondition, string expected)
    {
        var status = new DeviceStatus(0, quesCondition);
        Assert.Equal(expected, status.AlarmText);
        Assert.True(status.HasAlarm);
    }

    [Fact]
    public void Unknown_ReportsDashesAndNoAlarm()
    {
        var status = DeviceStatus.Unknown;
        Assert.False(status.IsKnown);
        Assert.Equal("--", status.ModeText);
        Assert.Equal("--", status.OutputText);
        Assert.False(status.HasAlarm);
    }
}
