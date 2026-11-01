using System.Text;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette;

/// <summary>
/// One piece of styled text: a run of characters with one style.
/// Plain text is stored verbatim; layout code never interprets it.
/// </summary>
public readonly struct TextRun : IEquatable<TextRun>
{
    public string Text { get; }
    public UiStyle Style { get; }

    public TextRun(string text, UiStyle style)
    {
        Text = text ?? throw new ArgumentNullException(nameof(text));
        Style = style;
    }

    /// <summary>Display width in terminal columns.</summary>
    public int Width
    {
        get
        {
            Rune[] runes = [.. Text.EnumerateRunes()];
            int total = 0;
            int i = 0;
            while (i < runes.Length)
            {
                int cw = CharacterWidth.ClusterWidth(runes.AsSpan(i), out int count);
                total += cw;
                i += count; // ClusterWidth always consumes at least one rune
            }

            return total;
        }
    }

    public bool Equals(TextRun other) =>
        string.Equals(Text, other.Text, StringComparison.Ordinal) && Style.Equals(other.Style);

    public override bool Equals(object? obj) => obj is TextRun other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(Text, Style);

    /// <summary>Concatenates runs, merging adjacent runs with equal styles.</summary>
    public static IReadOnlyList<TextRun> Concat(IEnumerable<TextRun> runs)
    {
        List<TextRun> result = [];
        foreach (var run in runs)
        {
            if (run.Text.Length == 0) continue;
            if (result.Count > 0 && result[^1].Style.Equals(run.Style))
            {
                result[^1] = new TextRun(result[^1].Text + run.Text, run.Style);
            }
            else
            {
                result.Add(run);
            }
        }

        return result;
    }
}

/// <summary>Horizontal alignment of content within a cell or line.</summary>
public enum TextAlignment
{
    Left,
    Center,
    Right,
}

/// <summary>
/// Styled text with wrapping, alignment and spacing. Lays content out on a
/// ScreenBuffer without ever writing past the given width.
/// </summary>
public static class StyledText
{
    /// <summary>Creates a plain run with the current theme's text style.</summary>
    public static TextRun Plain(string text) => new(text, ThemeManager.Current.TextStyle);

    /// <summary>Creates a run with the given style.</summary>
    public static TextRun Run(string text, UiStyle style) => new(text, style);

    /// <summary>
    /// Wraps <paramref name="text"/> to <paramref name="width"/> columns,
    /// breaking on word boundaries when possible and never splitting a
    /// grapheme cluster. Returns one entry per output row.
    /// </summary>
    public static IReadOnlyList<string> Wrap(string text, int width)
    {
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
        if (string.IsNullOrEmpty(text)) return [];

        List<string> lines = [];
        foreach (string paragraph in text.Split('\n'))
        {
            WrapParagraph(paragraph, width, lines);
        }

        return lines;
    }

