namespace Consolette;

/// <summary>
/// Big letters, for the name of a program or an important word. The banner follows the window: when the big letters
/// do not fit it takes the small ones, then it breaks between words.
/// </summary>
public sealed partial class Banner : UiBlock<Banner>
{
    private readonly string _text;
    private BannerStyle _style = BannerStyles.Half;
    private BannerFont? _font;
    private BannerSpacing _spacing = BannerSpacing.Normal;
    private TextAlignment _alignment = TextAlignment.Left;
    private Gradient? _gradient;
    private bool _themeGradient;
    private Tone _tone = Tone.Accent;
    private UiColor? _color;

    /// <summary>A text in large letters.</summary>
    public Banner(string text) => _text = (text ?? string.Empty).ReplaceLineEndings("\n").Replace("\t", "    ");

    /// <summary>Applies a preset from <see cref="BannerStyles"/>.</summary>
    public Banner Style(BannerStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Uses only this font: one from <see cref="BannerFonts"/>, or a file with <see cref="BannerFont.Load"/>.</summary>
    public Banner Font(BannerFont font)
    {
        _font = font ?? throw new ArgumentNullException(nameof(font));
        return this;
    }

    /// <summary>Sets where the letters stand in the window.</summary>
    public Banner Align(TextAlignment alignment)
    {
        _alignment = alignment;
        return this;
    }

    /// <summary>Lets the color flow over the letters. Without colors it is the gradient of the theme.</summary>
    public Banner Gradient(Gradient? colors = null)
    {
        (_gradient, _themeGradient) = (colors, colors is null);
        return this;
    }

    /// <summary>Lets the color flow over the letters: <c>.Gradient("#ff5f6d", "#ffc371")</c>.</summary>
    public Banner Gradient(params UiColor[] colors) => Gradient(new Gradient(colors));

    /// <summary>Sets the color.</summary>
    public Banner Color(UiColor color)
    {
        _color = color;
        return this;
    }

    /// <summary>Sets the color by its meaning, for example <c>Tone.Error</c>.</summary>
    public Banner Color(Tone tone)
    {
        (_tone, _color) = (tone, null);
        return this;
    }

    /// <summary>Sets how close the letters stand together.</summary>
    public Banner Spacing(BannerSpacing spacing)
    {
        _spacing = spacing;
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        if (string.IsNullOrWhiteSpace(_text)) return [];
        bool ascii = _style.Ascii || theme.Glyphs == ThemeGlyphs.Ascii;
        BannerPress[] sizes = Sizes(ascii);
        var (press, lines) = Fit(sizes, width);
        if (press is null)
        {
            // Not even one big letter has place: a normal text is better than nothing.
            return [.. TextLayout.Wrap([new TextSegment(_text, Solid(theme).WithBold())], width).Select(r => Put(r, width))];
        }

        var drawn = new List<BannerCell[]?>();
        foreach (string line in lines)
        {
            if (drawn.Count > 0 && press.Gap) drawn.Add(null);
            drawn.AddRange(press.Draw(line));
        }

        int widest = drawn.Max(r => r?.Length ?? 0);
        Gradient? gradient = _gradient ?? (_themeGradient || _style.Gradient ? theme.Gradient : null);
        if (_color is not null && _gradient is null && !_themeGradient) gradient = null;
        UiStyle solid = Solid(theme), shadow = theme.MutedStyle, plain = theme.TextStyle.WithBold();
        var rows = new List<Row>(drawn.Count);
        var run = new System.Text.StringBuilder();
        for (int y = 0; y < drawn.Count; y++)
        {
            var row = new Row();
            UiStyle style = default;
            // A line that is shorter than the widest one is placed as a whole, so its colors stay in their columns.
            int left = _alignment == TextAlignment.Left || drawn[y] is null ? 0 : Before(widest - drawn[y]!.Length);
            run.Append(' ', left);
            for (int x = 0; x < (drawn[y]?.Length ?? 0); x++)
            {
                BannerCell cell = drawn[y]![x];
                UiStyle next = cell.Ink switch
                {
                    BannerInk.None => style, // an empty cell has no color, so it can stay in the run
                    BannerInk.Shadow => shadow,
                    BannerInk.Plain => plain,
                    _ when gradient is null => solid,
                    _ => gradient.At((x + left + (_style.Diagonal ? 2.0 * y : 0)) / Math.Max(1, widest - 1 + (_style.Diagonal ? 2.0 * (drawn.Count - 1) : 0))),
                };
                if (next != style)
                {
                    row.Put(run.ToString(), style);
                    run.Clear();
                    style = next;
                }

                run.Append(cell.Text);
            }

            row.Put(run.ToString().TrimEnd(), style);
            run.Clear();
            rows.Add(Put(row, width, widest));
        }

        return rows;
    }

    private UiStyle Solid(UiTheme theme) => _color ?? _tone.Color(theme);

    private int Before(int free) => _alignment switch { TextAlignment.Right => free, TextAlignment.Center => free / 2, _ => 0 };

    /// <summary>Moves the row to its place in the window.</summary>
    private Row Put(Row row, int width, int block = -1) =>
        _alignment == TextAlignment.Left ? row : new Row().Put(RowKit.Space(Before(width - (block < 0 ? row.Columns() : block))), default).Put(row);

    /// <summary>The sizes that can be used, the largest one first.</summary>
    private BannerPress[] Sizes(bool ascii)
    {
        if (_font?.Figlet is { } figlet) return [new FigletPress(figlet, _spacing)];
        BannerShape shape = ascii && _style.Shape != BannerShape.Letters ? BannerShape.Ascii : _style.Shape;
        BannerPress big = shape is BannerShape.Halves or BannerShape.Shadow or BannerShape.Braille
            ? new DotPress(DotFont.Big, shape, _spacing) : new DotPress(DotFont.Small, shape, _spacing);
        BannerPress small = shape switch
        {
            BannerShape.Letters or BannerShape.Shades or BannerShape.Ascii => new DotPress(DotFont.Small, shape, _spacing) { Narrow = true },
            BannerShape.Braille => new DotPress(DotFont.Small, shape, _spacing),
            _ => new DotPress(DotFont.Small, BannerShape.Halves, _spacing),
        };
        return _font is null ? [big, small] : _font == BannerFonts.Small ? [small] : [big];
    }

    /// <summary>The first size that fits: in one row for every line, then broken between words, then inside of words.</summary>
    private (BannerPress? Press, List<string> Lines) Fit(BannerPress[] sizes, int width)
    {
        List<string> lines = [.. _text.Split('\n').Select(l => l.TrimEnd()).Where(l => l.Length > 0)];
        foreach (BannerPress press in sizes)
        {
            if (lines.TrueForAll(l => press.Width(l) <= width)) return (press, lines);
        }

        foreach (BannerPress press in sizes)
        {
            if (Break(press, lines, width, inWords: false) is { } broken) return (press, broken);
        }

        return Break(sizes[^1], lines, width, inWords: true) is { } letters ? (sizes[^1], letters) : (null, lines);
    }

    private static List<string>? Break(BannerPress press, List<string> lines, int width, bool inWords)
    {
        var broken = new List<string>();
        foreach (string line in lines)
        {
            string row = string.Empty;
            foreach (string word in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string longer = row.Length == 0 ? word : row + " " + word;
                if (press.Width(longer) <= width)
                {
                    row = longer;
                    continue;
                }

                if (row.Length > 0) broken.Add(row);
                row = word;
                while (press.Width(row) > width)
                {
                    if (!inWords) return null;
                    int end = 0;
                    while (end < row.Length)
                    {
                        int next = end + CharacterWidth.NextCluster(row.AsSpan(end), out _);
                        if (press.Width(row[..next]) > width) break;
                        end = next;
                    }

                    if (end == 0) return null;
                    broken.Add(row[..end]);
                    row = row[end..];
                }
            }

            if (row.Length > 0) broken.Add(row);
        }

        return broken;
    }
}

/// <summary>How the letters of a <see cref="Banner"/> are drawn.</summary>
public enum BannerShape
{
    /// <summary>Half blocks: smooth, with round corners.</summary>
    Halves,

