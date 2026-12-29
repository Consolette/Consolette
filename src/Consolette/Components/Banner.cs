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
    public Banner(StyledLine text) => _text = text.Plain().ReplaceLineEndings("\n").Replace("\t", "    ");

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
            return [.. TextLayout.Wrap([new TextSegment(_text, Solid(theme).Bold())], width).Select(r => Put(r, width))];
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
        UiStyle solid = Solid(theme), plain = theme.TextStyle.Bold();
        double slope = _style.Diagonal ? 2 : 0, flow = Math.Max(1, widest - 1 + slope * (drawn.Count - 1));
        Moment? moment = _move is { } move ? new Moment(move.Kind, Math.Clamp(move.At(), 0, 1), widest, drawn.Count) : null;
        var rows = new List<Row>(drawn.Count);
        var run = new System.Text.StringBuilder();
        for (int y = 0; y < drawn.Count; y++)
        {
            var row = new Row();
            UiStyle style = default;
            // A line that is shorter than the widest one is placed as a whole, so its colors stay in their columns.
            int left = _alignment == TextAlignment.Left || drawn[y] is null ? 0 : Before(widest - drawn[y]!.Length);
            run.Append(' ', left);
            // The row ends with its last letter, also while a movement still hides it: nothing beside a moving banner jumps.
            int end = drawn[y] is { } cells ? Array.FindLastIndex(cells, c => c.Ink != BannerInk.None) + 1 : 0;
            for (int x = 0; x < end; x++)
            {
                BannerCell cell = moment?.Hides(x + left) == true ? new BannerCell(" ", BannerInk.None) : drawn[y]![x];
                // An empty cell has no color, so it can stay in the run.
                UiStyle next = cell.Ink == BannerInk.None ? style.Background.Kind == ColorKind.None ? style : default : plain;
                if (cell.Ink is BannerInk.Letter or BannerInk.Shadow or BannerInk.Edge)
                {
                    double at = (x + left + slope * y) / flow;
                    UiStyle letter = gradient is null ? solid : gradient.At(moment?.Flow(at) ?? at);
                    if (moment?.Light(x + left, y) is > 0 and var light) letter = letter.Color(letter.Foreground.Mix(UiColor.Rgb(255, 255, 255), light));
                    next = Ink(cell.Ink, letter, theme);
                    if (cell.Behind != BannerInk.None) next = next.On(Ink(cell.Behind, letter, theme).Foreground);
                }

                if (next != style)
                {
                    row.Put(run.ToString(), style);
                    run.Clear();
                    style = next;
                }

                run.Append(cell.Text);
            }

            row.Put(end == 0 ? string.Empty : run.ToString(), style);
            run.Clear();
            rows.Add(Put(row, width, widest));
        }

        return rows;
    }

    private UiStyle Solid(UiTheme theme) => _color ?? _tone.Color(theme);

    /// <summary>A shadow is a dark form of the color of its letter. With only a few colors that could be black, so there it is quiet text.</summary>
    private static UiStyle Ink(BannerInk ink, UiStyle letter, UiTheme theme) =>
        ink == BannerInk.Letter ? letter
        : PlainText.Colors <= ColorMode.Ansi16 || letter.Foreground.Kind == ColorKind.None ? theme.MutedStyle
        : Rendering.ScreenText.PageColor(theme).Mix(letter.Foreground, ink == BannerInk.Edge ? 0.6 : 0.4);

    private int Before(int free) => _alignment switch { TextAlignment.Right => free, TextAlignment.Center => free / 2, _ => 0 };

    /// <summary>Moves the row to its place in the window.</summary>
    private Row Put(Row row, int width, int block = -1) =>
        _alignment == TextAlignment.Left ? row : new Row().Put(RowKit.Space(Before(width - (block < 0 ? row.Columns() : block))), default).Put(row);

    /// <summary>The sizes that can be used, the largest one first.</summary>
    private BannerPress[] Sizes(bool ascii)
    {
        if (_font?.Figlet is { } figlet) return [new FigletPress(figlet, _spacing)];
        BannerShape shape = ascii && _style.Shape != BannerShape.Letters ? BannerShape.Ascii : _style.Shape;
        if (shape == BannerShape.Thin) return [new ThinPress(_spacing)];
        DotFont font = shape switch
        {
            BannerShape.Halves or BannerShape.Shadow or BannerShape.Slant or BannerShape.Braille => DotFont.Big,
            BannerShape.Depth => DotFont.Bold,
            _ => DotFont.Small,
        };
        BannerPress big = Press(font);
        BannerPress small = shape switch
        {
            BannerShape.Letters or BannerShape.Shades or BannerShape.Ascii => new DotPress(DotFont.Small, shape, _spacing) { Narrow = true },
            BannerShape.Braille or BannerShape.Slant => Press(DotFont.Small),
            _ => new DotPress(DotFont.Small, BannerShape.Halves, _spacing),
        };
        DotPress Press(DotFont letters) => new(letters, shape, _spacing) { ShadowRight = Math.Clamp(_style.ShadowRight, -4, 4), ShadowDown = Math.Clamp(_style.ShadowDown, -4, 4) };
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
