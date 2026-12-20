namespace Consolette;

/// <summary>
/// A quiet picture of what comes, while it loads: bars where the words will be. In a live picture a soft light goes over it.
/// <code>
/// UI.Live(live => { live.Show(new Skeleton(3)); live.Show(Load()); });
/// </code>
/// </summary>
public sealed partial class Skeleton : UiBlock<Skeleton>
{
    // Lines of a text are not all equally long.
    private static readonly double[] Lengths = [0.94, 1, 0.88, 0.97, 0.91];

    private readonly UiComponent? _like;
    private readonly int _rows;
    private SkeletonStyle _style = SkeletonStyles.Bars;

    /// <summary>The bars of a text with this many rows.</summary>
    public Skeleton(int rows = 3) => _rows = Math.Max(1, rows);

    private Skeleton(UiComponent like) => _like = like;

    /// <summary>The bars of any component, for example of a table with some made up rows. Lines and frames stay.</summary>
    public static Skeleton Of(UiComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        return new Skeleton(component);
    }

    /// <summary>Applies a preset from <see cref="SkeletonStyles"/>.</summary>
    public Skeleton Style(SkeletonStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        if (_like is not null)
        {
            var like = _like.RowsFor(width);
            var light = new Light(_style, theme, like.Count == 0 ? 0 : like.Max(row => row.Columns()));
            return [.. like.Select(light.Cover)];
        }

        var rows = new List<Row>();

        int longest = Math.Min(width, 60);
        var paint = new Light(_style, theme, longest);
        for (int i = 0; i < _rows; i++)
        {
            // The last row of a text ends early.
            double part = i > 0 && i == _rows - 1 ? 0.6 : Lengths[i % Lengths.Length];
            rows.Add(paint.Cover(RowKit.Of(new string('x', Math.Max(1, (int)(longest * part))), default)));
        }

        return rows;
    }

    /// <summary>The colors of the bars. The light is a wide band that goes from the left to the right.</summary>
    private sealed class Light
    {
        private const int Wide = 14;
        private static readonly TimeSpan Round = TimeSpan.FromSeconds(1.6);

        private readonly SkeletonStyle _style;
        private readonly UiTheme _theme;
        private readonly UiColor _quiet, _bright;
        private readonly int _way;
        private readonly double _at = double.NaN;

        /// <summary>The light goes over the whole picture, so it is always seen somewhere. A very wide picture has several lights.</summary>
        public Light(SkeletonStyle style, UiTheme theme, int width)
        {
            (_style, _theme, _way) = (style, theme, Math.Clamp(width, 1, 100));
            UiColor page = Rendering.ScreenText.PageColor(theme);
            // The bars have to be seen on a terminal with 16 colors too, so they are not darker than its dark gray.
            (_quiet, _bright) = theme.Text.Kind == ColorKind.Rgb ? (page.Mix(theme.Text, 0.34), page.Mix(theme.Text, 0.6)) : (theme.Muted, theme.Text);
            if (LiveStage.Moment is { } time) _at = time.TotalSeconds % Round.TotalSeconds / Round.TotalSeconds * (_way + 2 * Wide) - Wide;
        }

        /// <summary>The row with bars instead of words. A single space between two words belongs to the bar.</summary>
        public Row Cover(Row row)
        {
            var covered = new Row();
            string text = string.Concat(row.Select(part => part.Text));
            int column = 0, at = 0;
            foreach (TextSegment part in row)
            {
                for (int i = 0; i < part.Text.Length;)
                {
                    int length = CharacterWidth.NextCluster(part.Text.AsSpan(i), out int columns);
                    char c = part.Text[i];
                    bool line = c is >= '\u2500' and <= '\u257f';
                    bool gap = c == ' ' && !(IsWord(text, at - 1) && IsWord(text, at + 1));
                    if (line) Put(covered, c, 1, _theme.BorderStyle.Foreground);
                    else if (gap) covered.Put(" ", default);
                    else Put(covered, _style.Glyph, columns, ColorAt(column));
                    column += columns;
                    i += length;
                    at += length;
                }
            }

            return covered;
        }

        private static bool IsWord(string text, int at) => at >= 0 && at < text.Length && text[at] is not (' ' or (>= '\u2500' and <= '\u257f'));

        private static void Put(Row row, char glyph, int count, UiColor color)
        {
            string text = RowKit.Repeat(glyph, count);
            if (row.Count > 0 && row[^1].Style.Foreground == color && color.Kind != ColorKind.None) row[^1] = new TextSegment(row[^1].Text + text, row[^1].Style);
            else row.Put(text, UiStyle.Plain.Color(color));
        }

        private UiColor ColorAt(int column)
        {
            // Steps of two columns are fine enough, and the rows have fewer parts.
            column = column / 2 * 2;
            UiColor quiet = _style.Gradient ? _quiet.Mix(_theme.Gradient.At(column % 60 / 59.0), 0.45) : _quiet;
            double far = Math.Abs(column % _way - _at) / Wide;
            return far < 1 ? quiet.Mix(_bright, Math.Round((1 - far) * 4) / 4) : quiet;
        }
    }
}

/// <summary>The look of a <see cref="Skeleton"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record SkeletonStyle
{
    /// <summary>The character of the bars.</summary>
    public char Glyph { get; init; } = '▆';

    /// <summary>The bars have a touch of the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Skeleton"/>.</summary>
public static class SkeletonStyles
{
    /// <summary>Bars with a little space between the rows. The default.</summary>
    public static SkeletonStyle Bars { get; } = new();

    /// <summary>Solid blocks.</summary>
    public static SkeletonStyle Blocks { get; } = new() { Glyph = '█' };

    /// <summary>Thick lines.</summary>
    public static SkeletonStyle Lines { get; } = new() { Glyph = '━' };

    /// <summary>Fine dots.</summary>
    public static SkeletonStyle Dots { get; } = new() { Glyph = '⠶' };

    /// <summary>A raster.</summary>
    public static SkeletonStyle Shade { get; } = new() { Glyph = '▒' };

    /// <summary>Bars with a touch of the gradient.</summary>
    public static SkeletonStyle Gradient { get; } = new() { Gradient = true };

    /// <summary>ASCII characters only.</summary>
    public static SkeletonStyle Ascii { get; } = new() { Glyph = '=', Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<SkeletonStyle> All { get; } = [Bars, Blocks, Lines, Dots, Shade, Gradient, Ascii];
}
