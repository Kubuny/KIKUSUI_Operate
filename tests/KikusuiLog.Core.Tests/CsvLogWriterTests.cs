using System.Globalization;
using System.Text;
using KikusuiLog.Core;

namespace KikusuiLog.Core.Tests;

public class CsvLogWriterTests : IDisposable
{
    private readonly string _tempDir;

    public CsvLogWriterTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "KikusuiLogTests_" + Guid.NewGuid());
        Directory.CreateDirectory(_tempDir);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }

    private static readonly DateTimeOffset StartedAt = new(2026, 8, 28, 13, 45, 12, TimeSpan.FromHours(9));

    [Fact]
    public void File_HasUtf8Bom()
    {
        string path;
        using (var writer = new CsvLogWriter(_tempDir, "pmx_log", StartedAt, false, "IDN", "host:5025", 500))
        {
            path = writer.FilePath;
        }

        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length >= 3);
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);
    }

    [Fact]
    public void Lines_UseCrLf()
    {
        string path;
        using (var writer = new CsvLogWriter(_tempDir, "pmx_log", StartedAt, false, "IDN", "host:5025", 500))
        {
            path = writer.FilePath;
            writer.WriteSample(new Sample(StartedAt, 0.5, 12.0, 2.0, DeviceStatus.Unknown));
        }

        var raw = File.ReadAllText(path, Encoding.UTF8);
        Assert.Contains("\r\n", raw);
        Assert.DoesNotContain("\r\r\n", raw);
    }

    [Fact]
    public void Header_MatchesSpec()
    {
        string path;
        using (var writer = new CsvLogWriter(_tempDir, "pmx_log", StartedAt, false, "IDN", "host:5025", 500))
        {
            path = writer.FilePath;
        }

        var lines = File.ReadAllLines(path, Encoding.UTF8);
        Assert.Equal("timestamp,elapsed_s,voltage_V,current_A,power_W,mode,output,alarm,energy_J,energy_Wh,marker", lines[0]);
    }

    [Fact]
    public void MetaComments_CanBeToggled()
    {
        string withComments;
        using (var writer = new CsvLogWriter(_tempDir, "with", StartedAt, true, "IDN", "host:5025", 500))
        {
            withComments = writer.FilePath;
        }

        string withoutComments;
        using (var writer = new CsvLogWriter(_tempDir, "without", StartedAt, false, "IDN", "host:5025", 500))
        {
            withoutComments = writer.FilePath;
        }

        var withLines = File.ReadAllLines(withComments, Encoding.UTF8);
        var withoutLines = File.ReadAllLines(withoutComments, Encoding.UTF8);

        Assert.StartsWith("#", withLines[0]);
        Assert.False(withoutLines[0].StartsWith('#'));
    }

    [Fact]
    public void Values_UseInvariantCulture_EvenUnderGermanLocale()
    {
        var original = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");

            string path;
            using (var writer = new CsvLogWriter(_tempDir, "pmx_log", StartedAt, false, "IDN", "host:5025", 500))
            {
                path = writer.FilePath;
                writer.WriteSample(new Sample(StartedAt, 1.5, 12.3456, 2.1, DeviceStatus.Unknown));
            }

            var lines = File.ReadAllLines(path, Encoding.UTF8);
            Assert.Contains("12.3456", lines[1]);
            Assert.DoesNotContain("12,3456", lines[1]);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void DuplicateFileName_GetsSuffixed()
    {
        using var writer1 = new CsvLogWriter(_tempDir, "pmx_log", StartedAt, false, "IDN", "host:5025", 500);
        using var writer2 = new CsvLogWriter(_tempDir, "pmx_log", StartedAt, false, "IDN", "host:5025", 500);

        Assert.NotEqual(writer1.FilePath, writer2.FilePath);
        Assert.EndsWith("_1.csv", writer2.FilePath);
    }

    [Fact]
    public void File_IsReadableByAnotherHandle_WhileWriterOpen()
    {
        using var writer = new CsvLogWriter(_tempDir, "pmx_log", StartedAt, false, "IDN", "host:5025", 500);
        writer.WriteSample(new Sample(StartedAt, 0.1, 1.0, 1.0, DeviceStatus.Unknown));

        using var readStream = new FileStream(writer.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(readStream, Encoding.UTF8);
        var content = reader.ReadToEnd();

        Assert.Contains("1.0000", content);
    }

    [Fact]
    public void WriteSample_IsFlushedImmediately()
    {
        using var writer = new CsvLogWriter(_tempDir, "pmx_log", StartedAt, false, "IDN", "host:5025", 500);
        writer.WriteSample(new Sample(StartedAt, 0.1, 3.3, 1.1, DeviceStatus.Unknown));

        using var readStream = new FileStream(writer.FilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new StreamReader(readStream, Encoding.UTF8);
        var lines = reader.ReadToEnd().Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

        Assert.Equal(2, lines.Length);
        Assert.Contains("3.3000", lines[1]);
    }
}
