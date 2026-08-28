using System.Drawing.Drawing2D;

namespace KikusuiLog.App;

public sealed class StripChartControl : Control
{
    private readonly List<(double T, double V, double I)> _points = new();
    private readonly System.Windows.Forms.Timer _renderTimer;
    private bool _dirty;
    private double _windowSeconds = 60;

    private static readonly Color VoltageColor = Color.FromArgb(0, 90, 200);
    private static readonly Color CurrentColor = Color.FromArgb(210, 40, 40);
    private static readonly Color GridColor = Color.FromArgb(225, 225, 225);

    public StripChartControl()
    {
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = Color.White;

        _renderTimer = new System.Windows.Forms.Timer { Interval = 50 };
        _renderTimer.Tick += (_, _) =>
        {
            if (_dirty)
            {
                _dirty = false;
                Invalidate();
            }
        };
        _renderTimer.Start();
    }

    /// <summary>表示するウィンドウ幅（秒）。0 以下なら全データを表示する。</summary>
    public double WindowSeconds
    {
        get => _windowSeconds;
        set
        {
            _windowSeconds = value;
            _dirty = true;
        }
    }

    public bool ShowVoltage { get; set; } = true;
    public bool ShowCurrent { get; set; } = true;

    public void AddSample(double elapsedSeconds, double voltage, double current)
    {
        _points.Add((elapsedSeconds, voltage, current));
        if (_points.Count > 200_000)
        {
            _points.RemoveRange(0, _points.Count - 200_000);
        }
        _dirty = true;
    }

    public void ClearData()
    {
        _points.Clear();
        Invalidate();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _renderTimer.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);

        if (_points.Count == 0)
        {
            DrawCenteredText(g, "データなし");
            return;
        }

        var latestT = _points[^1].T;
        var minT = _windowSeconds > 0 ? Math.Max(_points[0].T, latestT - _windowSeconds) : _points[0].T;

        var startIdx = LowerBound(minT);
        var count = _points.Count - startIdx;
        if (count <= 0)
        {
            DrawCenteredText(g, "データなし");
            return;
        }

        var visible = _points.GetRange(startIdx, count);
        var plotRect = GetPlotRect();
        if (plotRect.Width <= 4 || plotRect.Height <= 4)
        {
            return;
        }

        var decimated = Decimate(visible, plotRect.Width);

        var (vMin, vMax) = ComputeRange(decimated, useVoltage: true);
        var (iMin, iMax) = ComputeRange(decimated, useVoltage: false);

        var xMin = visible[0].T;
        var xMax = Math.Max(visible[^1].T, xMin + 0.001);

        g.SmoothingMode = SmoothingMode.None;
        DrawGrid(g, plotRect);

        g.SmoothingMode = SmoothingMode.AntiAlias;
        if (ShowVoltage)
        {
            DrawSeries(g, decimated, plotRect, xMin, xMax, vMin, vMax, p => p.V, VoltageColor);
        }
        if (ShowCurrent)
        {
            DrawSeries(g, decimated, plotRect, xMin, xMax, iMin, iMax, p => p.I, CurrentColor);
        }

