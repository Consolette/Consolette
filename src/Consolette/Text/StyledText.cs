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

    private static bool IsPlainText(string text)
    {
        foreach (char c in text)
        {
            if (c < 0x20 || c > 0x7E) return false;
        }

        return true;
    }

    private static void WrapAsciiParagraph(string paragraph, int width, List<string> lines)
    {
        // Exact mirror of the generic cluster-walking algorithm below, specialized
        // to printable ASCII where every cluster is one column wide. Identical
        // semantics: words wrap only when they do not fit the current line,
        // overlong words hard-break at cluster boundaries, spaces are only kept
        // when the line still has room.
        var line = new StringBuilder();
        int lineWidth = 0;
        int wordStart = -1;
        int wordWidth = 0;

        void FlushWord()
        {
            if (wordStart < 0) return;
            if (lineWidth + wordWidth > width && line.Length > 0)
            {
                lines.Add(line.ToString());
                line.Clear();
                lineWidth = 0;
            }

            line.Append(paragraph.AsSpan(wordStart, wordWidth));
            lineWidth += wordWidth;
            wordStart = -1;
            wordWidth = 0;
        }

        void FlushWordWithBreaks()
        {
            // Word wider than the line: flush the current line, then emit whole
            // lines of exactly `width` characters, keeping the remainder as the
            // in-progress word — same as the generic per-cluster loop.
            while (wordWidth > width)
            {
                if (line.Length > 0)
                {
                    lines.Add(line.ToString());
                    line.Clear();
                    lineWidth = 0;
                }

                lines.Add(paragraph.Substring(wordStart, width));
                wordStart += width;
                wordWidth -= width;
            }
        }

        int i = 0;
        while (i < paragraph.Length)
        {
            char c = paragraph[i];
            if (c == ' ')
            {
                FlushWord();
                if (lineWidth + 1 <= width)
                {
                    line.Append(' ');
                    lineWidth++;
                }

                i++;
                continue;
            }

            if (wordStart < 0) wordStart = i;
            wordWidth++;
            i++;

            if (wordWidth > width)
            {
                // Generic path only hard-breaks when the accumulated word width
                // exceeds the line width.
                FlushWordWithBreaks();
            }
        }

        FlushWord();
        if (line.Length > 0)
        {
            lines.Add(line.ToString());
        }
    }

    private static void WrapParagraph(string paragraph, int width, List<string> lines)
    {
        if (paragraph.Length == 0)
        {
            lines.Add(string.Empty);
            return;
        }

        // Fast path: printable ASCII words wrap on spaces at exactly one column
        // per character. Avoids the rune array, cluster lists and per-line StringBuilders.
        if (IsPlainText(paragraph))
        {
            WrapAsciiParagraph(paragraph, width, lines);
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
    /// Writes <paramref name="text"/> into <paramref name="buffer"/> at
    /// (column, row), clipped to <paramref name="width"/> columns and aligned
    /// within that width. Never writes past column + width. Allocation-free on
    /// the common plain-text path.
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

        // Fast path: plain single-code-unit text. Measure with the UTF-16 length,
        // clip, then write the pieces directly — no rune arrays, no string building.
        if (text.Length != 0 && IsPlainText(text))
        {
            int pad = 0;
            if (alignment == TextAlignment.Center) pad = Math.Max(0, (width - text.Length) / 2);
            else if (alignment == TextAlignment.Right) pad = Math.Max(0, width - text.Length);

            if (pad > 0)
            {
                buffer.Fill(column, row, Math.Min(pad, buffer.Width - column), 1, new Rune(' '), style);
            }

            int visible = Math.Min(text.Length, width - pad);
            if (visible > 0 && column + pad < buffer.Width)
            {
                buffer.WriteText(column + pad, row, text.AsSpan(0, visible).ToString(), style);
            }

            return;
        }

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

        int padFull = 0;
        if (alignment == TextAlignment.Center) padFull = Math.Max(0, (width - textWidth) / 2);
        else if (alignment == TextAlignment.Right) padFull = Math.Max(0, width - textWidth);

        if (padFull > 0 && column + padFull < buffer.Width)
        {
            buffer.WriteText(column, row, new string(' ', Math.Min(padFull, buffer.Width - column)), style);
            column += padFull;
        }

        if (pieces.Count > 0 && column < buffer.Width)
        {
            buffer.WriteText(column, row, string.Concat(pieces), style);
        }
    }
}