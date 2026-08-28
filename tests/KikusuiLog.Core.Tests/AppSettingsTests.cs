using KikusuiLog.Core;

namespace KikusuiLog.Core.Tests;

public class AppSettingsTests : IDisposable
{
    private readonly string _tempDir;

    public AppSettingsTests()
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

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var path = Path.Combine(_tempDir, "settings.json");
        var settings = new AppSettings
        {
            Host = "192.168.0.10",
            Port = 5025,
            IntervalMs = 250,
            FilePrefix = "test_log",
        };

        settings.Save(path);
        var loaded = AppSettings.Load(path);

        Assert.Equal("192.168.0.10", loaded.Host);
        Assert.Equal(5025, loaded.Port);
        Assert.Equal(250, loaded.IntervalMs);
        Assert.Equal("test_log", loaded.FilePrefix);
    }

    [Fact]
    public void Load_ReturnsDefaults_WhenFileMissing()
    {
        var path = Path.Combine(_tempDir, "does_not_exist.json");
        var loaded = AppSettings.Load(path);

        Assert.Equal(5025, loaded.Port);
        Assert.Equal(500, loaded.IntervalMs);
    }

    [Fact]
    public void Load_ReturnsDefaults_WhenFileIsCorrupted()
    {
        var path = Path.Combine(_tempDir, "corrupt.json");
        File.WriteAllText(path, "{ this is not valid json ");

        var loaded = AppSettings.Load(path);

        Assert.Equal(5025, loaded.Port);
    }
}
