using System.Text;

namespace Consolette;

/// <summary>
/// A text with Markdown that still grows. What cannot change any more is written into the normal output, so it scrolls away like every
/// other text. Only the last block is drawn again and again.
/// </summary>
internal sealed class MarkdownStream : IDisposable
{
    private readonly Lock _gate = new();
    private readonly StringBuilder _all = new();
    private readonly MarkdownParser _parser = new();
    private readonly MarkdownStyle _style;
    private readonly UiOutput _output;
    private readonly LiveStage? _stage;
    private readonly Part _part;
    private readonly List<string> _lines = []; // whole lines that are not in the normal output yet
    private string _open = string.Empty;       // the line that is not finished
    private TextBlock? _before;                // the last block above: it decides about the empty row between them
    private bool _news, _ended;

    // The rows of the last picture, they stay the same until something comes.
    private List<Row> _rows = [];
    private int _width = -1, _widest;

    public MarkdownStream(UiOutput output, MarkdownStyle style)
    {
        // A frame around the text and the numbers of the headings need the whole text.
        (_output, _style) = (output, style with { Frame = null, Numbered = false });
        _part = new Part(this);
        _stage = output.Stage;
        _stage?.Begin(_part, output);
    }

    /// <summary>Everything that has come.</summary>
    public string Text
    {
        get
        {
            lock (_gate) return _all.ToString();
        }
    }

    public void Add(string? piece)
    {
        if (string.IsNullOrEmpty(piece)) return;
        lock (_gate)
        {
            _all.Append(piece);
            _open += piece;
            _width = -1;
            int end = _open.LastIndexOf('\n');
            if (end < 0) return;
            _lines.AddRange(CodeText.Clean(_open[..end]).Split('\n')); // empty lines count
            _open = _open[(end + 1)..];
            _news = true;
        }

        if (_stage is null) MoveUp();
    }

    /// <summary>Ends it. The last block stays below the others.</summary>
    public void Dispose()
    {
        if (_ended) return;
        _ended = true;
        if (_stage is not null) _stage.End(_part, width => RowsOf(width, isLast: true));
        else if (_lines.Count > 0 || _open.Length > 0) _output.Print(new Piece(width => RowsOf(width, isLast: true)));
    }

    /// <summary>Writes all blocks that are finished. The last one never is, because the next line can belong to it.</summary>
    private void MoveUp()
    {
        List<TextBlock> done;
        TextBlock? before;
        lock (_gate)
        {
            if (!_news) return;
            _news = false;
            (List<TextBlock> blocks, int start) = _parser.ReadFinished(_lines);
            if (start == 0) return;
            _lines.RemoveRange(0, start);
            (done, before, _width) = (blocks, _before, -1);
            if (done.Count == 0) return;
            _before = done[^1];
        }

        _output.Print(new Piece(width =>
        {
            List<Row> rows = Markdown.After(before, done, width, _style, _widest);
            _widest = Math.Max(_widest, RowKit.Widest(rows));
            return rows;
        }));
    }

    private List<Row> RowsOf(int width, bool isLast)
    {
        lock (_gate)
        {
            if (_width == width && !isLast) return _rows;
            List<string> lines = [.. _lines, .. CodeText.Lines(CodeText.Clean(isLast || IsInCode() ? _open : Closed(_open)))];
            _width = width;
            return _rows = Markdown.After(_before, _parser.Read(lines), width, _style, _widest);
        }
    }

    /// <summary>
    /// The open line with the signs that are still missing at its end, so that a word does not first show its stars and becomes bold
    /// later.
    /// </summary>
    private static string Closed(string line)
    {
        if (IsFence(line)) return line;
        if (line.AsSpan().Count('`') % 2 == 1) line = line[^1] == '`' ? line[..^1] : line + "`";
        if (line.AsSpan().Count("**") % 2 == 1) return line.EndsWith("**", StringComparison.Ordinal) ? line[..^2] : line.TrimEnd('*', ' ') + "**";
        return line.EndsWith('*') && (line.Length == 1 || line[^2] == ' ') ? line[..^1] : line;
    }

    private bool IsInCode() => _lines.Count(IsFence) % 2 == 1;

    private static bool IsFence(string line) => line.AsSpan().TrimStart() is var text && (text.StartsWith("```") || text.StartsWith("~~~"));

    private sealed class Part(MarkdownStream stream) : LivePart
    {
        internal override TabState Tab => new(TabState.Moving, 0);

        internal override List<Row> Rows(int width, int height)
        {
            // Here, and not when a piece comes: so the finished text goes up in the same picture that shows the rest without it.
            stream.MoveUp();
            bool isEmpty;
            lock (stream._gate) isEmpty = stream._all.Length == 0;
            if (isEmpty) return [SpinnerStyles.Dots.Row(LiveStage.Moment ?? default, ThemeManager.Current)];
            List<Row> rows = stream.RowsOf(width, isLast: false);
            return rows.Count <= height ? rows : rows.GetRange(rows.Count - height, height); // the end is what is new
        }
    }

    private sealed class Piece(Func<int, List<Row>> layout) : UiBlock<Piece>
    {
        private protected override List<Row> Layout(int width, UiTheme theme) => layout(width);
    }
}
