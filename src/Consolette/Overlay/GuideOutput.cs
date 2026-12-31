using System.Globalization;
using Consolette.Rendering;

namespace Consolette;

/// <summary>What a row of a guide is. It decides the sign at the left side.</summary>
internal enum GuideRow
{
    Title,
    Text,
    Here,
    Done,
    Cancelled,
    Last,
    Below,
}

/// <summary>
/// The output while a guide runs. Everything that is written gets the line of the guide at its left side: questions, tables, spinners and
/// plain text. The rest of the library does not know about it, it only sees a window that is a little narrower.
/// </summary>
internal sealed class GuideOutput : UiOutput
{
    /// <summary>What two outputs of the same guide share.</summary>
    private sealed class Memory
    {
        public int Number = 1;
        public bool InLine, IsSpace;
    }

    private readonly Memory _memory;

    public GuideOutput(UiOutput below, GuideStyle look) : this(below, look, new Memory())
    {
    }

    private GuideOutput(UiOutput below, GuideStyle look, Memory memory) => (Below, Style, _memory) = (below, look, memory);

    /// <summary>The same guide on another output, for questions of a program whose output is a file.</summary>
    public GuideOutput On(UiOutput other) => new(other, Style, _memory);

    public UiOutput Below { get; }

    /// <summary>The output itself, when there is a guide on it.</summary>
    public static UiOutput Without(UiOutput output) => output is GuideOutput guide ? Without(guide.Below) : output;

    public GuideStyle Style { get; }

    public override bool IsInteractive => Below.IsInteractive;

    internal override bool IsConsole => Below.IsConsole;

    internal override bool TakesCodes => Below.TakesCodes;

    public override ColorMode Colors => Below.Colors;

    public override TimeProvider Clock => Below.Clock;

    internal override string? Copied { get => Below.Copied; set => Below.Copied = value; }

    internal override bool CanCopy => Below.CanCopy;

    internal override WindowTitle? Title => Below.Title;

    internal override void WriteUnseen(ReadOnlySpan<byte> code) => Below.WriteUnseen(code);

    internal override LiveStage? OwnStage => Below.OwnStage;

    internal override UiOutput Here => Below.Here is var below && ReferenceEquals(below, Below) ? this : On(below);

    internal override UiOutput ForPeople => Below.ForPeople is var below && ReferenceEquals(below, Below) ? this : On(below);

    internal override bool TakesData(UiComponent component) => Below.TakesData(component);

    internal override bool HasCursor => Below.HasCursor;

    public override (int Width, int Height) Size => (Math.Max(1, Below.Width - Inset), Below.Size.Height);

    internal override int Inset => (Below.Width < 12 || UI.Plain ? 0 : Style.Numbers ? 4 : 2) + Below.Inset;

    private int Own => Inset - Below.Inset;

    // ------------------------------------------------------------------ the line

    /// <summary>The rows with the line at the left side.</summary>
    public List<Row> With(List<Row> rows, GuideRow kind)
    {
        UiTheme theme = ThemeManager.Current;
        _memory.IsSpace = false;
        bool ascii = Style.Ascii || theme.Glyphs == ThemeGlyphs.Ascii;
        if (ascii) rows = rows.ConvertAll(RowKit.ToAscii);
        if (Own == 0) return rows;
        return [.. rows.Select((row, i) =>
        {
            Row sign = Sign(i == 0 ? kind : kind is GuideRow.Last ? GuideRow.Below : kind is GuideRow.Here ? GuideRow.Here : GuideRow.Text, i == 0, theme);
            return (ascii ? RowKit.ToAscii(sign) : sign).Put(row);
        })];
    }

    private Row Sign(GuideRow kind, bool first, UiTheme theme)
    {
        UiStyle line = theme.BorderStyle, main = Style.Tone.Style(theme).Bold(false);
        if (kind == GuideRow.Below) return RowKit.Of(RowKit.Space(Own), default);
        if (kind == GuideRow.Text || !first) return Place(Style.Line, kind == GuideRow.Here ? main : line);
        if (Style.Numbers && kind is GuideRow.Here or GuideRow.Done or GuideRow.Cancelled)
        {
            string number = _memory.Number.ToString(CultureInfo.InvariantCulture).PadLeft(2) + " ";
            UiColor back = kind == GuideRow.Here ? main.Foreground : kind == GuideRow.Done ? theme.Surface : theme.Error;
            return RowKit.Of(number, kind == GuideRow.Done ? theme.MutedStyle.On(back) : RowKit.Filled(back).Bold()).Put(" ", default);
        }

        return kind switch
        {
            GuideRow.Title => Place(Style.First, main),
            GuideRow.Here => Place(Style.Here, main.Bold()),
            GuideRow.Cancelled => Place(Style.DoneMark.Length > 0 ? Style.Done : "✗", Style.DoneMark.Length > 0 ? line : theme.ErrorStyle),
            GuideRow.Done => Place(Style.Done, Style.DoneMark.Length > 0 ? line : theme.SuccessStyle.Bold(false)),
            _ => Place(Style.Last, main),
        };
    }

    private Row Place(string sign, UiStyle style) => Style.Numbers ? RowKit.Of(" ", default).Put(sign, style).Put("  ", default) : RowKit.Of(sign, style).Put(" ", default);

