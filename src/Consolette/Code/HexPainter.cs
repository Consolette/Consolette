using System.Globalization;

namespace Consolette;

/// <summary>Draws the rows of a <see cref="HexView"/>: the address, the numbers and the text.</summary>
internal ref struct HexPainter(HexStyle style, UiTheme theme, ReadOnlySpan<byte> bytes, long start, List<(long From, long To, UiColor Color)> marks, int width)
{
    // The texts of all 256 bytes, so that a row makes no small strings.
    private static readonly string[] Large = [.. Enumerable.Range(0, 256).Select(i => i.ToString("X2", CultureInfo.InvariantCulture))];
    private static readonly string[] Small = [.. Enumerable.Range(0, 256).Select(i => i.ToString("x2", CultureInfo.InvariantCulture))];
    private static readonly string[] Letters = [.. Enumerable.Range(0, 128).Select(i => ((char)i).ToString())];

    private readonly ReadOnlySpan<byte> _bytes = bytes;
    private readonly string[] _numbers = style.Lower ? Small : Large;
    private readonly int _addressDigits = Digits(start + bytes.Length);
    private readonly int[]? _marked = Places(bytes.Length, start, marks);
    private readonly bool _ascii = style.Ascii || theme.Glyphs == ThemeGlyphs.Ascii;
    private readonly UiStyle _quiet = theme.MutedStyle.Dim(), _letter = theme.AccentStyle.WithBold(false),
        _sign = theme.WarningStyle.WithBold(false), _other = theme.InfoStyle.WithBold(false);
    private int _inRow = 16;
    private bool _address = true, _text = true;

    public static int Digits(long end) => end <= 0x10000 ? 4 : end <= 0x100000000 ? 8 : 16;

    public static string Address(long at, int digits) => at.ToString("X" + digits, CultureInfo.InvariantCulture);

    public List<Row> Draw(int maxRows)
    {
        Fit();
        var rows = new List<Row>();
        if (style.Header && _address) rows.Add(Header());
        int total = (_bytes.Length + _inRow - 1) / _inRow;
        for (int row = 0; row < total; row++)
        {
            if (maxRows > 0 && row == maxRows)
            {
                rows.Add(RowKit.Of($"… {(_bytes.Length - row * _inRow).ToString("#,0", CultureInfo.InvariantCulture)} more bytes", theme.MutedStyle));
                break;
            }

            // Many equal rows, for example an empty part of a disk, are one row that says how many there are.
            int same = Same(row, maxRows > 0 ? Math.Min(total, maxRows) : total);
            if (same >= 3)
            {
                rows.Add(One(row));
                rows.Add(RowKit.Of($"{RowKit.Space(_address ? _addressDigits + 2 : 0)}… {same - 1} more rows like this", theme.MutedStyle));
                row += same - 1;
                continue;
            }

            rows.Add(One(row));
        }

        return rows;
    }

    /// <summary>First there are fewer bytes in a row, then the address goes, then the text.</summary>
    private void Fit()
    {
        ReadOnlySpan<int> sizes = style.Map ? [64, 32, 16, 8, 4] : [16, 8, 4];
        foreach (int count in sizes)
        {
            if (Columns(count, true, true) > width) continue;
            _inRow = count;
            return;
        }

        foreach ((bool address, bool text) in (ReadOnlySpan<(bool, bool)>)[(false, true), (false, false)])
        {
            foreach (int count in (ReadOnlySpan<int>)[8, 4, 2, 1])
            {
                if (count == 1 && text) continue;
                if (Columns(count, address, text) > width && count > 1) continue;
                (_inRow, _address, _text) = (count, address, text);
                return;
            }
        }
    }

    private readonly int Columns(int count, bool address, bool text)
    {
        count = Math.Min(count, _bytes.Length); // a few bytes need only one short row
        return (address ? _addressDigits + 2 : 0) + Numbers(count) + (text && !style.Map ? count + 3 : 0);
    }

    /// <summary>The columns of the numbers: a space between two groups and a wider one in the middle.</summary>
    private readonly int Numbers(int count) => style.Map ? count : count * 2 + (count - 1) / style.Group + (style.Group < 8 && count > 8 ? 1 : 0);

    private readonly Row Header()
    {
        var row = RowKit.Of(RowKit.Space(_addressDigits + 2), default);
        if (style.Map) return row.Put($"{_inRow} bytes in a row", theme.MutedStyle);
        for (int i = 0; i < Math.Min(_inRow, _bytes.Length); i++) row.Put(Gap(i), default).Put("+" + _numbers[i][1], theme.MutedStyle);
        return row;
    }

    private readonly string Gap(int index) => index == 0 || index % style.Group != 0 ? string.Empty : style.Group < 8 && index == 8 ? "  " : " ";

    private readonly int Same(int row, int total)
    {
        ReadOnlySpan<byte> first = _bytes.Slice(row * _inRow, Math.Min(_inRow, _bytes.Length - row * _inRow));
        int count = 1;
        while (row + count < total && _bytes[((row + count) * _inRow)..].StartsWith(first) && first.Length == _inRow) count++;
        if (_marked is null || count == 1) return count;
        // A mark has to be seen, so the equal rows end before it.
        int mark = _marked.AsSpan(row * _inRow, count * _inRow).IndexOfAnyExcept(0);
        return mark < 0 ? count : Math.Max(1, mark / _inRow);
    }

    private readonly Row One(int row)
    {
        int first = row * _inRow;
        ReadOnlySpan<byte> part = _bytes.Slice(first, Math.Min(_inRow, _bytes.Length - first));
        var line = new Row();
        if (_address) line.Put(Address(start + first, _addressDigits), theme.MutedStyle).Put("  ", default);

        for (int i = 0; i < part.Length; i++)
        {
            UiStyle color = Color(part[i], first + i, out bool marked);
            if (style.Map)
            {
                Put(line, part[i] == 0 && !marked ? _ascii ? "." : "·" : _ascii ? MapSign(part[i]) : "█", color);
                continue;
            }

            // Inside of a mark the space has its color too, so the mark is one block.
            Put(line, Gap(i), marked && i > 0 && MarkAt(first + i - 1) == MarkAt(first + i) ? color : default);
            Put(line, part[i] == 0 && style.QuietZeros ? "··" : _numbers[part[i]], color);
        }

        if (!_text || style.Map) return line;
        line.Put(RowKit.Space(Numbers(Math.Min(_inRow, _bytes.Length)) - Numbers(part.Length)), default);
        line.Put(style.Bars ? " │ " : "   ", theme.BorderStyle);
        for (int i = 0; i < part.Length; i++)
        {
            byte value = part[i];
            UiStyle color = Color(value, first + i, out bool marked);
            bool letter = value is >= 0x20 and < 0x7f;
            if (!marked) color = letter ? _letter : _quiet;
            Put(line, letter ? Letters[value] : _ascii ? "." : "·", color);
        }

        return line;
    }

    private static string MapSign(byte value) => value switch { >= 0x80 => "#", >= 0x20 and < 0x7f => "a", _ => "-" };

    /// <summary>Joins texts of the same color, so that a row has only a few parts.</summary>
    private static void Put(Row row, string text, UiStyle color)
    {
        if (text.Length == 0) return;
        if (row.Count > 0 && row[^1].Style == color) row[^1] = new TextSegment(row[^1].Text + text, color);
        else row.Add(new TextSegment(text, color));
    }

    /// <summary>For every byte the number of its mark, from 1, or 0. The last mark wins.</summary>
    private static int[]? Places(int count, long start, List<(long From, long To, UiColor Color)> marks)
    {
        if (marks.Count == 0) return null;
        var places = new int[count];
        for (int i = 0; i < marks.Count; i++)
        {
            int from = (int)Math.Clamp(marks[i].From - start, 0, count), to = (int)Math.Clamp(marks[i].To - start, from, count);
            places.AsSpan(from, to - from).Fill(i + 1);
        }

        return places;
    }

    private readonly int MarkAt(int at) => _marked is null ? 0 : _marked[at];

    /// <summary>The kind of a byte: zero, a letter, a sign that moves the cursor, or something else.</summary>
    private readonly UiStyle Color(byte value, int at, out bool marked)
    {
        int mark = MarkAt(at);
        marked = mark > 0;
        if (marked) return style.Map ? UiStyle.Plain.Color(marks[mark - 1].Color) : RowKit.Filled(marks[mark - 1].Color);
        if (style.Heat) return value == 0 ? _quiet : style.Map ? UiStyle.Plain.Color(theme.Gradient.At(value / 255.0)) : RowKit.Filled(theme.Gradient.At(value / 255.0));
        return value switch
        {
            0 => _quiet,
            >= 0x20 and < 0x7f => _letter,
            < 0x20 or 0x7f => _sign,
            _ => _other,
        };
    }
}
