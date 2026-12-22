using KikusuiLog.Core;

namespace KikusuiLog.Core.Tests;

public class SegmentTrackerTests
{
    [Fact]
    public void ConstantPower_IntegratesToPowerTimesTime()
    {
        var t = new SegmentTracker();
        double e = 0;
        for (var s = 0; s <= 10; s++)
        {
            e = t.Add(s, 5.0, "");
        }

        Assert.Equal(50.0, e, 6);
        var seg = Assert.Single(t.GetSummary());
        Assert.Equal("start", seg.Label);
        Assert.Equal(5.0, seg.MeanPowerW, 6);
        Assert.Equal(50.0, seg.EnergyJoules, 6);
        Assert.Equal(10.0, seg.DurationSeconds, 6);
    }

    [Fact]
    public void Marker_SplitsSegments_AndEnergySumsToTotal()
    {
        var t = new SegmentTracker();
        t.Add(0, 2.0, "");
        t.Add(1, 2.0, "");
        t.Add(2, 2.0, "生成開始");
        t.Add(3, 6.0, "");
        t.Add(4, 6.0, "生成終了");

        var sum = t.GetSummary();
        Assert.Equal(3, sum.Count);
        Assert.Equal("生成開始", sum[1].Label);
        Assert.Equal(sum.Sum(x => x.EnergyJoules), t.TotalEnergyJoules, 6);
        Assert.Equal(4.0, sum[0].EnergyJoules, 6);   // 0-2s @2W
        Assert.Equal(10.0, sum[1].EnergyJoules, 6);  // 2-3: 4, 3-4: 6
        Assert.Equal(6.0, sum[1].MaxPowerW, 6);
    }

    [Fact]
    public void Summary_IsWritten_WithInvariantCulture()
    {
        var t = new SegmentTracker();
        t.Add(0, 1.5, "");
        t.Add(2, 1.5, "");
        var path = Path.Combine(Path.GetTempPath(), "sum_" + Guid.NewGuid() + ".csv");
        try
        {
            SummaryCsvWriter.Write(path, t.GetSummary());
            var lines = File.ReadAllLines(path);
            Assert.Equal(SummaryCsvWriter.Header, lines[0].TrimStart('﻿'));
            Assert.Contains("3.000", lines[1]);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
