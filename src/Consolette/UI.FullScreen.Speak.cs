using Consolette.Rendering;

namespace Consolette;

// The window of UI.Plain, and the one in a very simple terminal. A picture is normal text there: it comes at the start and after a key, when it is another
// one than before. Who listens to it, or reads every line of it, wants to know what the key has changed, and not the whole window again.
public sealed partial class UiScreen
{
    /// <summary>So many comparisons are done at once. In a picture with thousands of new rows all of them are said.</summary>
    private const int MostCompared = 1_000_000;

    private Func<UiComponent>? _ended; // the picture that has said its last words
    private string[]? _spoken; // the rows of the last picture
    private readonly HashSet<string> _unheard = [];
    private readonly List<List<string>> _together = []; // the ones that need more than one row
    private int _number;

    /// <summary>The number of the picture that is made now. With it a text knows whether it was in the last one.</summary>
    internal static int SaidPicture => _meeting?.Screen._number ?? 0;

    /// <summary>
    /// A row that is new for certain, although the last picture can have had one with the same text, such as the brace at the end of a method. A text that is
    /// read page by page must not have holes.
    /// </summary>
    internal static void IsNews(Row row)
    {
        if (TextOf(PlainRows.Of(row)) is { Length: > 0 } text) _meeting?.Screen._unheard.Add(text);
    }

    /// <summary>One text that goes over several rows. When one of them is new, all of them are said, because nobody understands the end of a sentence alone.</summary>
    internal static void IsOne(List<Row> rows)
    {
        if (rows.Count > 1 && _meeting is { Screen: { _plain: true } screen }) screen._together.Add(rows.ConvertAll(row => TextOf(PlainRows.Of(row))));
    }

    private static string TextOf(Row row) => string.Concat(row.ConvertAll(part => part.Text)).Trim();

    private void Speak()
    {
        _unheard.Clear();
        _together.Clear();
        _number++;
        ScreenBuffer picture = WithParts(() => PlainText.Draw(_output.Colors, () => _draw!().Draw(Width)));
        string[] rows = ScreenText.Plain(picture).Split('\n'), before = _spoken ?? [];
        bool isFirst = _spoken is null;
        (_spoken, _pressed) = (rows, false);
        if (picture.Height == 0 || (_unheard.Count == 0 && rows.AsSpan().SequenceEqual(before))) return;
        if (!isFirst && UI.Plain) picture = Only(picture, News(before, rows));
        else if (!isFirst) _output.WriteLine();
        if (picture.Height > 0) _output.WriteFrame(picture);
    }

    /// <summary>The next picture is said from its start to its end.</summary>
    private void SayAgain()
    {
        if (_spoken is null) return;
        _spoken = null;
        _output.WriteLine();
    }

    /// <summary>
    /// The rows that the last picture did not have, wherever they stand now, and the ones that have got the mark of the cursor. A row that has only lost it
    /// is not worth a word, because another one has it now.
    /// </summary>
    private List<int> News(string[] before, string[] now)
    {
        var isNew = new bool[now.Length];
        int from = 0, end = now.Length, endBefore = before.Length;
        for (; from < end && from < endBefore && IsKnown(from, from); from++) isNew[from] = IsReached(from, from);
        for (; end > from && endBefore > from && IsKnown(endBefore - 1, end - 1); end--, endBefore--) isNew[end - 1] = IsReached(endBefore - 1, end - 1);

        // Between them: the longest row of rows that both pictures have in the same order.
        int old = endBefore - from, own = end - from;
        if ((long)old * own > MostCompared) isNew.AsSpan(from, own).Fill(true);
        else
        {
            var most = new int[old + 1, own + 1];
            for (int i = old - 1; i >= 0; i--)
            {
                for (int k = own - 1; k >= 0; k--) most[i, k] = IsKnown(from + i, from + k) ? most[i + 1, k + 1] + 1 : Math.Max(most[i + 1, k], most[i, k + 1]);
            }

            for (int i = 0, k = 0; k < own;)
            {
                if (i < old && IsKnown(from + i, from + k)) isNew[from + k] = IsReached(from + i++, from + k++);
                else if (i < old && most[i + 1, k] >= most[i, k + 1]) i++;
                else isNew[from + k++] = true;
            }
        }

        for (int i = 0; i < now.Length; i++) isNew[i] |= IsUnheard(now[i]);
        // A key has only taken something away, such as the details of a row. The place of the user says that something has happened.
        if (Array.IndexOf(isNew, true) < 0 && Array.FindLastIndex(now, IsHere) is >= 0 and var here) isNew[here] = true;
        foreach (List<string> text in _together)
        {
            for (int at = 0; at + text.Count <= now.Length; at++)
            {
                if (Array.IndexOf(isNew, true, at, text.Count) >= 0 && Stands(text, at)) isNew.AsSpan(at, text.Count).Fill(true);
            }
        }

        var rows = new List<int>();
        for (int i = 0, last = -1; i < now.Length; i++)
        {
            if (now[i].Length == 0) continue;
            bool isSaid = isNew[i];
            // The empty rows between two rows that are said belong to them.
            for (int k = last + 1; isSaid && last >= 0 && k < i; k++) rows.Add(k);
            if (isSaid) rows.Add(i);
            last = isSaid ? i : -1;
        }

        return rows;

        bool IsKnown(int i, int k) => PlainRows.IsSame(before[i], now[k]);

        bool IsReached(int i, int k) => now[k].Length > before[i].Length || (IsHere(now[k]) && !IsHere(before[i]));

        bool Stands(List<string> text, int at)
        {
            for (int i = 0; i < text.Count; i++)
            {
                string row = now[at + i].Trim();
                if (row != text[i] && WithoutMark(row) != text[i]) return false;
            }

            return true;
        }
    }

    private bool IsUnheard(string row) => _unheard.Count > 0 && (_unheard.Contains(row.Trim()) || _unheard.Contains(WithoutMark(row.Trim())));

    private static bool IsHere(string row) => row.StartsWith(PlainRows.Here, StringComparison.Ordinal);

    private static string WithoutMark(string row) => IsHere(row) ? row[PlainRows.Here.Length..].Trim() : row;

    private static ScreenBuffer Only(ScreenBuffer picture, List<int> rows)
    {
        var some = ScreenBuffer.Create(picture.Width, rows.Count);
        for (int i = 0; i < rows.Count; i++) some.Copy(picture, 0, i, rows[i], 1);
        return some;
    }
}
