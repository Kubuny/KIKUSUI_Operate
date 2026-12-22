using System.Globalization;
using System.Text;

namespace KikusuiLog.Core;

public static class SummaryCsvWriter
{
    public const string Header = "segment,label,start_s,end_s,duration_s,samples,mean_power_W,max_power_W,min_power_W,energy_J,energy_Wh";

    public static string GetSummaryPath(string csvPath) =>
        Path.ChangeExtension(csvPath, null) + ".summary.csv";

    public static void Write(string path, IReadOnlyList<SegmentStats> segments)
    {
        var inv = CultureInfo.InvariantCulture;
        using var w = new StreamWriter(path, false, new UTF8Encoding(true)) { NewLine = "\r\n" };
        w.WriteLine(Header);
        foreach (var s in segments)
        {
            w.WriteLine(string.Join(',',
                s.Index.ToString(inv),
                CsvLogWriter.Escape(s.Label),
                s.StartSeconds.ToString("F3", inv),
                s.EndSeconds.ToString("F3", inv),
                s.DurationSeconds.ToString("F3", inv),
                s.Samples.ToString(inv),
                s.MeanPowerW.ToString("F4", inv),
                s.MaxPowerW.ToString("F4", inv),
                s.MinPowerW.ToString("F4", inv),
                s.EnergyJoules.ToString("F3", inv),
                s.EnergyWattHours.ToString("F6", inv)));
        }
    }
}
