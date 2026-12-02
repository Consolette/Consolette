using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette;

/// <summary>
/// A line of styled text that you build with fluent calls: .Text(), .Accent(), .Success(), etc.
/// Implements IUiComponent so it can be used in containers. Wraps between words when the window
/// is narrow; every word keeps its color. Two runs that touch without a space form one word and
/// are never broken apart.
/// </summary>
public sealed class StyledLine : IUiComponent
{
    private readonly List<(string Text, UiStyle Style)> _runs = [];
    private UiTheme _theme = ThemeManager.Current;

    internal StyledLine(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.TextStyle));
        }
    }

    /// <summary>Adds plain text with the default style.</summary>
    public StyledLine Text(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.TextStyle));
        }

        return this;
    }

    /// <summary>Adds text in the theme's accent color.</summary>
    public StyledLine Accent(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.AccentStyle));
        }

        return this;
    }

    /// <summary>Adds text in the theme's success color (green).</summary>
    public StyledLine Success(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.SuccessStyle));
        }

        return this;
    }

    /// <summary>Adds text in the theme's warning color (yellow).</summary>
    public StyledLine Warning(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.WarningStyle));
        }

        return this;
    }

    /// <summary>Adds text in the theme's error color (red).</summary>
    public StyledLine Error(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.ErrorStyle));
        }

        return this;
    }

    /// <summary>Adds text in the theme's muted color (dim).</summary>
    public StyledLine Muted(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.MutedStyle));
        }

        return this;
    }

    /// <summary>Adds text in bold.</summary>
    public StyledLine Bold(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.TextStyle.WithBold()));
        }

        return this;
    }

    /// <summary>Adds text with a custom style.</summary>
    public StyledLine Styled(string text, UiStyle style)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, style));
        }

        return this;
    }

    /// <summary>The full text without styling.</summary>
    public string PlainText => string.Concat(_runs.Select(r => r.Text));

    private readonly record struct Segment(string Text, UiStyle Style);

    private readonly record struct Word(List<Segment> Segments)
    {
        public bool IsSpace => Segments.Count == 1 && Segments[0].Text == " ";
        public int Width => Segments.Sum(s => CharacterWidth.Width(s.Text));
        public string Plain => string.Concat(Segments.Select(s => s.Text));
    }

    /// <summary>
    /// Splits the runs into words. A word is a maximal run of non-space characters; spaces are
    /// kept as single-space words between them so they can be dropped at a line break. Two runs
    /// that touch without a space end up in the same word and are never broken apart.
    /// </summary>
    private List<Word> GetWords()
    {
        var words = new List<Word>();
        List<Segment>? current = null;
        foreach (var (text, style) in _runs)
        {
            int i = 0;
            while (i < text.Length)
            {
                if (text[i] == ' ')
                {
                    if (current is { Count: > 0 }) words.Add(new Word(current));
                    current = null;
                    words.Add(new Word([new Segment(" ", style)]));
                    i++;
                }
                else
                {
                    int start = i;
                    while (i < text.Length && text[i] != ' ') i++;
                    current ??= [];
                    current.Add(new Segment(text[start..i], style));
                }
            }
        }

        if (current is { Count: > 0 }) words.Add(new Word(current));
        return words;
    }

    /// <summary>
    /// Lays the line out into rows of at most <paramref name="width"/> columns, breaking between
    /// words. Measure and RenderComponent both use this, so they cannot disagree.
    /// </summary>
    private List<List<Segment>> Layout(int width)
    {
        if (width <= 0) width = 1;
        var rows = new List<List<Segment>>();
        var row = new List<Segment>();
        int col = 0;
        foreach (var word in GetWords())
        {
            if (word.IsSpace)
            {
                // A space is only written when something follows it on the same row.
                if (col > 0 && col < width)
                {
                    row.Add(word.Segments[0]);
                    col += 1;
                }

                continue;
            }

            if (col + word.Width > width && col > 0)
            {
                rows.Add(row);
                row = [];
                col = 0;
            }

            if (word.Width > width)
            {
                // One word wider than the row: split it across rows, keeping each segment's style.
                foreach (var segment in word.Segments)
                {
                    foreach (var rune in segment.Text.EnumerateRunes())
                    {
                        int rw = CharacterWidth.Width(rune.ToString());
                        if (col + rw > width)
                        {
                            rows.Add(row);
                            row = [];
                            col = 0;
                        }

                        row.Add(new Segment(rune.ToString(), segment.Style));
                        col += rw;
                    }
                }

                continue;
            }

            row.AddRange(word.Segments);
            col += word.Width;
        }

        if (row.Count > 0) rows.Add(row);
        return rows;
    }

    /// <summary>Measures the size the line wants: it wraps between words at the available width.</summary>
    public (int Width, int Height) Measure(int availableWidth)
    {
        var rows = Layout(Math.Max(1, availableWidth));
        int height = Math.Max(1, rows.Count);
        int width = 0;
        foreach (var row in rows)
        {
            width = Math.Max(width, row.Sum(s => CharacterWidth.Width(s.Text)));
        }

        return (Math.Min(width, Math.Max(1, availableWidth)), height);
    }

    /// <summary>Renders the line into the buffer at (x, y), wrapping between words.</summary>
    public int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        if (_runs.Count == 0) return 0;
        ArgumentNullException.ThrowIfNull(buffer);

        var rows = Layout(Math.Max(1, width));
        int limit = height > 0 ? height : rows.Count;
        int used = 0;
        foreach (var row in rows)
        {
            if (used >= limit) break;
            int col = x;
            foreach (var segment in row)
            {
                buffer.WriteText(col, y + used, segment.Text, segment.Style);
                col += CharacterWidth.Width(segment.Text);
            }

            used++;
        }

        return used;
    }

    /// <summary>Prints the line at the current position through the one UI.Print path and returns the rows used.</summary>
    public int Print()
    {
        UI.Print(this);
        (int w, _) = TerminalDetection.GetSize();
        var (_, h) = Measure(Math.Max(1, w));
        return h;
    }
}