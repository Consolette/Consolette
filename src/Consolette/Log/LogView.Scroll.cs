namespace Consolette;

// All the lines that are still there, for a pager.
public sealed partial class LogView
{
    private UiComponent? _all;

    internal override UiComponent ToRead => _all ??= new AllLines(this);

    internal override bool GrowsAtEnd => true;

    /// <summary>
    /// Every line of the log. A pager asks for them in every picture, so the rows of a line are made only once for a width and a look.
    /// </summary>
    private sealed class AllLines(LogView view) : UiBlock<AllLines>
    {
        private readonly List<List<Row>> _rows = [];
        private int _first; // the number of the first line in the list
        private (int Width, int Widest, UiTheme Theme, LogStyle Style, HighlightRules? Highlight)? _madeFor;

        private int _head;

        private protected override bool IsAscii => view.IsAscii;

        internal override int HeadRows(int width) => _head; // the title of the log stays above the lines

        private protected override List<Row> Layout(int width, UiTheme theme)
        {
            view._screen = UiScreen.Drawing;
            width = Math.Min(width, view.LargestWidth);
            lock (view._lock)
            {
                var made = (width, view._widest, theme, view._style, view._highlight);
                if (_madeFor != made) _rows.Clear();
                _madeFor = made;
                if (_rows.Count == 0) _first = view._dropped;
                int gone = Math.Min(view._dropped - _first, _rows.Count);
                _rows.RemoveRange(0, gone);
                _first = view._dropped;
                for (int i = _rows.Count; i < view._entries.Count; i++) _rows.Add(view.RowsOf(view._entries[i], width, view._widest, theme));
            }

            var all = new List<Row>(_rows.Count + 1);
            if (view.TitleText.Length > 0) all.AddRange(TextLayout.Wrap(view.TitleRow(theme, theme.HeadingStyle), width));
            _head = all.Count;
            if (_rows.Count == 0) all.Add(RowKit.Of(Said("no lines yet"), theme.MutedStyle));
            foreach (List<Row> rows in _rows) all.AddRange(rows);
            return all;
        }
    }
}