    /// <summary>Whole blocks, two for every dot.</summary>
    Blocks,

    /// <summary>Braille dots: small and fine.</summary>
    Braille,

    /// <summary>Blocks that become lighter from top to bottom.</summary>
    Shades,

    /// <summary>Half blocks with a shadow.</summary>
    Shadow,

    /// <summary>A thin line around every letter.</summary>
    Outline,

    /// <summary>Every letter is made of itself.</summary>
    Letters,

    /// <summary>ASCII characters.</summary>
    Ascii,
}

/// <summary>How close the letters of a <see cref="Banner"/> stand together.</summary>
public enum BannerSpacing
{
    /// <summary>As the font says.</summary>
    Normal,

    /// <summary>More space. The letters of a FIGlet font keep their whole width.</summary>
    Wide,

    /// <summary>The letters move together until they nearly touch.</summary>
    Close,

    /// <summary>The letters touch. Those of a FIGlet font share their sides.</summary>
    Merged,
}

/// <summary>The look of a <see cref="Banner"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record BannerStyle
{
    /// <summary>How the letters are drawn.</summary>
    public BannerShape Shape { get; init; }

    /// <summary>The color flows through the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>A gradient flows to the right and down at the same time.</summary>
    public bool Diagonal { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Banner"/>.</summary>
public static class BannerStyles
{
    /// <summary>Smooth letters of half blocks. The default.</summary>
    public static BannerStyle Half { get; } = new();

    /// <summary>Large letters of whole blocks.</summary>
    public static BannerStyle Block { get; } = new() { Shape = BannerShape.Blocks };

    /// <summary>Small, fine letters of Braille dots.</summary>
    public static BannerStyle Braille { get; } = new() { Shape = BannerShape.Braille };

    /// <summary>Blocks that become lighter from top to bottom.</summary>
    public static BannerStyle Shade { get; } = new() { Shape = BannerShape.Shades };

    /// <summary>Smooth letters with a shadow.</summary>
    public static BannerStyle Shadow { get; } = new() { Shape = BannerShape.Shadow };

    /// <summary>Only a thin line around every letter.</summary>
    public static BannerStyle Outline { get; } = new() { Shape = BannerShape.Outline };

    /// <summary>Every big letter is made of small ones.</summary>
    public static BannerStyle Letters { get; } = new() { Shape = BannerShape.Letters };

    /// <summary>Smooth letters in the gradient of the theme.</summary>
    public static BannerStyle Gradient { get; } = new() { Gradient = true, Diagonal = true };

    /// <summary>ASCII characters only.</summary>
    public static BannerStyle Ascii { get; } = new() { Shape = BannerShape.Ascii, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<BannerStyle> All { get; } = [Half, Block, Braille, Shade, Shadow, Outline, Letters, Gradient, Ascii];
}
