using System.Globalization;
using System.Text;

namespace KikusuiLog.Core;

public sealed class CsvLogWriter : IDisposable
{
    private const string TimestampFormat = "yyyy-MM-dd'T'HH:mm:ss.fffzzz";

    private readonly StreamWriter _writer;

    public string FilePath { get; }

    public CsvLogWriter(
        string folder,
        string prefix,
        DateTimeOffset startedAt,
        bool writeMetaComments,
        string instrumentIdn,
        string endpoint,
        int intervalMs)
    {
        Directory.CreateDirectory(folder);
        FilePath = BuildUniquePath(folder, prefix, startedAt);

        var stream = new FileStream(FilePath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        _writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true))
        {
            NewLine = "\r\n",
        };

        if (writeMetaComments)
        {
            _writer.WriteLine("# PMX Logger 1.0.0");
            _writer.WriteLine($"# Instrument: {instrumentIdn}");
            _writer.WriteLine($"# Endpoint: {endpoint}");
            _writer.WriteLine($"# Started: {startedAt.ToString(TimestampFormat, CultureInfo.InvariantCulture)}");
            _writer.WriteLine($"# Interval_ms: {intervalMs}");
        }

        _writer.WriteLine("timestamp,elapsed_s,voltage_V,current_A,power_W,mode,output,alarm,energy_J,energy_Wh,marker");
        _writer.Flush();
    }

    public void WriteSample(Sample sample)
    {
        var line = string.Join(',',
            sample.Timestamp.ToString(TimestampFormat, CultureInfo.InvariantCulture),
            sample.ElapsedSeconds.ToString("F3", CultureInfo.InvariantCulture),
            sample.Voltage.ToString("F4", CultureInfo.InvariantCulture),
            sample.Current.ToString("F4", CultureInfo.InvariantCulture),
            sample.Power.ToString("F4", CultureInfo.InvariantCulture),
            sample.Status.ModeText,
            sample.Status.OutputText,
            sample.Status.AlarmText,
            sample.EnergyJoules.ToString("F3", CultureInfo.InvariantCulture),
            sample.EnergyWattHours.ToString("F6", CultureInfo.InvariantCulture),
            Escape(sample.Marker));

        _writer.WriteLine(line);
        _writer.Flush();
    }

    public static string Escape(string value)
    {
        if (value.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0)
        {
            return value;
        }

        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    public void Dispose()
    {
        _writer.Dispose();
    }

    private static string BuildUniquePath(string folder, string prefix, DateTimeOffset startedAt)
    {
        var baseName = $"{prefix}_{startedAt:yyyyMMdd_HHmmss}";
        var path = Path.Combine(folder, baseName + ".csv");
        var counter = 1;
        while (File.Exists(path))
        {
            path = Path.Combine(folder, $"{baseName}_{counter}.csv");
            counter++;
        }
        return path;
    }
}
