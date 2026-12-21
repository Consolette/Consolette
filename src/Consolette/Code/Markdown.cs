using System.Globalization;

namespace Consolette;

/// <summary>
/// Shows text that is written in Markdown: headings, lists, tasks, quotes, tables, code, links. Every text works, also an
/// unfinished one. <c>new Markdown(text)</c> or <c>UI.Markdown(text)</c>.
/// </summary>
public sealed partial class Markdown : UiBlock<Markdown>
{
    private readonly Lock _gate = new();
    private string _text;
    private List<TextBlock>? _blocks;
    private MarkdownStyle _style = MarkdownStyles.Page;
    private bool _addresses;

    /// <summary>Shows a text. More can be added later with <see cref="Append"/>.</summary>
    public Markdown(string text = "") => _text = text ?? string.Empty;

    /// <summary>Shows a file, for example a README, with the pictures that lie beside it.</summary>
    public static Markdown FromFile(string path) => new Markdown(File.ReadAllText(path)).Pictures(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");

    /// <summary>Adds text at the end. A text that comes in small parts can be shown while it grows.</summary>
    public Markdown Append(string text)
    {
        lock (_gate)
        {
            _text += text;
            _blocks = null;
        }

        return this;
    }

    /// <summary>Writes the address behind every link, for paper and for files.</summary>
    public Markdown Addresses(bool show = true)
    {
        _addresses = show;
        return this;
    }

    /// <summary>Applies a preset from <see cref="MarkdownStyles"/>.</summary>
    public Markdown Style(MarkdownStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool DrawsTitle => _style.Frame is not null;

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme) => CodeText.Fit(width, room => Arrange(room, theme));

    private List<Row> Arrange(int width, UiTheme theme)
    {
        List<TextBlock> blocks = Read();
        PaneStyle? frame = width < 16 ? null : _style.Frame;
        Row title = TitleRow(theme, theme.HeadingStyle);
        var painter = new Painter(_style, theme, _addresses, _pictures, blocks);
        if (frame is not null && title.Count == 0 && blocks.Count > 1 && blocks[0].Kind == BlockKind.Heading)
        {
            title = painter.Sentence(blocks[0].Text, theme.HeadingStyle); // the frame carries the first heading
            blocks = blocks[1..];
        }

        if (blocks.Count == 0) return title.Count > 0 && frame is null ? [title] : RowKit.NoData(theme);
        List<Row> rows = painter.Blocks(blocks, frame is null ? width : width - 4, theme.TextStyle, top: true);
        Keep(painter.Headings, rows.Count, title, frame is not null);
        if (frame is null) return title.Count > 0 && _style.Frame is not null ? [title, .. rows] : rows;
        return RowKit.Frame(rows, Math.Min(width, Math.Max(RowKit.Widest(rows) + 4, title.Columns() + 6)), frame, null, theme, title);
    }

    /// <summary>
    /// The rows of a few blocks in the middle of a text. <paramref name="before"/> is the block above them, it is not drawn again.
    /// <paramref name="widest"/> are the columns of the text above, so that lines are as long as it.
    /// </summary>
    internal static List<Row> After(TextBlock? before, List<TextBlock> blocks, int width, MarkdownStyle style, int widest)
    {
        if (blocks.Count == 0) return [];
        UiTheme theme = ThemeManager.Current;
        return CodeText.Fit(width, room =>
        {
            var painter = new Painter(style, theme, false, null, blocks) { LeastLine = Math.Max(24, widest) };
            if (before is null) return painter.Blocks(blocks, room, theme.TextStyle, top: true);
            int above = painter.Blocks([before], room, theme.TextStyle, top: true).Count;
            return painter.Blocks([before, .. blocks], room, theme.TextStyle, top: true)[above..];
        });
    }

    /// <summary>Draws the blocks in one look.</summary>
    private sealed class Painter
    {
        private readonly MarkdownStyle _style;
        private readonly UiTheme _theme;
        private readonly bool _addresses;
        private readonly MarkdownPictures? _pictures;
        private readonly CodePaint _paint;
        private readonly Dictionary<TextBlock, string> _numbers = [];

        /// <summary>A line has at least so many columns.</summary>
        public int LeastLine { get; init; } = 24;

        /// <summary>The headings of the text and their rows.</summary>
        public List<MarkdownPlace> Headings { get; } = [];

        public Painter(MarkdownStyle style, UiTheme theme, bool addresses, MarkdownPictures? pictures, List<TextBlock> blocks)
        {
            (_style, _theme, _addresses, _pictures, _paint) = (style, theme, addresses, pictures, CodePaint.For(theme));
            if (style.Numbered) Number(blocks);
        }

        /// <summary>Gives the headings their numbers. A single heading at the top is the title and has none.</summary>
        private void Number(List<TextBlock> blocks)
        {
            List<TextBlock> headings = blocks.FindAll(block => block.Kind == BlockKind.Heading);
            if (headings.Count == 0) return;
            int top = headings.Min(heading => heading.Level);
            if (headings[0].Level == top && headings.Count(heading => heading.Level == top) == 1 && headings.Count > 1) headings.RemoveAt(0);
            top = headings.Min(heading => heading.Level);
            var counts = new int[7];
            foreach (TextBlock heading in headings)
            {
                counts[heading.Level]++;
                Array.Clear(counts, heading.Level + 1, 6 - heading.Level);
                _numbers[heading] = string.Join('.', counts[top..(heading.Level + 1)].Select(count => Math.Max(1, count).ToString(CultureInfo.InvariantCulture)));
            }
        }

        // -------------------------------------------------------------- sentences

        /// <summary>The words in their colors. <paramref name="under"/> is the style of the plain ones.</summary>
        public Row Sentence(List<TextSpan> spans, UiStyle under)
        {
            var row = new Row();
            for (int i = 0; i < spans.Count; i++)
            {
                TextSpan span = spans[i];
                row.Put(span.Text, StyleOf(span, under));
                bool last = i == spans.Count - 1 || spans[i + 1].Address != span.Address;
                if (_addresses && last && span.Address is { Length: > 0 } address && address != span.Text && address != "mailto:" + span.Text)
                    row.Put($" ({address})", _theme.MutedStyle);
            }

            return row;
        }

        private UiStyle StyleOf(TextSpan span, UiStyle under)
        {
            TextMark mark = span.Mark;
            UiStyle style = under;
            if ((mark & TextMark.Code) != 0)
            {
                style = _paint[CodePart.String];
                style = _theme.Surface.Kind == ColorKind.None ? style : style.On(_theme.Surface);
            }

            if ((mark & (TextMark.Image | TextMark.Quiet)) != 0) style = _theme.MutedStyle;
            if ((mark & TextMark.Link) != 0) style = ((mark & TextMark.Code) != 0 ? style : _theme.InfoStyle).Underline();
            if ((mark & TextMark.Bold) != 0) style = style.Bold();
            if ((mark & TextMark.Italic) != 0) style = style.Italic();
            if ((mark & TextMark.Underline) != 0) style = style.Underline();
            if ((mark & TextMark.Strike) != 0) style = _theme.MutedStyle.Strike();
            // Only whole addresses can be opened. "docs/start.md" stays a word.
            return span.Address is { } address && (address.Contains("://", StringComparison.Ordinal) || address.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)) ? style.Link(address) : style;
        }

        // -------------------------------------------------------------- blocks

        public List<Row> Blocks(List<TextBlock> blocks, int width, UiStyle under, int level = 0, bool tight = false, bool top = false)
        {
            width = Math.Max(1, width);
            var rows = new List<Row>();
            var lines = new List<int>(); // lines are as wide as the text
            var middle = new List<int>(); // rows of a title over the middle of the text
            bool indented = top && _style.Indented && width >= 40;
            for (int i = 0; i < blocks.Count; i++)
            {
                TextBlock block = blocks[i];
                bool near = tight || (i > 0 && block.Kind == BlockKind.Note && blocks[i - 1].Kind == BlockKind.Note);
                if (i > 0 && !near) rows.Add([]);
                bool heading = block.Kind == BlockKind.Heading;
                if (heading && top) Headings.Add(new MarkdownPlace(rows.Count, block.Level, string.Concat(block.Text.Select(span => span.Text))));
                List<Row> own = Block(block, indented && !heading ? width - 2 : width, under, level);
                if (block.Kind == BlockKind.Rule) lines.Add(rows.Count);
                if (heading && block.Level == 1 && _style.Heading == MarkdownHeading.Centered) middle.AddRange(Enumerable.Range(rows.Count, own.Count));
                rows.AddRange(indented && !heading && block.Kind != BlockKind.Rule ? own.Select(row => new Row().Put("  ", default).Put(row)) : own);
                // The first lines of a section stand close to a heading that has a line of its own.
                if (heading && i + 1 < blocks.Count && own.Count > 0 && Close(block) && blocks[i + 1].Kind != BlockKind.Heading)
                {
                    TextBlock next = blocks[++i];
                    if (next.Kind == BlockKind.Rule) lines.Add(rows.Count);
                    rows.AddRange(Block(next, indented ? width - 2 : width, under, level).Select(row => indented && next.Kind != BlockKind.Rule ? new Row().Put("  ", default).Put(row) : row));
                }
            }

            int widest = Math.Clamp(RowKit.Widest(rows), Math.Min(width, LeastLine), width);
            foreach (int row in middle) rows[row] = RowKit.Of(RowKit.Space((widest - rows[row].Columns()) / 2), default).Put(rows[row]);
            foreach (int line in lines) rows[line] = RowKit.Of(RowKit.Repeat(_style.Line, widest), _theme.BorderStyle);
            return rows;
        }

        /// <summary>True for small headings: the text begins in the next row.</summary>
        private bool Close(TextBlock heading) => heading.Level >= 3 || _style.Heading == MarkdownHeading.Bold || (_style.Heading == MarkdownHeading.Filled && heading.Level == 2);

        private List<Row> Block(TextBlock block, int width, UiStyle under, int level)
        {
            switch (block.Kind)
            {
                case BlockKind.Heading: return Heading(block, width);
                case BlockKind.Code:
                    string language = block.Name;
                    if (block.Chart is { } chart) return chart.Style(_style.Ascii ? FlowChartStyles.Ascii : _style.Flow).RowsFor(width);
                    return new CodeBlock(block.Raw, language).Style(_style.Ascii ? CodeStyles.Ascii : _style.Code).RowsFor(width);
                case BlockKind.Quote: return Quote(block, width, under, level);
                case BlockKind.List: return Items(block, width, under, level);
                case BlockKind.Table: return Table(block, width);
                case BlockKind.Rule: return [[]];
                case BlockKind.Note:
                    string name = $"[{block.Name}] ";
                    return Beside(RowKit.Of(name, _theme.MutedStyle), Blocks(block.Children, Room(width, name.Length), _theme.MutedStyle, level, tight: true), width);
                default: return _pictures?.Draw(block, width, _theme) ?? TextLayout.Wrap(Sentence(block.Text, under), width);
            }
        }

        private List<Row> Heading(TextBlock block, int width)
        {
            int level = block.Level;
            UiStyle style = level switch { 1 or 2 => _theme.HeadingStyle, 3 => _theme.TextStyle.Bold(), _ => _theme.MutedStyle.Bold() };
            Row text = Sentence(block.Text, style);
            if (_numbers.TryGetValue(block, out string? number)) text = RowKit.Of(number + "  ", _theme.MutedStyle).Put(text);
            if (text.Count == 0) return [[]];
            switch (_style.Heading)
            {
                case MarkdownHeading.Underlined when level <= 2:
                    return Under(text, level == 1 ? '━' : '─', level == 1 ? _theme.AccentStyle.WithBold(false) : _theme.BorderStyle);
                case MarkdownHeading.Filled when level <= 2:
                    UiStyle fill = level == 1 ? RowKit.Filled(_theme.Accent).Bold() : _theme.HeadingStyle.On(_theme.Surface);
                    return [.. TextLayout.Wrap(text, Math.Max(1, width - 2)).Select(row => RowKit.Of(width > 2 ? " " : "", fill).Put(row.OnStyle(fill)).Put(width > 2 ? " " : "", fill))];
                case MarkdownHeading.Signs:
                    return Beside(RowKit.Of(new string('#', level) + " ", _theme.MutedStyle), TextLayout.Wrap(text, Room(width, level + 1)), width);
                case MarkdownHeading.Gradient when level <= 2:
                    List<Row> colored = [.. TextLayout.Wrap(text, width).Select(row => RowKit.Paint(string.Concat(row.Select(part => part.Text)), _theme.Gradient, UiStyle.Plain.Bold()))];
                    if (level == 1) colored.Add(RowKit.Paint(RowKit.Repeat('▔', RowKit.Widest(colored)), _theme.Gradient));
                    return colored;
                case MarkdownHeading.Centered when level == 1:
                    return Under(text, '═', _theme.BorderStyle);
                default:
                    return TextLayout.Wrap(text, width);
            }

            List<Row> Under(Row row, char line, UiStyle color)
            {
                List<Row> rows = TextLayout.Wrap(row, width);
                rows.Add(RowKit.Of(RowKit.Repeat(line, RowKit.Widest(rows)), color));
                return rows;
            }
        }

        private List<Row> Quote(TextBlock block, int width, UiStyle under, int level)
        {
            if (block.Name.Length > 0)
            {
                Callout note = block.Name switch
                {
                    "TIP" => Callout.Tip(),
                    "IMPORTANT" => Callout.Info().Title("Important"),
                    "WARNING" => Callout.Warning(),
                    "CAUTION" => Callout.Error().Title("Caution"),
                    _ => Callout.Info().Title("Note"),
                };
                var inside = new Rows(room => Blocks(block.Children, room, under, level));
                return note.Add(inside).Style(_style.Ascii ? CalloutStyles.Ascii : _style.Callout).RowsFor(width);
            }

            if (width < 8) return Blocks(block.Children, width, _theme.MutedStyle.Italic(), level);
            return [.. Blocks(block.Children, width - 2, _theme.MutedStyle.Italic(), level).Select(row => RowKit.Of(_style.QuoteBar + " ", _theme.AccentStyle.WithBold(false)).Put(row))];
        }

        private List<Row> Items(TextBlock list, int width, UiStyle under, int level)
        {
            var rows = new List<Row>();
            int last = list.Level + list.Children.Count - 1;
            int digits = Math.Max(0, last).ToString(CultureInfo.InvariantCulture).Length;
            bool ascii = _style.Ascii || _theme.Glyphs == ThemeGlyphs.Ascii;
            string bullets = _style.Bullets.Length > 0 ? _style.Bullets : "•";
            for (int i = 0; i < list.Children.Count; i++)
            {
                TextBlock item = list.Children[i];
                (string sign, UiStyle color) = (bullets[Math.Min(level, bullets.Length - 1)] + " ", _theme.AccentStyle);
                if (list.Level >= 0) sign = (list.Level + i).ToString(CultureInfo.InvariantCulture).PadLeft(digits) + ". ";
                if (item.Done is { } done) (sign, color) = done ? (ascii ? "[x] " : "✓ ", _theme.SuccessStyle) : (ascii ? "[ ] " : "○ ", _theme.MutedStyle);
                if (i > 0 && list.Loose) rows.Add([]);
                rows.AddRange(Beside(RowKit.Of(sign, color), Blocks(item.Children, Room(width, sign.Length), item.Done == true ? _theme.MutedStyle : under, level + 1, tight: !list.Loose), width));
            }

            return rows;
        }

        private static int Room(int width, int lead) => width - lead >= 4 ? width - lead : width;

        /// <summary>A sign and the rows beside it. In a very narrow window the sign stands above them.</summary>
        private static List<Row> Beside(Row lead, List<Row> rows, int width)
        {
            int columns = lead.Columns();
            if (rows.Count == 0) return [lead];
            if (width - columns < 4) return [lead, .. rows];
            return [.. rows.Select((row, i) => i == 0 ? new Row().Put(lead).Put(row) : row.Count == 0 ? row : RowKit.Of(RowKit.Space(columns), default).Put(row))];
        }

        private List<Row> Table(TextBlock block, int width)
        {
            var table = new Table().Style(_style.Ascii ? TableStyles.Ascii : _style.Table);
            for (int c = 0; c < block.Sides.Length; c++)
            {
                TextAlignment? side = block.Sides[c];
                StyledLine header = Line(block.Rows[0][c]);
                table.Column($"\0{c}", column => // a name that no header has, so that two equal headers are two columns
                {
                    column.Header(header);
                    if (side == TextAlignment.Right) column.Right();
                    if (side == TextAlignment.Center) column.Center();
                    if (side == TextAlignment.Left) column.Left();
                });
            }

            table.ShowHeader(block.Rows[0].Any(cell => cell.Count > 0));
            foreach (List<TextSpan>[] row in block.Rows.Skip(1)) table.Row([.. row.Select(cell => (object?)Line(cell))]);
            return table.RowsFor(width);
        }

        private StyledLine Line(List<TextSpan> spans) =>
            new([.. Sentence(spans, default).Select(part => new Markup.Piece(part.Text, new Markup.Paint(Tone.Default, part.Style, null)))]);
    }