        g.SmoothingMode = SmoothingMode.None;
        DrawAxes(g, plotRect, vMin, vMax, iMin, iMax);
        DrawLegend(g);
    }

    private int LowerBound(double t)
    {
        var lo = 0;
        var hi = _points.Count;
        while (lo < hi)
        {
            var mid = (lo + hi) / 2;
            if (_points[mid].T < t)
            {
                lo = mid + 1;
            }
            else
            {
                hi = mid;
            }
        }
        return lo;
    }

    private static List<(double T, double V, double I)> Decimate(List<(double T, double V, double I)> data, int pixelWidth)
    {
        var buckets = Math.Max(2, pixelWidth);
        if (data.Count <= buckets * 2)
        {
            return data;
        }

        var result = new List<(double, double, double)>(buckets * 2);
        var tMin = data[0].T;
        var tMax = data[^1].T;
        var bucketWidth = (tMax - tMin) / buckets;
        if (bucketWidth <= 0)
        {
            return data;
        }

        var idx = 0;
        for (var b = 0; b < buckets; b++)
        {
            var bEnd = tMin + (b + 1) * bucketWidth;
            (double T, double V, double I)? minP = null;
            (double T, double V, double I)? maxP = null;

            while (idx < data.Count && (b == buckets - 1 ? data[idx].T <= bEnd : data[idx].T < bEnd))
            {
                var p = data[idx];
                if (minP is null || p.V < minP.Value.V) minP = p;
                if (maxP is null || p.V > maxP.Value.V) maxP = p;
                idx++;
            }

            if (minP is not null) result.Add(minP.Value);
            if (maxP is not null && maxP.Value.T != minP!.Value.T) result.Add(maxP.Value);
        }
        return result;
    }

    private static (double Min, double Max) ComputeRange(List<(double T, double V, double I)> data, bool useVoltage)
    {
        var min = double.MaxValue;
        var max = double.MinValue;
        foreach (var p in data)
        {
            var v = useVoltage ? p.V : p.I;
            if (v < min) min = v;
            if (v > max) max = v;
        }
        if (min > max)
        {
            return (0, 1);
        }

        var span = max - min;
        var margin = span > 0 ? span * 0.1 : Math.Max(0.1, Math.Abs(max) * 0.1);
        var lo = Math.Min(0, min - margin);
        var hi = NiceCeiling(max + margin);
        if (hi <= lo)
        {
            hi = lo + 1;
        }
        return (lo, hi);
    }

    private static double NiceCeiling(double value)
    {
        if (value <= 0) return 1;
        var exp = Math.Floor(Math.Log10(value));
        var frac = value / Math.Pow(10, exp);
        var niceFrac = frac <= 1 ? 1 : frac <= 2 ? 2 : frac <= 5 ? 5 : 10;
        return niceFrac * Math.Pow(10, exp);
    }

    private Rectangle GetPlotRect()
    {
        const int leftMargin = 55;
        const int rightMargin = 55;
        const int topMargin = 24;
        const int bottomMargin = 24;
        return new Rectangle(
            leftMargin, topMargin,
            Math.Max(0, ClientSize.Width - leftMargin - rightMargin),
            Math.Max(0, ClientSize.Height - topMargin - bottomMargin));
    }

    private static void DrawGrid(Graphics g, Rectangle rect)
    {
        using var pen = new Pen(GridColor) { DashStyle = DashStyle.Dot };
        for (var i = 0; i <= 4; i++)
        {
            var y = rect.Top + rect.Height * i / 4;
            g.DrawLine(pen, rect.Left, y, rect.Right, y);
        }
        using var borderPen = new Pen(Color.FromArgb(150, 150, 150));
        g.DrawRectangle(borderPen, rect);
    }

    private static void DrawSeries(
        Graphics g, List<(double T, double V, double I)> data, Rectangle rect,
        double xMin, double xMax, double yMin, double yMax,
        Func<(double T, double V, double I), double> selector, Color color)
    {
        if (data.Count < 2)
        {
            return;
        }

        var points = new PointF[data.Count];
        var xSpan = Math.Max(xMax - xMin, 0.001);
        var ySpan = Math.Max(yMax - yMin, 0.001);

        for (var i = 0; i < data.Count; i++)
        {
            var x = rect.Left + (float)((data[i].T - xMin) / xSpan * rect.Width);
            var yVal = selector(data[i]);
            var y = rect.Bottom - (float)((yVal - yMin) / ySpan * rect.Height);
            points[i] = new PointF(x, y);
        }

        using var pen = new Pen(color, 1.6f);
        g.DrawLines(pen, points);
    }

    private static void DrawAxes(Graphics g, Rectangle rect, double vMin, double vMax, double iMin, double iMax)
    {
        using var font = new Font("Segoe UI", 8f);
        using var voltBrush = new SolidBrush(VoltageColor);
        using var currBrush = new SolidBrush(CurrentColor);

        for (var i = 0; i <= 4; i++)
        {
            var y = rect.Top + rect.Height * i / 4;
            var vLabel = (vMax - (vMax - vMin) * i / 4).ToString("0.0");
            var iLabel = (iMax - (iMax - iMin) * i / 4).ToString("0.00");

            var vSize = g.MeasureString(vLabel, font);
            g.DrawString(vLabel, font, voltBrush, rect.Left - vSize.Width - 4, y - vSize.Height / 2);

            g.DrawString(iLabel, font, currBrush, rect.Right + 4, y - font.Height / 2);
        }
    }

    private static void DrawLegend(Graphics g)
    {
        using var font = new Font("Segoe UI", 8f, FontStyle.Bold);
        using var voltBrush = new SolidBrush(VoltageColor);
        using var currBrush = new SolidBrush(CurrentColor);
        g.DrawString("● 電圧 [V]", font, voltBrush, 4, 2);
        g.DrawString("● 電流 [A]", font, currBrush, 90, 2);
    }

    private void DrawCenteredText(Graphics g, string text)
    {
        using var font = new Font("Segoe UI", 10f);
        using var brush = new SolidBrush(Color.Gray);
        var size = g.MeasureString(text, font);
        g.DrawString(text, font, brush,
            (ClientSize.Width - size.Width) / 2,
            (ClientSize.Height - size.Height) / 2);
    }
}
