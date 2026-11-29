using System.Globalization;
using System.IO;
using IptvOs.StbEmulator.Core.Diagnostics;

namespace IptvOs.StbEmulator.App;

/// <summary>
/// The app's log file. Every line passes through the <see cref="Redactor"/>,
/// so logs can be attached to bug reports and CI artefacts.
/// </summary>
internal sealed class AppLog : IDisposable
{
    private readonly object _lock = new();
    private readonly StreamWriter? _writer;
    private readonly Redactor _redactor;

    public AppLog(string path, Redactor redactor)
    {
        _redactor = redactor;
        Path = path;
        try
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
            _writer = new StreamWriter(new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read)) { AutoFlush = true };
        }
        catch (IOException)
        {
            _writer = null; // a second instance holds the file; log to the debugger only
        }
        catch (UnauthorizedAccessException)
        {
            _writer = null;
        }
    }

    public string Path { get; }

    public Redactor Redactor => _redactor;

    public void Write(string category, string text)
    {
        var line = DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture) + " [" + category + "] " + _redactor.Redact(text);
        System.Diagnostics.Debug.WriteLine(line);
        lock (_lock)
        {
            _writer?.WriteLine(line);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _writer?.Dispose();
        }
    }
}
