using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>
/// A cell with settings of its own: <c>table.Row(new TableCell("Total").Span(2).Right(), 120)</c>.
/// A plain value needs no cell object.
/// </summary>
[InterpolatedStringHandler]
public sealed partial class TableCell
{
    internal string Text { get; private set; } = string.Empty;
    internal UiComponent? Block { get; private set; }
    internal bool IsNumber { get; private set; }
    internal int Columns = 1;
    internal TextAlignment? Alignment;
    internal Tone Meaning;
    internal UiStyle? Own;
    private int _width = -1;
    private object? _value;
    private bool _open, _exact; // the column decides how the value is written; the text is the value, as the program has read it
    private int _decimals = -1;
    private string? _format;

    /// <summary>A cell with a text, a number or any other value.</summary>
    public TableCell(object? content) : this(content, null)
    {
    }

    /// <summary>A cell with a text: <c>new TableCell($"&lt;b&gt;{size:bytes}&lt;/&gt;").Span(2)</c>.</summary>
    public TableCell(StyledLine? text) : this(text?.AsValue, null)
    {
    }

    internal TableCell(object? content, string? format) => Fill(content, format);

    private void Fill(object? content, string? format)
    {
        if (content is Half small && UI.Values.Of(content) is null) content = (double)small;
        _value = content;
        if (content is UiComponent block)
        {
            Block = block;
            return;
        }

        if (content is not null && format is null && UI.Values.Of(content) is { } kind)
        {
            if (kind.IsRight) Alignment = TextAlignment.Right;
            Block = kind.Look(content);
            if (Block is not null) return;
        }

        IsNumber = ValueFormat.IsNumber(content) || content is TimeSpan;
        if (content is null) Meaning = Consolette.Tone.Muted;
        _open = format is null && content is IFormattable && UI.Values.Of(content) is null;
        Text = RowKit.Expand(RowKit.CellText(content, format));
    }

    /// <summary>True for a number or a date that has no format of its own.</summary>
    internal bool IsOpen => _open;

    /// <summary>The decimals that the number needs to keep its value.</summary>
    internal int Decimals => ValueFormat.DecimalsOf(_open ? _value : null);

    /// <summary>The number without its sign, or 0 for everything else.</summary>
    internal double Size => ValueFormat.SizeOf(_open ? _value : null);

    /// <summary>Writes the value again, in the way of its column.</summary>
    internal void Settle(int decimals, string? format)
    {
        if (!_open || (_decimals == decimals && _format == format)) return;
        (_decimals, _format) = (decimals, format);
        string? text = format is not null ? RowKit.CellText(_value, format) : _value switch
        {
            double number => ValueFormat.Aligned(number, decimals),
            float number => ValueFormat.Aligned(number, decimals),
            decimal exact => ValueFormat.Aligned(exact, decimals),
            _ => null,
        };
        if (text is not null) (Text, _width) = (RowKit.Expand(text), -1);
    }

    /// <summary>True when the text would break a table in Markdown.</summary>
    internal bool NeedsEscape => BreaksMarkdown(Block switch { null => Text, { AsText: { } line } => line.PlainText, _ => Block.ToText(WidestBlock) });

    /// <summary>True for a text with "|" or a line break.</summary>
    internal static bool BreaksMarkdown(string text) => text.AsSpan().IndexOfAny('|', '\n', '\r') >= 0;

    /// <summary>The same cell for a table in Markdown. A component becomes a text, and a wide cell a normal one.</summary>
    internal TableCell Escaped() =>
        new(Block switch { null => Escape(Text), { AsText: { } line } => line.Change(Escape), _ => Escape(Block.ToText(WidestBlock)) }) { Alignment = Alignment ?? (IsNumber ? TextAlignment.Right : null), Meaning = Meaning, Own = Own };

    internal static string Escape(string text) => text.Replace("|", "\\|").ReplaceLineEndings("<br>");

    internal static TableCell From(object? content, string? format = null) => (content as TableCell)?.Ready() ?? new TableCell(content, format);

