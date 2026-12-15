using System.Globalization;

namespace Consolette;

/// <summary>Marks what was found in a row, and the thin bar beside a list that says which part is visible.</summary>
internal static class RowMarks
{
    /// <summary>The style of letters that were found, on top of the style they have.</summary>
    public static UiStyle Hit(UiTheme theme) => theme.WarningStyle.Bold().Underline();

    /// <summary>A copy of the row with another style on the characters for which the function returns one.</summary>
    public static Row Paint(Row row, Func<int, UiStyle?> styleAt)
    {
        var painted = new Row(row.Count + 4);
        int place = 0;
        foreach (TextSegment part in row)
        {
            int start = 0;
            UiStyle? style = part.Text.Length > 0 ? styleAt(place) : null;
            for (int i = 1; i <= part.Text.Length; i++)
            {
                UiStyle? next = i < part.Text.Length ? styleAt(place + i) : null;
                if (i < part.Text.Length && (next == style || IsPartOfTheLast(part.Text[i]))) continue;
                painted.Put(part.Text[start..i], style is { } own ? own.Over(part.Style) : part.Style);
                (start, style) = (i, next);
            }

            place += part.Text.Length;
        }

        return painted;
    }

    /// <summary>An accent that is a character of its own, as in many file names of macOS, keeps the color of its letter.</summary>
    private static bool IsPartOfTheLast(char c) =>
        c >= '\u0300' && (char.IsLowSurrogate(c) || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format);

    /// <summary>Marks every place where one of the words stands. The words have no upper case and no accents.</summary>
    public static Row Find(Row row, string[] words, UiStyle hit)
    {
        if (words.Length == 0 || row.Count == 0) return row;
        string text = Fuzzy.Fold(string.Concat(row.Select(part => part.Text)));
        bool[]? found = null;
        foreach (string word in words)
        {
            for (int at = text.IndexOf(word, StringComparison.Ordinal); at >= 0; at = text.IndexOf(word, at + word.Length, StringComparison.Ordinal))
            {
                found ??= new bool[text.Length];
                found.AsSpan(at, word.Length).Fill(true);
            }
        }

        return found is null ? row : Paint(row, i => found[i] ? hit : null);
    }

    /// <summary>
    /// Puts the bar behind the rows, at this column. <paramref name="top"/> is the first visible one of <paramref name="total"/> things,
    /// <paramref name="visible"/> of them are on the screen.
    /// </summary>
    public static void Bar(IReadOnlyList<Row> rows, int column, int top, int visible, int total, UiTheme theme, bool ascii = false)
    {
        int size = Math.Clamp((int)Math.Round(rows.Count * (double)visible / total), 1, Math.Max(1, rows.Count));
        int start = (int)Math.Round((rows.Count - size) * (double)top / Math.Max(1, total - visible));
        for (int i = 0; i < rows.Count; i++)
        {
            bool thumb = i >= start && i < start + size;
            rows[i].Pad(column).Put(!thumb ? "│" : ascii ? "#" : "┃", thumb ? theme.MutedStyle : theme.BorderStyle);
        }
    }
}