    /// <summary>Rows inside of another component.</summary>
    private sealed class Rows(Func<int, List<Row>> layout) : UiBlock<Rows>
    {
        private protected override List<Row> Layout(int width, UiTheme theme) => layout(width);
    }
}

/// <summary>How the headings of a <see cref="Markdown"/> text look.</summary>
public enum MarkdownHeading
{
    /// <summary>In the accent color.</summary>
    Bold,

    /// <summary>With a line below the big ones.</summary>
    Underlined,

    /// <summary>On a filled background.</summary>
    Filled,

    /// <summary>With the signs of the source: # and ##.</summary>
    Signs,

    /// <summary>In the colors of the gradient of the theme.</summary>
    Gradient,

    /// <summary>The title in the middle, like on a book.</summary>
    Centered,
}

/// <summary>The look of a <see cref="Markdown"/> text. Make your own with a <c>with</c> expression.</summary>
public sealed record MarkdownStyle
{
    /// <summary>How the headings look.</summary>
    public MarkdownHeading Heading { get; init; } = MarkdownHeading.Underlined;

    /// <summary>The headings have numbers: 1, 1.1, 1.2.</summary>
    public bool Numbered { get; init; }

    /// <summary>The text stands a bit to the right of the headings.</summary>
    public bool Indented { get; init; }