    /// <summary>The same cell with another text, for numbers that must look exactly as they were written.</summary>
    internal TableCell WithText(string text)
    {
        (Text, _open, _exact) = (text, false, true);
        return this;
    }

    /// <summary>The same cell for another value, when its text is only one way to write it.</summary>
    internal TableCell WithValue(object value)
    {
        _value = value;
        return this;
    }

    /// <summary>Writes the value itself, and not how it looks.</summary>
    internal void WriteValue(DataWriter data)
    {
        if (_exact) data.Number(Text);
        else data.Value(_value);
    }

    /// <summary>The same cell with words instead of signs, for <see cref="UI.Plain"/>. A component in it does that by itself.</summary>
    internal TableCell InWords() => PlainRows.Of(Text) is var words && ReferenceEquals(words, Text) ? this : ((TableCell)MemberwiseClone()).WithWords(words);

    private TableCell WithWords(string words)
    {
        (Text, _open, _width) = (words, false, -1);
        return this;
    }

    /// <summary>The cell goes over several columns.</summary>
    public TableCell Span(int columns)
    {
        Columns = Math.Max(1, columns);
        return this;
    }

    /// <summary>Puts the content to the left side.</summary>
    public TableCell Left() => At(TextAlignment.Left);

    /// <summary>Puts the content into the middle.</summary>
    public TableCell Center() => At(TextAlignment.Center);

    /// <summary>Puts the content to the right side.</summary>
    public TableCell Right() => At(TextAlignment.Right);

    /// <summary>Colors the text by its meaning.</summary>
    public TableCell Tone(Tone tone)
    {
        Meaning = tone;
        return this;
    }

    /// <summary>Sets color and effects of the text. A background fills the whole cell.</summary>
    public TableCell Style(UiStyle style)
    {
        Own = style;
        return this;
    }

    private const int WidestBlock = 80;

    private TableCell At(TextAlignment alignment)
    {
        Alignment = alignment;
        return this;
    }

    /// <summary>The width in one row, at most <paramref name="limit"/>.</summary>
    internal int Natural(int limit)
    {
        // A component that takes all it gets would never end without a limit.
        if (Block is not null) return Block.Measure(Block.AsText is not null ? limit : Math.Min(limit, WidestBlock)).Width;
        if (_width < 0)
        {
            int width = 0;
            foreach (Range line in Text.AsSpan().Split('\n')) width = Math.Max(width, CharacterWidth.Width(Text[line]));
            _width = width;
        }

        return _width;
    }

    /// <summary>The width of the longest word: with less, words break inside. A number and its unit belong together.</summary>
    internal int LongestWord()
    {
        if (IsNumber && Block is null) return Natural(WidestBlock);
        string text = Block switch { null => Text, { AsText: { } line } => UI.Plain ? PlainRows.Of(line.PlainText) : line.PlainText, _ => string.Empty };
        if (Block is { AsText: null }) return Math.Min(8, Natural(80));
        int longest = 0;
        foreach (Range word in text.AsSpan().SplitAny(' ', '\n')) longest = Math.Max(longest, CharacterWidth.Width(text[word]));
        return longest;
    }

    /// <summary>The cell for a row that has one line: every line break is a blank. The cell itself stays as it is.</summary>
    internal TableCell InOneRow()
    {
        object? old = Block ?? (object)Text;
        object? one = Block is StyledLine line ? line.InOneRow() : old;
        if (Block is null && Text.AsSpan().ContainsAny('\r', '\n')) one = RowKit.OneRow(Text);
        return ReferenceEquals(one, old) ? this : new TableCell(one) { Alignment = Alignment, Columns = Columns, Meaning = Meaning, Own = Own };
    }

    /// <summary>True when the text stands in one row as it is.</summary>
    internal bool FitsPlain(int width) => Block is null && Natural(width) <= width && !Text.Contains('\n') && !Text.Contains('\t');
}
