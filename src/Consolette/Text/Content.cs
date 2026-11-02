using System.Text;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette;

/// <summary>
/// Cell content of a table cell. Content is plain data: user strings can never
/// change the layout or emit markup, they are always written literally.
/// </summary>
public abstract class TableContent
{
    internal abstract void Render(ScreenBuffer buffer, int x, int y, int width, UiTheme theme);

    /// <summary>Plain text content, written literally and wrapped or cut by the table.</summary>
    public sealed class PlainText : TableContent
    {
        private readonly string _text;

        public PlainText(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            _text = text;
        }

        /// <summary>The text content.</summary>
        public string Value => _text;

        internal override void Render(ScreenBuffer buffer, int x, int y, int width, UiTheme theme)
            => WriteClipped(buffer, x, y, _text, theme.TextStyle, width);
    }

    /// <summary>Text that wraps inside its column when wider than the column.</summary>
    public sealed class Wrapped : TableContent
    {
        private readonly string _text;

        public Wrapped(string text)
        {
            ArgumentNullException.ThrowIfNull(text);
            _text = text;
        }

        /// <summary>The text, for width measurement.</summary>
        public string Text => _text;

        internal IReadOnlyList<string> Lines(int width)
        {
            var lines = new List<string>();
            foreach (string paragraph in _text.Split('\n'))
            {
                lines.AddRange(StyledText.Wrap(paragraph, width));
            }

            return lines;
        }

        internal override void Render(ScreenBuffer buffer, int x, int y, int width, UiTheme theme)
        {
            int row = y;
            foreach (string line in Lines(width))
            {
                buffer.WriteText(x, row, line, theme.TextStyle);
                row++;
            }
        }
    }

    /// <summary>A fixed-width styled run (used for colored status dots and the like).</summary>
    public sealed class Styled : TableContent
    {
        private readonly string _text;
        private readonly UiStyle _style;

        public Styled(string text, UiStyle style)
        {
            ArgumentNullException.ThrowIfNull(text);
            _text = text;
            _style = style;
        }

        /// <summary>The text, for width measurement.</summary>
        public string Text => _text;

        /// <summary>The style, for rendering.</summary>
        public UiStyle Style => _style;

        internal override void Render(ScreenBuffer buffer, int x, int y, int width, UiTheme theme)
            => WriteClipped(buffer, x, y, _text, _style, width);
    }

    /// <summary>
    /// Writes <paramref name="text"/> at (x, y) truncated to <paramref name="width"/>
    /// columns on grapheme-cluster boundaries (never splits a cluster),
    /// then fills the remainder of the width with background cells.
    /// </summary>
    internal static void WriteClipped(ScreenBuffer buffer, int x, int y, string text, UiStyle style, int width)
    {
        if (width <= 0) return;

        System.Text.Rune[] runes = [.. text.EnumerateRunes()];
        int total = 0;
        int i = 0;
        while (i < runes.Length)
        {
            int w = Consolette.Text.CharacterWidth.ClusterWidth(runes.AsSpan(i), out int count);
            if (total + w > width) break;
            buffer.WriteCell(x + total, y, runes[i], style);
            for (int k = i + 1; k < i + count; k++)
            {
                buffer.WriteCell(x + total + (k - i), y, runes[k], style, isContinuation: true);
            }

            total += w;
            i += count;
        }

        // Fill the rest of the cell with styled blanks so backgrounds stay contiguous.
        int remaining = width - total;
        if (remaining > 0)
        {
            buffer.Fill(x + total, y, remaining, 1, new Rune(' '), style);
        }
    }
}