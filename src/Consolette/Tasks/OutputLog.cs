using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The lines that some work writes, for example another program. While it runs the last ones stand below its title in a quiet
/// color, and when it fails all of them are shown.
/// </summary>
internal sealed class OutputLog
{
    /// <summary>The rows of a picture that moves.</summary>
    public const int Few = 5;

    private const int Most = 10_000;

    private readonly Lock _gate = new();
    private readonly Queue<string> _lines = new();
    private long _lost;

    public bool IsEmpty
    {
        get
        {
            lock (_gate) return _lines.Count == 0;
        }
    }

    /// <summary>Adds one or more lines. A program that writes over its own line with "\r" shows only the last text there.</summary>
    public void Add(StyledLine? line)
    {
        string? text = line is null || line.IsPlain ? line?.Source : ScreenText.Ansi(line.Row(ThemeManager.Current, default), ColorMode.TrueColor);
        if (string.IsNullOrEmpty(text)) return;
        lock (_gate)
        {
            foreach (string part in text.TrimEnd('\r', '\n').Split('\n'))
            {
                ReadOnlySpan<char> row = part.AsSpan().TrimEnd('\r');
                _lines.Enqueue(row[(row.LastIndexOf('\r') + 1)..].TrimEnd().ToString());
                if (_lines.Count <= Most) continue;
                _lines.Dequeue();
                _lost++;
            }
        }
    }

    public void Clear()
    {
        lock (_gate)
        {
            _lines.Clear();
            _lost = 0;
        }
    }

    /// <summary>The last lines that say something, without their colors.</summary>
    public List<Row> Tail(int rows, int width, UiTheme theme)
    {
        var last = new List<string>(Few);
        lock (_gate)
        {
            // Empty lines are left out, so a few more are looked at.
            foreach (string line in _lines.Skip(_lines.Count - Few * 4))
            {
                if (WorkText.LastLine(line) is { Length: > 0 } text) last.Add(text);
            }
        }

        int first = Math.Max(0, last.Count - Math.Max(0, rows));
        return [.. last.Skip(first).Select(line => RowKit.Of(line, theme.MutedStyle).Cut(Math.Max(1, width)))];
    }

    /// <summary>All lines, with the colors that the program gave them.</summary>
    public List<Row> All(int width)
    {
        string text;
        long lost;
        lock (_gate) (text, lost) = (string.Join('\n', _lines), _lost);
        if (text.Length == 0) return [];
        List<Row> rows = new AnsiText(text).RowsFor(Math.Max(1, width));
        if (lost > 0) rows.Insert(0, RowKit.Of(Said($"… {WorkText.Count(lost)} lines before"), ThemeManager.Current.MutedStyle));
        return rows;
    }

    /// <summary>All lines as a component, for a pipe or a file.</summary>
    public UiComponent Whole(int indent) => new Lines(this, indent);

    private sealed class Lines(OutputLog log, int indent) : UiBlock<Lines>
    {
        private protected override List<Row> Layout(int width, UiTheme theme) => log.All(width - indent).Indented(indent);
    }
}

/// <summary>A small helper for rows below a title.</summary>
internal static class OutputRows
{
    /// <summary>The rows with blanks in front of them. Empty rows stay empty.</summary>
    public static List<Row> Indented(this List<Row> rows, int columns) =>
        columns <= 0 ? rows : rows.ConvertAll(row => row.Count == 0 ? row : RowKit.Of(RowKit.Space(columns), default).Put(row));
}
