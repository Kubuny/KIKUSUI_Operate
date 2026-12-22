using System.Text.Json;

namespace KikusuiLog.Core;

public sealed class AppSettings
{
    public string ConnectionMode { get; set; } = "USB";
    public string UsbResource { get; set; } = string.Empty;
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 5025;
    public string OutputFolder { get; set; } = DefaultOutputFolder();
    public string FilePrefix { get; set; } = "pmx_log";
    public int IntervalMs { get; set; } = 500;
    public string ChartWindow { get; set; } = "1min";
    public bool WriteMetaComments { get; set; } = true;
    public bool WriteStatusColumns { get; set; } = true;
    public bool AutoReconnect { get; set; } = true;
    public bool AutoMode { get; set; } = true;
    public bool ShowVoltage { get; set; } = true;
    public bool ShowCurrent { get; set; } = true;
    public int WindowX { get; set; } = -1;
    public int WindowY { get; set; } = -1;
    public int WindowWidth { get; set; } = 900;
    public int WindowHeight { get; set; } = 960;

    private static string DefaultOutputFolder() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "PMXログ");

    public static string GetDefaultSettingsPath()
    {
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KikusuiLog");
        return Path.Combine(dir, "settings.json");
    }

    public static AppSettings Load() => Load(GetDefaultSettingsPath());

    public static AppSettings Load(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return new AppSettings();
            }
            var json = File.ReadAllText(path);
            return JsonSerializer.Deserialize<AppSettings>(json) ?? new AppSettings();
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save() => Save(GetDefaultSettingsPath());

    public void Save(string path)
    {
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
        var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, json);
    }
}
