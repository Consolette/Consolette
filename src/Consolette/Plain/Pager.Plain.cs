namespace Consolette;

// The pager of UI.Plain: a page of the text without a frame, numbers and a bar. Below it stands in words what they say everywhere else.
public sealed partial class Pager
{
    private (PagerText? Text, int First, int End, int Picture) _said; // the rows of the text in the last picture
    private bool _isReached; // the last key has gone to a heading or to a place that was found

    /// <summary>True in a window of <see cref="UI.Plain"/>.</summary>
    private static bool IsSaid => UI.Plain && UiScreen.IsSpoken;

    /// <summary>What stands further at the right side nobody would ever hear.</summary>
    private bool Wraps => _wraps || UI.Plain;

    private protected override List<Row> PlainLayout(int width, UiTheme theme) => IsSaid ? SaidPage(width, theme) : Layout(width, theme);

    private List<Row> SaidPage(int width, UiTheme theme)
    {
        _isOld = _rereads;
        int room = PlainRows.RoomFor(width), count = Load(room, theme).Rows.Count;
        List<Row> rows = Text(room, count > PlainRows.Most ? PlainRows.Page : Math.Max(1, count), still: false, theme);
        TellNews(rows);
        if (_at >= 0 && _found[_at].Row - _top is >= 0 and var match && match < rows.Count)
        {
            if (_isReached) UiScreen.IsNews(rows[match]); // it can be the only one
            rows[match] = PlainRows.Marked(rows[match], theme);
        }

        _isReached = false;

        Row title = TitleRow(theme, theme.HeadingStyle), place = SaidPlace(theme);
        // The mark never stands at the text, or every step would say its first row again.
        if (UiScreen.SaysFocus && _hasFocus == true && title.Count > 0) title = PlainRows.Marked(title, theme);
        else if (UiScreen.SaysFocus && _hasFocus == true && place.Count > 0) place = PlainRows.Marked(place, theme);
        if (title.Count > 0) rows.InsertRange(0, TextLayout.Wrap(title, width));
        if (place.Count > 0) rows.AddRange(TextLayout.Wrap(place, width));

        if (_outline is IQuestion headings) rows.AddRange([[], .. headings.Inside(width, int.MaxValue, theme)]);
        else if (_help) rows.AddRange([[], RowKit.Of(Said("Keys"), theme.HeadingStyle), .. KeyHelp.Own([.. AllKeys]).ShowAll().RowsFor(width)]);
        if (NamesKeys && !_help) rows.AddRange(KeyHelp.Own(LineKeys(_text!, int.MaxValue, theme)).RowsFor(width));
        return rows;
    }

    /// <summary>Tells the window which rows of the text the last picture did not have.</summary>
    private void TellNews(List<Row> rows)
    {
        int picture = UiScreen.SaidPicture;
        if (_said.Picture == picture) return; // it is drawn once more
        bool isKnown = _said.Picture == picture - 1 && (_said.Text == _text || _rereads);
        for (int i = 0; i < rows.Count; i++)
        {
            // Who goes to a heading wants to hear what stands below it, although the last page had it too.
            if (!isKnown || _top + i < _said.First || _top + i >= _said.End || (_isReached && _heading >= 0 && _top + i >= _heading)) UiScreen.IsNews(rows[i]);
        }

        _said = (_text, _top, _top + rows.Count, picture);
    }

    /// <summary>"page 2 of 5, "error", 3 of 12".</summary>
    private Row SaidPlace(UiTheme theme)
    {
        var row = new Row();
        int count = _text!.Rows.Count, pages = (count + _page - 1) / _page;
        if (_follows) Add(_sticks ? Said("following") : NewLines > 0 ? Said("new lines") : string.Empty); // no numbers, they are others after every line
        else if (pages > 1 && !_typing) Add(Said($"page {(_top + _page >= count ? pages : _top / _page + 1)} of {pages}"));
        if (_typing) Add($"{Said("search:")} {_editor.Text}");
        else if (_word.Length > 0) Add($"\"{_word}\"");
        if (_word.Length > 0) Add(_found.Count == 0 ? Said("not found") : Said($"{_at + 1:N0} of {_found.Count:N0}"));
        return row;

        void Add(string text)
        {
            if (text.Length > 0) row.Put(row.Count > 0 ? ", " : string.Empty, theme.MutedStyle).Put(text, theme.TextStyle);
        }
    }
}