    /// <summary>
    /// Wraps styled runs to <paramref name="width"/> columns and writes them
    /// into <paramref name="buffer"/> starting at <paramref name="column"/>,
    /// <paramref name="row"/>. Returns the number of rows used.
    /// </summary>
    public static int WriteWrapped(
        ScreenBuffer buffer,
        int column,
        int row,
        IReadOnlyList<TextRun> runs,
        int width)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));

        // Word-wrap each run separately, then write every line with its style.
        int rows = 0;
        foreach (var run in runs)
        {
            foreach (string line in Wrap(run.Text, width))
            {
                buffer.WriteText(column, row + rows, line, run.Style);
                rows++;
            }
        }

        return rows;
    }

    private static void WrapParagraph(string paragraph, int width, List<string> lines)
    {
        if (paragraph.Length == 0)
        {
            lines.Add(string.Empty);
            return;
        }

        Rune[] runes = [.. paragraph.EnumerateRunes()];

        // Clusters on the line being built, with their widths.
        List<Rune[]> lineClusters = [];
        List<int> lineWidths = [];
        int currentWidth = 0;

        // Clusters of the word being measured.
        List<Rune[]> wordClusters = [];
        List<int> wordWidths = [];
        int wordWidth = 0;

        void FlushWord()
        {
            if (wordClusters.Count == 0) return;
            if (currentWidth + wordWidth > width && lineClusters.Count > 0)
            {
                StringBuilder sb = new();
                foreach (var c in lineClusters) foreach (var r in c) sb.Append(r);
                lines.Add(sb.ToString());
                lineClusters.Clear();
                lineWidths.Clear();
                currentWidth = 0;
            }

            for (int k = 0; k < wordClusters.Count; k++)
            {
                lineClusters.Add(wordClusters[k]);
                lineWidths.Add(wordWidths[k]);
            }

            currentWidth += wordWidth;
            wordClusters.Clear();
            wordWidths.Clear();
            wordWidth = 0;
        }

        // Empties the current word, splitting overlong clusters across lines.
        void FlushWordWithBreaks()
        {
            for (int k = 0; k < wordClusters.Count; k++)
            {
                Rune[] cluster = wordClusters[k];
                int cw = wordWidths[k];
                if (currentWidth + cw > width && lineClusters.Count > 0)
                {
                    StringBuilder sb = new();
                    foreach (var c in lineClusters) foreach (var r in c) sb.Append(r);
                    lines.Add(sb.ToString());
                    lineClusters.Clear();
                    lineWidths.Clear();
                    currentWidth = 0;
                }

                lineClusters.Add(cluster);
                lineWidths.Add(cw);
                currentWidth += cw;
            }

            wordClusters.Clear();
            wordWidths.Clear();
            wordWidth = 0;
        }

        int i = 0;
        while (i < runes.Length)
        {
            int cw = CharacterWidth.ClusterWidth(runes.AsSpan(i), out int count);
            Rune[] cluster = [.. runes[i..(i + count)]];

            if (runes[i] == (Rune)'\t')
            {
                // Tab: expand to the next 4-column stop within the word.
                int pad = 4 - (currentWidth + wordWidth) % 4;
                wordClusters.Add(Enumerable.Repeat((Rune)' ', pad).ToArray());
                wordWidths.Add(pad);
                wordWidth += pad;
                i++;
                continue;
            }

            if (cw == 0)
            {
                // Stray zero-width rune: attach to whatever comes next.
                wordClusters.Add(cluster);
                wordWidths.Add(0);
                i += count;
                continue;
            }

            if (runes[i] == (Rune)' ')
            {
                FlushWord();
                if (currentWidth < width)
                {
                    lineClusters.Add([(Rune)' ']);
                    lineWidths.Add(1);
                    currentWidth++;
                }

                i += count;
                continue;
            }

            wordClusters.Add(cluster);
            wordWidths.Add(cw);
            wordWidth += cw;
            i += count;

            if (wordWidth > width)
            {
                // Single word longer than the line: hard-break at cluster boundaries.
                FlushWordWithBreaks();
            }
        }

        FlushWord();
        if (lineClusters.Count > 0)
        {
            StringBuilder sb = new();
            foreach (var c in lineClusters) foreach (var r in c) sb.Append(r);
            lines.Add(sb.ToString());
        }
    }

    /// <summary>
    /// Writes <paramref name="runs"/> starting at (column, row), aligning the
    /// content within <paramref name="width"/> columns and wrapping at word
    /// boundaries. Returns the number of rows used.
    /// </summary>
    public static int Write(
        ScreenBuffer buffer,
        int column,
        int row,
        IReadOnlyList<TextRun> runs,
        int width,
        TextAlignment alignment = TextAlignment.Left)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));

        // Flatten to clusters: each entry is a whole grapheme cluster with one style.
        List<(Rune[] Runes, UiStyle Style, int Width)> clusters = [];
        foreach (var run in runs)
        {
            Rune[] runes = [.. run.Text.EnumerateRunes()];
            int i = 0;
            while (i < runes.Length)
            {
                if (runes[i] == (Rune)'\t')
                {
                    // Tab: expand to the next 4-column stop as spaces.
                    int consumed = 0;
                    foreach (var c in clusters) consumed += c.Width;
                    int pad = 4 - consumed % 4;
                    clusters.Add((Enumerable.Repeat((Rune)' ', pad).ToArray(), run.Style, pad));
                    i++;
                    continue;
                }

                int cw = CharacterWidth.ClusterWidth(runes.AsSpan(i), out int count);
                if (cw == 0 && clusters.Count == 0)
                {
                    // Leading zero-width runes with nothing to attach to: skip.
                    i += count;
                    continue;
                }

                clusters.Add(([.. runes[i..(i + count)]], run.Style, cw));
                i += count;
            }
        }

        if (clusters.Count == 0) return 0;

        // Word-wrap into lines of at most `width` columns.
        List<List<(Rune[] Runes, UiStyle Style, int Width)>> lines = [];
        List<(Rune[] Runes, UiStyle Style, int Width)> line = [];
        int lineWidth = 0;
        List<(Rune[] Runes, UiStyle Style, int Width)> word = [];
        int wordWidth = 0;

        void FlushWord()
        {
            if (word.Count == 0) return;
            if (lineWidth + wordWidth > width && line.Count > 0)
            {
                lines.Add(line);
                line = [];
                lineWidth = 0;
            }

            line.AddRange(word);
            lineWidth += wordWidth;
            word = [];
            wordWidth = 0;
        }

        foreach (var cluster in clusters)
        {
            (Rune[] runes, UiStyle style, int clusterWidth) = cluster;
            if (clusterWidth == 0)
            {
                // Zero-width cluster (attaches to previous content).
                word.Add(cluster);
                continue;
            }

            if (runes.Length == 1 && runes[0] == (Rune)' ')
            {
                // Word separator (space).
                FlushWord();
                if (lineWidth < width)
                {
                    line.Add(cluster);
                    lineWidth++;
                }

                continue;
            }

            word.Add(cluster);
            wordWidth += clusterWidth;

            if (wordWidth > width)
            {
                // Word longer than the line: hard-break at cluster boundaries.
                FlushWord();
                foreach (var c in word)
                {
                    if (c.Width == 0)
                    {
                        line.Add(c);
                        continue;
                    }

                    if (lineWidth + c.Width > width)
                    {
                        lines.Add(line);
                        line = [];
                        lineWidth = 0;
                    }

                    line.Add(c);
                    lineWidth += c.Width;
                }

                word = [];
                wordWidth = 0;
            }
        }

        FlushWord();
        if (line.Count > 0) lines.Add(line);

        int rowsUsed = 0;
        foreach (var lineClusters in lines)
        {
            if (row + rowsUsed >= buffer.Height) break;
            int lw = 0;
            foreach (var c in lineClusters) lw += c.Width;

            int pad = 0;
            if (alignment == TextAlignment.Center) pad = Math.Max(0, (width - lw) / 2);
            else if (alignment == TextAlignment.Right) pad = Math.Max(0, width - lw);

            int x = column + pad;
            foreach (var c in lineClusters)
            {
                if (c.Width == 0) continue;
                if (x + c.Width > buffer.Width) break;
                StringBuilder sb = new();
                foreach (var r in c.Runes) sb.Append(r);
                buffer.WriteText(x, row + rowsUsed, sb.ToString(), c.Style);
                x += c.Width;
            }

            rowsUsed++;
        }

        return rowsUsed;
    }

    /// <summary>
    /// Writes a single-line styled string padded to <paramref name="width"/>
    /// columns with the given alignment. Long text is truncated to the width.
    /// </summary>
    public static void WritePadded(
        ScreenBuffer buffer,
        int column,
        int row,
        string text,
        UiStyle style,
        int width,
        TextAlignment alignment = TextAlignment.Left)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        if (width <= 0) return;

        List<string> pieces = [];
        int textWidth = 0;
        Rune[] all = [.. text.EnumerateRunes()];
        int idx = 0;
        while (idx < all.Length)
        {
            int w = CharacterWidth.ClusterWidth(all.AsSpan(idx), out int count);
            if (textWidth + w > width) break;
            for (int k = idx; k < idx + count; k++) pieces.Add(all[k].ToString());
            textWidth += w;
            idx += count;
        }

        int pad = 0;
        if (alignment == TextAlignment.Center) pad = Math.Max(0, (width - textWidth) / 2);
        else if (alignment == TextAlignment.Right) pad = Math.Max(0, width - textWidth);

        if (pad > 0 && column + pad < buffer.Width)
        {
            buffer.WriteText(column, row, new string(' ', Math.Min(pad, buffer.Width - column)), style);
            column += pad;
        }

        if (pieces.Count > 0 && column < buffer.Width)
        {
            buffer.WriteText(column, row, string.Concat(pieces), style);
        }
    }
}