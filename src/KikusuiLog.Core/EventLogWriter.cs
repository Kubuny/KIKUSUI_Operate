using System.Globalization;
using System.Text;

namespace KikusuiLog.Core;

public sealed class EventLogWriter : IDisposable
{
    private readonly StreamWriter _writer;

    public string FilePath { get; }

    public EventLogWriter(string csvFilePath)
    {
        var dir = Path.GetDirectoryName(csvFilePath);
        var baseName = Path.GetFileNameWithoutExtension(csvFilePath);
        FilePath = Path.Combine(string.IsNullOrEmpty(dir) ? "." : dir, baseName + ".events.txt");

        var stream = new FileStream(FilePath, FileMode.Create, FileAccess.Write, FileShare.Read);
        _writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true))
        {
            NewLine = "\r\n",
        };
    }

    public void Log(string message, DateTimeOffset? at = null)
    {
        var ts = (at ?? DateTimeOffset.Now).ToString("HH:mm:ss", CultureInfo.InvariantCulture);
        _writer.WriteLine($"{ts} {message}");
        _writer.Flush();
    }

    public void Dispose()
    {
        _writer.Dispose();
    }
}
