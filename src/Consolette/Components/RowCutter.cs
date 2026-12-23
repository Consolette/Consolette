namespace Consolette;

/// <summary>Cuts pieces out of a row, from the left to the right. It remembers its place, so a very long line is read only once.</summary>
internal struct RowCutter(Row row)
{
    private int _segment, _letter, _column;

    /// <summary>The columns from <paramref name="from"/> up to <paramref name="to"/>. The next piece must begin behind this one. A wide character that is cut in two is left out.</summary>
    public Row Take(int from, int to)
    {
        var part = new Row();
        for (; _segment < row.Count; _segment++, _letter = 0)
        {
            TextSegment segment = row[_segment];
            int start = -1;
            while (_letter < segment.Text.Length)
            {
                int length = CharacterWidth.NextCluster(segment.Text.AsSpan(_letter), out int columns);
                if (_column + columns > to)
                {
                    if (start >= 0) part.Put(segment.Text[start.._letter], segment.Style);
                    return part;
                }

                if (start < 0 && _column >= from) start = _letter;
                _letter += length;
                _column += columns;
            }

            if (start >= 0) part.Put(segment.Text[start..], segment.Style);
        }

        return part;
    }
}