    /// <summary>The look of code.</summary>
    public CodeStyle Code { get; init; } = CodeStyles.Bar;

    /// <summary>The look of tables.</summary>
    public TableStyle Table { get; init; } = TableStyles.Rounded;

    /// <summary>The look of notes, tips and warnings.</summary>
    public CalloutStyle Callout { get; init; } = CalloutStyles.Bar;

    /// <summary>The look of flow charts: a block of code with the name "mermaid".</summary>
    public FlowChartStyle Flow { get; init; } = FlowChartStyles.Rounded;

    /// <summary>One sign for every level of a list.</summary>
    public string Bullets { get; init; } = "•◦▸";

    /// <summary>The sign on the left side of a quote.</summary>
    public char QuoteBar { get; init; } = '│';

    /// <summary>The character of lines between two parts.</summary>
    public char Line { get; init; } = '─';

    /// <summary>A frame around the text, with the first heading as its title, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Markdown"/> text.</summary>
public static class MarkdownStyles
{
    /// <summary>Lines below the headings, like a web page. The default.</summary>
    public static MarkdownStyle Page { get; } = new();

    /// <summary>Few lines, much room.</summary>
    public static MarkdownStyle Quiet { get; } = new()
    {
        Heading = MarkdownHeading.Bold,
        Indented = true,
        Code = CodeStyles.Plain,
        Table = TableStyles.Airy,
        Callout = CalloutStyles.Quiet,
        Bullets = "·",
        Line = '·',
    };

