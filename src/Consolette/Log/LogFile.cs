using System.Text;

namespace Consolette;

/// <summary>A file that gets the lines of a log too, at its end. Several threads can write into it, and other programs too.</summary>
internal sealed class LogFile : IDisposable
{
    private static readonly LogStyle Lines = LogStyles.Columns with { Time = "yyyy-MM-dd HH:mm:ss.fff", StackLines = 20 };

    private readonly Lock _gate = new();
    private readonly FileStream _file;
    private readonly LogStyle _style;
    private bool _failed;

    public LogFile(string path, LogKind least, LogStyle? style)
    {
        string full = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        // The system gets every line at once, so a program that is stopped loses nothing.
        _file = new FileStream(full, new FileStreamOptions { Mode = FileMode.OpenOrCreate, Access = FileAccess.Write, Share = FileShare.ReadWrite | FileShare.Delete, BufferSize = 0 });
        FilePath = full;
        Least = least;
        _style = style ?? (Path.GetExtension(full).ToLowerInvariant() is ".json" or ".jsonl" or ".ndjson" ? LogStyles.Json : Lines);
    }

    public string FilePath { get; }

    public LogKind Least { get; }

    /// <summary>Writes an entry. Returns what went wrong, but only the first time: a full disk must not end the program or fill the screen.</summary>
    public Exception? Write(LogEntry entry, int categoryWidth)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(_style.Text(entry, categoryWidth).ReplaceLineEndings() + Environment.NewLine);
        lock (_gate)
        {
            try
            {
                _file.Seek(0, SeekOrigin.End); // it can be longer or shorter than after the last line
                _file.Write(bytes);
                _failed = false;
                return null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ObjectDisposedException)
            {
                if (_failed) return null;
                _failed = true;
                return e;
            }
        }
    }

    /// <summary>A log lives as long as the program, and the system closes the file at its end.</summary>
    public void Dispose()
    {
        lock (_gate) _file.Dispose();
    }
}
