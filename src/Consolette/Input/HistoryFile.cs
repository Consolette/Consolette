using System.Text;

namespace Consolette;

/// <summary>
/// The older answers of a question in a file that only the user can read, one in each line. A history is a help and not data: when the file
/// cannot be read or written, the question works without it.
/// </summary>
internal sealed class HistoryFile
{
    /// <summary>So many answers are kept. The file may have twice as many before it is made shorter.</summary>
    private const int Most = 500;

    private readonly string _name, _path;
    private List<string>? _answers;
    private int _lines;

    /// <param name="name">A name, or the path of a file.</param>
    public HistoryFile(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        _name = name;
        _path = name.AsSpan().ContainsAny('/', '\\') ? Path.GetFullPath(name) : Path.Combine(Folder, FileName(name));
        IsKept = UI.TestKeys is null || name.AsSpan().ContainsAny('/', '\\');
    }

    /// <summary>
    /// The data folder of the user: ~/Library/Application Support, ~/.local/share or AppData\Local. XDG_DATA_HOME takes its place, on macOS too,
    /// so a test of a program does not write into the folder of a person.
    /// </summary>
    private static string Folder => Path.Combine(
        Environment.GetEnvironmentVariable("XDG_DATA_HOME") is { Length: > 0 } own && Path.IsPathRooted(own) ? own
            : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify), "Consolette", "history");

    /// <summary>A test of a program must not see the answers of a person, and must not leave its own ones.</summary>
    private bool IsKept { get; }

    /// <summary>The answers, the newest last. Who sits at the other end of a connection does not see the ones of others, so there is no file for them.</summary>
    public IList<string> Answers => Visitor.Now?.History(_name) ?? (_answers ??= Read());

    public void Add(string answer)
    {
        IList<string> answers = Answers;
        if (answers.Count > 0 && answers[^1] == answer) return;
        answers.Add(answer);
        if (answers.Count > Most) answers.RemoveAt(0);
        if (IsKept && Visitor.Now is null) Write(answer);
    }

    private static string FileName(string name)
    {
        char[] bad = Path.GetInvalidFileNameChars();
        return string.Create(name.Length, name, (span, text) =>
        {
            for (int i = 0; i < span.Length; i++) span[i] = bad.Contains(text[i]) ? '_' : text[i];
        }).Trim('.') + ".txt";
    }

    private List<string> Read()
    {
        try
        {
            if (!IsKept || !File.Exists(_path)) return [];
            string[] lines = File.ReadAllLines(_path);
            _lines = lines.Length;
            return [.. lines.Skip(lines.Length - Most).Where(line => line.Length > 0).Select(Unfold)];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    /// <summary>Adds one line, so two programs that run at the same time do not take away the answers of each other.</summary>
    private void Write(string answer)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            if (++_lines > Most * 2)
            {
                string other = _path + ".new";
                File.Delete(other);
                using (StreamWriter all = Open(other)) foreach (string one in _answers!) all.Write(Fold(one) + "\n");
                File.Move(other, _path, overwrite: true);
                _lines = _answers!.Count;
                return;
            }

            using StreamWriter end = Open(_path);
            end.Write(Fold(answer) + "\n");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // See above: the question goes on without it.
        }
    }

    private static StreamWriter Open(string path)
    {
        var options = new FileStreamOptions { Mode = FileMode.Append, Access = FileAccess.Write, Share = FileShare.ReadWrite };
        if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
        return new StreamWriter(path, new UTF8Encoding(false), options);
    }

    /// <summary>An answer with several lines becomes one line of the file.</summary>
    private static string Fold(string text) => text.Replace("\\", "\\\\").ReplaceLineEndings("\\n");

    private static string Unfold(string line)
    {
        if (!line.Contains('\\')) return line;
        var text = new StringBuilder(line.Length);
        for (int i = 0; i < line.Length; i++)
        {
            bool sign = line[i] == '\\' && i + 1 < line.Length;
            text.Append(!sign ? line[i] : line[++i] == 'n' ? '\n' : line[i]);
        }

        return text.ToString();
    }
}