    /// <summary>Headings on a filled background.</summary>
    public static MarkdownStyle Banner { get; } = new() { Heading = MarkdownHeading.Filled, Code = CodeStyles.Filled, Table = TableStyles.Filled, Callout = CalloutStyles.HeavyBar, QuoteBar = '▌' };

    /// <summary>A title in the middle and quiet tables, like a book.</summary>
    public static MarkdownStyle Book { get; } = new() { Heading = MarkdownHeading.Centered, Code = CodeStyles.Lines, Table = TableStyles.Book, Callout = CalloutStyles.Lines, Bullets = "–·" };

    /// <summary>Numbers in front of the headings.</summary>
    public static MarkdownStyle Numbered { get; } = new() { Heading = MarkdownHeading.Bold, Numbered = true, Code = CodeStyles.Numbered, Table = TableStyles.Square, Callout = CalloutStyles.Box };

    /// <summary>The signs of the source stay in front of the headings.</summary>
    public static MarkdownStyle Source { get; } = new() { Heading = MarkdownHeading.Signs, Code = CodeStyles.Plain, Table = TableStyles.Markdown, Bullets = "-", QuoteBar = '>' };

    /// <summary>Headings in the colors of the gradient.</summary>
    public static MarkdownStyle Gradient { get; } = new() { Heading = MarkdownHeading.Gradient, Code = CodeStyles.Editor, Table = TableStyles.Gradient, Callout = CalloutStyles.Box, Bullets = "◆◇▸", QuoteBar = '┃', Line = '━' };

    /// <summary>A rounded frame with the first heading as its title.</summary>
    public static MarkdownStyle Pane { get; } = new() { Heading = MarkdownHeading.Bold, Frame = PaneStyles.Rounded };

    /// <summary>ASCII characters only.</summary>
    public static MarkdownStyle Ascii { get; } = new() { Bullets = "*-+", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<MarkdownStyle> All { get; } = [Page, Quiet, Banner, Book, Numbered, Source, Gradient, Pane, Ascii];
}
