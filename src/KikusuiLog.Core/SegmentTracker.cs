namespace KikusuiLog.Core;

public sealed record SegmentStats(
    int Index,
    string Label,
    double StartSeconds,
    double EndSeconds,
    int Samples,
    double MeanPowerW,
    double MaxPowerW,
    double MinPowerW,
    double EnergyJoules)
{
    public double DurationSeconds => EndSeconds - StartSeconds;
    public double EnergyWattHours => EnergyJoules / 3600.0;
}

/// <summary>
/// 電力を台形則で積算してエネルギー(J)を求め、マーカーごとの区間統計を集計する。
/// マーカー付きサンプルは新しい区間の先頭になる(直前までの間隔は前の区間に属する)。
/// </summary>
public sealed class SegmentTracker
{
    private sealed class Acc
    {
        public string Label = "";
        public double Start;
        public double End;
        public int Samples;
        public double Max = double.MinValue;
        public double Min = double.MaxValue;
        public double Energy;
    }

    private readonly List<Acc> _segments = new();
    private double _prevElapsed;
    private double _prevPower;
    private bool _hasPrev;

    public double TotalEnergyJoules { get; private set; }

    /// <summary>サンプルを追加し、そのサンプル時点の積算エネルギー(J)を返す。</summary>
    public double Add(double elapsedSeconds, double powerW, string marker)
    {
        double dE = 0;
        if (_hasPrev)
        {
            var dt = Math.Max(0, elapsedSeconds - _prevElapsed);
            dE = (_prevPower + powerW) / 2.0 * dt;
        }

        TotalEnergyJoules += dE;

        var startsNew = _segments.Count == 0 || !string.IsNullOrEmpty(marker);
        if (startsNew)
        {
            if (_segments.Count > 0)
            {
                // 直前の間隔の分は前の区間に含める。
                var last = _segments[^1];
                last.Energy += dE;
                last.End = elapsedSeconds;
            }

            _segments.Add(new Acc
            {
                Label = _segments.Count == 0 && string.IsNullOrEmpty(marker) ? "start" : marker,
                Start = elapsedSeconds,
                End = elapsedSeconds,
            });
        }
        else
        {
            var cur = _segments[^1];
            cur.Energy += dE;
            cur.End = elapsedSeconds;
        }

        var seg = _segments[^1];
        seg.Samples++;
        seg.Max = Math.Max(seg.Max, powerW);
        seg.Min = Math.Min(seg.Min, powerW);

        _prevElapsed = elapsedSeconds;
        _prevPower = powerW;
        _hasPrev = true;
        return TotalEnergyJoules;
    }

    public IReadOnlyList<SegmentStats> GetSummary()
    {
        var result = new List<SegmentStats>(_segments.Count);
        for (var i = 0; i < _segments.Count; i++)
        {
            var s = _segments[i];
            var duration = s.End - s.Start;
            var mean = duration > 0 ? s.Energy / duration : (s.Samples > 0 ? s.Max : 0);
            result.Add(new SegmentStats(i, s.Label, s.Start, s.End, s.Samples, mean, s.Max, s.Min, s.Energy));
        }

        return result;
    }
}