    /// <summary>The next question has the next number.</summary>
    public void Count() => _memory.Number++;

    /// <summary>A piece of the line without a text. Never two below each other.</summary>
    public void Space()
    {
        if (_memory.IsSpace) return;
        Write([[]], GuideRow.Text);
        _memory.IsSpace = true;
    }

    /// <summary>Writes rows with their sign.</summary>
    public void Write(List<Row> rows, GuideRow kind)
    {
        rows = With(rows, kind);
        var frame = ScreenBuffer.Create(Below.Width, rows.Count);
        TextLayout.Draw(frame, 0, 0, rows, rows.Count);
        Below.WriteFrame(frame);
    }

    internal override List<Row> Dress(List<Row> rows) => Below.Dress(With(rows, GuideRow.Text));

    // ------------------------------------------------------------------ everything that others write

    // Another program reads the data, so it stands without the line.
    internal override int Print(UiComponent component, bool wide = false) => TakesData(component) ? Below.Print(component, wide) : base.Print(component, wide);

    internal override void WriteFrame(ScreenBuffer frame, string before = "", byte[]? after = null)
    {
        List<Row> rows = With(RowKit.FromBuffer(frame), GuideRow.Text);
        var wide = ScreenBuffer.Create(Below.Width, rows.Count);
        TextLayout.Draw(wide, 0, 0, rows, rows.Count);
        Below.WriteFrame(wide, before, after);
    }

    internal override void WriteText(string text)
    {
        string line = string.Concat(Sign(GuideRow.Text, false, ThemeManager.Current).Select(s => s.Text));
        if (Style.Ascii) line = AsciiGlyphs.Map(line);
        _memory.IsSpace = false;
        var all = new System.Text.StringBuilder();
        for (int start = 0; start < text.Length;)
        {
            int end = text.IndexOf('\n', start) is >= 0 and var found ? found + 1 : text.Length;
            string part = text[start..end];
            start = end;
            if (!_memory.InLine) all.Append(Own == 0 ? string.Empty : part.Trim('\r', '\n').Length == 0 ? line.TrimEnd() : line);
            all.Append(part);
            _memory.InLine = !part.EndsWith('\n');
        }

        Below.WriteText(all.ToString());
    }

    internal override void WriteBytes(ReadOnlySpan<byte> bytes) => Below.WriteBytes(bytes);

    internal override void WriteRaw(ReadOnlySpan<byte> bytes) => Below.WriteRaw(bytes);

    // ------------------------------------------------------------------ questions

    /// <summary>The look of a question. In a guide the signs stand on the line, so the question has none of its own.</summary>
    public static PromptStyle Look(PromptStyle own)
    {
        if (UI.Output is not GuideOutput guide) return own;
        return guide.Style.AnswerBelow ? Under with { Ascii = own.Ascii || guide.Style.Ascii } : Beside with { Ascii = own.Ascii || guide.Style.Ascii };
    }

    private static readonly PromptStyle Beside = new() { Mark = "", DoneMark = "", CancelMark = "✗" };
    private static readonly PromptStyle Under = Beside with { Pointer = "" };
}

/// <summary>The place of a question in a guide: like every other question, with the line at its left side.</summary>
internal sealed class GuideRegion(GuideOutput guide) : PromptRegion(guide.Below)
{
    /// <summary>Short questions have their answers below each other.</summary>
    private const int AnswerColumn = 16;

    public override (int Width, int Height) Room => (guide.Width, Math.Max(1, guide.Size.Height - 1));

    public override void Show(List<Row> rows) => base.Show(guide.With(rows, GuideRow.Here));

    public override void ShowLast(IQuestion question, Row last, bool cancelled)
    {
        if (UI.Plain)
        {
            base.ShowLast(question, last, cancelled);
            return;
        }

        UiTheme theme = ThemeManager.Current;
        GuideStyle look = guide.Style;
        int room = guide.Width;
        string mark = look.DoneMark.Length == 0 || room < 8 ? string.Empty : (cancelled ? "✗" : look.DoneMark) + " ";
        Row name = RowKit.Of(mark, cancelled ? theme.ErrorStyle : theme.SuccessStyle).Put(question.Label(theme));
        Row answer = cancelled ? RowKit.Of(Said("cancelled"), theme.MutedStyle) : question.ShowAnswer(theme);

        List<Row> rows = [];
        int column = Math.Max(AnswerColumn, name.Columns() + 2);
        if (!look.AnswerBelow && column + answer.Columns() <= room)
        {
            rows.Add(name.Pad(column).Put(answer));
        }
        else
        {
            int indent = CharacterWidth.Width(mark);
            Row sign = RowKit.Of(mark, cancelled ? theme.ErrorStyle : theme.SuccessStyle);
            int inner = Math.Max(1, room - indent);
            rows.AddRange(TextLayout.Wrap(question.Label(theme), inner).Select((row, i) => (i == 0 ? sign : RowKit.Of(RowKit.Space(indent), default)).Put(row)));
            rows.AddRange(TextLayout.Wrap(answer, inner).Select(row => RowKit.Of(RowKit.Space(indent), default).Put(row)));
        }

        base.Show(guide.With(rows, cancelled ? GuideRow.Cancelled : GuideRow.Done));
        guide.Count();
    }
}
