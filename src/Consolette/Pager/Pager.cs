using System.Globalization;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Shows something long on the whole window: a text, a table, a page with everything in it. The user scrolls with the arrows, Space and
/// the page keys, moves wide content sideways and searches with /. The short way is <c>UI.Pager(text)</c>.
/// <code>
/// new Pager(File.ReadAllText("app.log")).Title("app.log").Style(PagerStyles.Numbered).Search("error").Show();
/// </code>
/// </summary>
public sealed partial class Pager : UiBlock<Pager>
{
    private const int RowsOfAPicture = 10, Sideways = 8;

    private UiComponent _content;
    private readonly LineEditor _editor = new();
    private PagerStyle _style = PagerStyles.Band;
    private bool _wraps, _typing, _help, _keys = true;
    private int _top, _side, _startLine = 1, _page = RowsOfAPicture;
    private bool _startsAtEnd, _isPlaced, _isInArea;

    private PagerText? _text;
    private (int Width, bool Wraps, UiTheme? Theme) _madeFor;
    private List<PagerMatch> _found = [];
    private string _word = string.Empty;
    private int _at = -1, _from; // the match the user is on, and the row where the search began

    /// <summary>A pager for a text. The color codes of a log are shown as colors.</summary>
    public Pager(string text) : this(Read(text))
    {
    }

    private static UiComponent Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Contains('\x1b') ? new AnsiText(text) : new StyledLine(text);
    }

    /// <summary>A pager for any component.</summary>
    public Pager(UiComponent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        _content = content.ToRead;
        _wraps = !content.IsWide;
    }

    // ------------------------------------------------------------------ settings

    /// <summary>Applies a preset from <see cref="PagerStyles"/>.</summary>
    public Pager Style(PagerStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>
    /// Says what happens with long lines: they go on in the next row, or they stay in one row and the arrows ← and → move the text. Tables
    /// move, everything else wraps. The key w changes it.
    /// </summary>
    public Pager Wrap(bool wrap = true)
    {
        (_wraps, _side) = (wrap, 0);
        return this;
    }

    /// <summary>Begins with a search: the first match is visible and all of them are marked.</summary>
    public Pager Search(string text)
    {
        _word = text ?? string.Empty;
        _editor.Set(_word);
        return Again();
    }

    /// <summary>Begins at this line. The first one is 1.</summary>
    public Pager StartAt(int line)
    {
        (_startLine, _startsAtEnd) = (Math.Max(1, line), false);
        return Again();
    }

    /// <summary>Begins at the end, for a log.</summary>
    public Pager StartAtEnd()
    {
        _startsAtEnd = true;
        return Again();
    }

    /// <summary>Shows or hides the names of the keys.</summary>
    public Pager ShowKeys(bool show = true)
    {
        _keys = show;
        return this;
    }

    private Pager Again()
    {
        (_text, _isPlaced) = (null, false);
        return this;
    }

    // ------------------------------------------------------------------ showing

    /// <summary>
    /// Shows the content until the user presses q or Esc. When all of it fits into the window it is simply printed, and also in a
    /// pipe, in a file and in a very simple terminal. Ctrl+C throws <see cref="OperationCanceledException"/>.
    /// </summary>
    public void Show(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using PromptTerminal? terminal = UI.Output.IsInteractive ? PromptTerminal.Open(null, pipeIsData: true, TitleText, cancellationToken) : null;
        if (terminal is null || Fits(terminal.Output.Size))
        {
            if (TitleText.Length > 0) UI.Print(new StyledLine(string.Empty).Styled(TitleText, UI.Theme.HeadingStyle));
            PrintAll();
            return;
        }

        Again();
        using var screen = new UiScreen(terminal.Output, terminal.Reader, terminal.Turn);
        try
        {
            ConsoleKeyInfo? key;
            do
            {
                screen.Show(this);
                do
                {
                    key = cancellationToken.CanBeCanceled ? screen.ReadKey(TimeSpan.FromMilliseconds(100)) : screen.ReadKey();
                    cancellationToken.ThrowIfCancellationRequested();
                }
                while (key is null);
            }
            while (HandleKey(key.Value));
        }
        catch (OperationCanceledException) when (screen.HasEnded || screen.IsCtrlC)
        {
            screen.Dispose();
            throw PromptLoop.Quietly(TitleText);
        }
        catch
        {
            // Not only "using": without a catch the runtime would print the exception on the screen that disappears.
            screen.Dispose();
            throw;
        }
    }

    private bool Fits((int Width, int Height) window)
    {
        if (_lines is not null) return false; // more lines can come
        if (PagerText.HasMoreLines(_content, window.Height)) return false;
        PagerText text = PagerText.Of(_content, Math.Max(1, window.Width), Wraps);
        int title = TitleText.Length > 0 ? 1 : 0;
        return text.Columns <= window.Width && text.Head.Count + text.Rows.Count + title < window.Height; // the prompt needs a row too
    }

    /// <summary>
    /// Gives a key of the user to a pager on your own screen, also what a window with <see cref="UiScreen.Mouse"/> says about the wheel. Returns false
    /// when the user wants to close it. Ctrl+C throws <see cref="OperationCanceledException"/>.
    /// </summary>
    public bool HandleKey(ConsoleKeyInfo key)
    {
        if (UiScreen.ReportOf(key) is not { } report) return UiScreen.Give(key, () => Press(key)) ?? true;
        for (int i = 0; report.IsWheel && i < UiScreen.RowsOfTheWheel; i++) Press(UiScreen.Arrow(report));
        return true;
    }

    /// <summary>True for a key that did something, false for one that closes the pager, null for one that means nothing here.</summary>
    private bool? Press(ConsoleKeyInfo key)
    {
        int before = _top;
        bool? used = Use(key);
        if (_top < before) _sticks = false; // who goes up wants to read, and not to follow
        return used;
    }

    private bool? Use(ConsoleKeyInfo key)
    {
        bool control = (key.Modifiers & ConsoleModifiers.Control) != 0;
        if (control && key.Key == ConsoleKey.C) throw PromptLoop.Quietly(TitleText);
        if (KeyBurst.IsPasted && !_typing && _outline is null) return true; // a pasted text is only for a field, its letters are no commands
        if (_help)
        {
            _help = false;
            return true;
        }

        if (_outline is not null) return ChooseHeading(key);
        if (key.Key is ConsoleKey.UpArrow or ConsoleKey.DownArrow or ConsoleKey.PageUp or ConsoleKey.PageDown) _heading = -1;
        switch (key.Key)
        {
            case ConsoleKey.UpArrow: _top--; return true;
            case ConsoleKey.DownArrow: _top++; return true;
            case ConsoleKey.PageUp: _top -= _page; return true;
            case ConsoleKey.PageDown: _top += _page; return true;
        }

        if (_typing)
        {
            Typed(key);
            return true;
        }

        if (key.KeyChar is ']' or '[' or 'o' && Headings.Count > 0) return ToHeading(key.KeyChar);

        _heading = -1;
        switch (key.Key)
        {
            case ConsoleKey.Escape when _word.Length > 0: SearchFor(string.Empty); return true;
            case ConsoleKey.Escape: return false;
            case ConsoleKey.Enter: _top++; return true;
            case ConsoleKey.Home: (_top, _side) = (0, 0); return true;
            case ConsoleKey.End: _top = int.MaxValue / 2; return true;
            case ConsoleKey.LeftArrow: _side -= Sideways; return true;
            case ConsoleKey.RightArrow: _side += Sideways; return true;
            case ConsoleKey.F when control: StartSearch(); return true;
        }

        switch (key.KeyChar)
        {
            case ' ' or 'f': _top += _page; break;
            case 'b': _top -= _page; break;
            case 'd': _top += Math.Max(1, _page / 2); break;
            case 'u': _top -= Math.Max(1, _page / 2); break;
            case 'j': _top++; break;
            case 'k': _top--; break;
            case 'g': _top = 0; break;
            case 'G': _top = int.MaxValue / 2; break;
            case 'w': Wrap(!_wraps); break;
            case '/': StartSearch(); break;
            case 'n': GoToMatch(_at + 1); break;
            case 'N': GoToMatch(_at - 1); break;
            case '?': _help = true; break;
            case 'q': return false;
            default: return null;
        }

        return true;
    }

    private void Typed(ConsoleKeyInfo key)
    {
        if (key.Key == ConsoleKey.Enter)
        {
            _typing = false;
            if (UI.Plain) GoToMatch(_at);
        }
        else if (key.Key == ConsoleKey.Escape || (key.Key == ConsoleKey.Backspace && _editor.Text.Length == 0))
        {
            // Back to the place where the search began.
            (_typing, _top) = (false, _from);
            SearchFor(string.Empty);
        }
        else
        {
            _editor.Press(key);
            // Of a pasted text all of it is looked for, not every beginning.
            if (!KeyBurst.IsPasted && _editor.Text != _word) SearchFor(_editor.Text);
        }
    }

    private void StartSearch()
    {
        (_typing, _from) = (true, _top);
        _editor.Set(string.Empty);
        SearchFor(string.Empty);
    }

    private void SearchFor(string word)
    {
        _word = word;
        _found = _text?.Find(word) ?? [];
        _at = -1;
        if (word.Length == 0)
        {
            _editor.Set(string.Empty);
            return;
        }

        // The first match from the place where the reader is.
        int first = _found.FindIndex(match => match.Row >= _from);
        GoToMatch(Math.Max(0, first));
    }

    /// <summary>After the last match comes the first one again.</summary>
    private void GoToMatch(int match)
    {
        if (_found.Count == 0) return;
        _at = (match + _found.Count) % _found.Count;
        PagerMatch here = _found[_at];
        bool isSeen = here.Row >= _top && here.Row < _top + _page;
        if (UI.Plain)
        {
            // Who listens to the page hears the match first, and not a page after every letter of the word.
            if (!isSeen && !_typing) _top = here.Row;
            _isReached = !_typing;
            return;
        }

        if (!isSeen) _top = here.Row - _page / 3;
        if (_wraps || _text is not { } text) return;
        int column = CharacterWidth.Width(string.Concat(text.Rows[here.Row].Select(part => part.Text))[..here.Start]);
        if (column < _side || column + _word.Length > _side + _room) _side = Math.Max(0, column - _room / 3);
    }

    // ------------------------------------------------------------------ the picture

    private int _room = 80, _digits = 3;

    private protected override bool DrawsTitle => true;

    private protected override bool IsAscii => _style.Ascii;

    // A pager fills the window or the area it stands in. Without one it is a picture of its first rows.
    internal override IEnumerable<UiComponent> Nested => [_content];

    internal override bool WantsHeight => !UiScreen.IsForPipe;

    // Some layouts of a window ask for the natural height first. The place of the reader does not change by that.
    private protected override List<Row> Layout(int width, UiTheme theme) => UiScreen.IsForPipe
        ? Printed(width)
        : (_isInArea && UiScreen.Drawing is not null ? (Pager)MemberwiseClone() : this).Picture(width, int.MaxValue, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme)
    {
        _isInArea = true;
        return Picture(width, height, theme);
    }

    private List<Row> Picture(int width, int height, UiTheme theme)
    {
        bool still = height == int.MaxValue;
        _isOld = _rereads;
        Row title = TitleRow(theme, _style.Tone.Style(theme).Bold());
        bool framed = _style.Frame is not null && width >= 20 && height >= 6;
        int page = _style.PageWidth > 0 ? Math.Min(_style.PageWidth, width < 40 ? width : width - 8) : width, margin = (width - page) / 2;

        List<Row> head = framed || height < 3 ? [] : Head(title, page, height, theme);
        List<Row> below = _help && !still ? Help(page, height, theme) : [];
        int last = height >= 2 && (_style.Line != PagerLine.None || _typing || _word.Length > 0) ? 1 : 0;
        int free = still ? int.MaxValue : Math.Max(1, height - head.Count - below.Count - last - (framed ? 2 : 0));
        List<Row> rows = Text(framed ? page - 4 : page, free, still, theme);
        if (_outline is not null && !still) rows = Outline(framed ? page - 4 : page, free, theme);
        if (framed)
        {
            rows = RowKit.Frame([.. rows.Select(row => row.Pad(page - 4))], page, _style.Frame!, _style.Tone.Style(theme).Bold(false), theme, title.Cut(page - 6));
        }

        rows = [.. head, .. rows, .. below];
        if (margin > 0) rows = [.. rows.Select(row => RowKit.Of(RowKit.Space(margin), default).Put(row))];
        if (last > 0) rows.Add(LastLine(width, page, margin, still, theme));
        return rows;
    }

    private List<Row> Head(Row title, int width, int height, UiTheme theme)
    {
        if (_style.Line == PagerLine.Rule)
        {
            Row line = RowKit.Of(title.Count > 0 ? "── " : string.Empty, theme.BorderStyle);
            if (title.Count > 0) line.Put(title.Cut(Math.Max(1, width - 6))).Put(" ", default);
            return [line.Put(RowKit.Repeat('─', width - line.Columns()), theme.BorderStyle)];
        }

        if (title.Count == 0) return [];
        return height >= 16 ? [title.Cut(width), []] : [title.Cut(width)];
    }

    /// <summary>The visible part of the content in this width, with numbers and the scroll bar.</summary>
    private List<Row> Text(int width, int free, bool still, UiTheme theme)
    {
        // The bar has its place even when it is not needed, so the text does not wrap in another way.
        int bar = _style.ScrollBar && width >= 12 && !IsSaid ? 2 : 0, digits = _style.Numbers && width >= 24 && !IsSaid ? _digits : 0;
        PagerText text = Load(width - bar - (digits > 0 ? digits + 3 : 0), theme);
        while (digits > 0 && text.LineCount.ToString(CultureInfo.InvariantCulture).Length > digits)
        {
            // Fewer columns for the text can make more rows, and more rows can need one more digit.
            digits = _digits = text.LineCount.ToString(CultureInfo.InvariantCulture).Length;
            text = Load(width - bar - digits - 3, theme);
        }

        FollowEnd();
        int count = text.Rows.Count, head = still || free >= text.Head.Count + 3 ? text.Head.Count : 0;
        _room = Math.Max(1, width - bar - (digits > 0 ? digits + 3 : 0));
        _page = still ? Math.Min(RowsOfAPicture, Math.Max(1, count)) : free - head;
        if (!_isPlaced) Place(text);
        _top = Math.Clamp(_top, 0, Math.Max(0, count - _page));
        if (_follows && _top >= count - _page) (_sticks, _seen) = (true, text.LineCount);
        _side = Math.Clamp(_side, 0, Math.Max(0, text.Columns - _room));

        int shown = Math.Min(_page, count - _top);
        ILookup<int, (PagerMatch Match, int Index)> matches = Visible(shown);
        var rows = new List<Row>(_page + head);
        foreach (Row row in text.Head.Take(head))
            rows.Add(RowKit.Of(digits > 0 ? RowKit.Space(digits) + " │ " : string.Empty, theme.BorderStyle).Put(text.Columns > _room ? row.Take(_side, _side + _room) : row));
        for (int i = _top; i < _top + shown; i++)
        {
            Row row = new(Marked(text.Rows[i], i, matches[i], theme)); // a copy, the numbers and the bar must not come into the text
            if (text.Columns > _room) row = row.Take(_side, _side + _room);
            if (digits > 0)
            {
                string number = text.StartsLine(i) ? text.LineOf(i).ToString(CultureInfo.InvariantCulture) : string.Empty;
                row = RowKit.Of(number.PadLeft(digits), theme.MutedStyle).Put(" │ ", theme.BorderStyle).Put(row);
            }

            rows.Add(row);
        }

        if (count == 0 && head == 0) rows.Add(RowKit.Of(Said("(no text)"), theme.MutedStyle));
        while (!still && rows.Count < free) rows.Add([]);
        if (bar > 0 && count > _page) RowMarks.Bar(rows.GetRange(head, rows.Count - head), width - 1, _top, _page, count, theme, IsAscii || theme.Glyphs == ThemeGlyphs.Ascii);
        return rows;
    }

    /// <summary>The place where the reader begins: a line, the end or the first match.</summary>
    private void Place(PagerText text)
    {
        _isPlaced = true;
        (_top, _side) = (_startsAtEnd ? int.MaxValue / 2 : text.RowOf(_startLine), 0);
        if (_word.Length == 0) return;
        _from = _startsAtEnd ? 0 : _top;
        SearchFor(_word);
    }

    private PagerText Load(int width, UiTheme theme)
    {
        width = Math.Max(1, width);
        if (_text is not null && _madeFor == (width, Wraps, theme) && !_isOld) return _lines is null ? _text : WithNewLines(_text, width);
        // The reader stays at the same line when the window gets another width.
        int line = _text is { Rows.Count: > 0 } before ? before.LineOf(Math.Clamp(_top, 0, before.Rows.Count - 1)) : 0;
        double part = _text is { Rows.Count: > 0 } old ? _top / (double)old.Rows.Count : 0;
        bool isNew = !_isPlaced || _text is not { Rows.Count: > 0 };
        bool sameWidth = _madeFor == (width, Wraps, theme);
        _isOld = false;
        (_text, _madeFor) = (_lines is null ? PagerText.Of(_content, width, Wraps) : WithNewLines(PagerText.Growing(Wraps), width), (width, Wraps, theme));
        if (isNew) return _text;
        _top = sameWidth ? _top : _lines is not null || _content is AnsiText || _content.AsText is not null ? _text.RowOf(line) : (int)Math.Round(part * _text.Rows.Count);
        int at = _at;
        _found = _text.Find(_word);
        _at = Math.Min(at, _found.Count - 1);
        return _text;
    }

    private ILookup<int, (PagerMatch Match, int Index)> Visible(int shown)
    {
        var here = new List<(int Row, PagerMatch Match, int Index)>();
        // Every row of a match takes at least one letter of the word, so it does not begin higher than this.
        for (int i = FirstFrom(_top - _word.Length); i < _found.Count && _found[i].Row < _top + shown; i++)
        {
            for (int row = _found[i].Row; row <= _found[i].LastRow; row++) here.Add((row, _found[i], i));
        }

        return here.ToLookup(found => found.Row, found => (found.Match, found.Index));
    }

    /// <summary>The first match in this row or below it. The matches are sorted by their rows.</summary>
    private int FirstFrom(int row)
    {
        int low = 0, high = _found.Count;
        while (low < high)
        {
            int middle = (low + high) / 2;
            if (_found[middle].Row < row) low = middle + 1;
            else high = middle;
        }

        return low;
    }

    /// <summary>The row with its matches. The one the reader is on is filled.</summary>
    private Row Marked(Row row, int number, IEnumerable<(PagerMatch Match, int Index)> matches, UiTheme theme)
    {
        UiStyle hit = RowMarks.Hit(theme), here = RowKit.Filled(Tone.Warning.Color(theme)).Bold();
        foreach (var (match, index) in matches)
        {
            row = RowMarks.Paint(row, i => match.Has(number, i) ? index == _at ? here : hit : null);
        }

        return row;
    }

    // ------------------------------------------------------------------ the last line

    private Row LastLine(int width, int page, int margin, bool still, UiTheme theme)
    {
        int count = _text!.Rows.Count;
        double part = count <= _page ? 1 : Math.Clamp((_top + _page) / (double)count, 0, 1);
        switch (_style.Line)
        {
            case PagerLine.Rule:
            {
                Row line = RowKit.Of("── ", theme.BorderStyle);
                line.Put(Where(width - 6, part, theme)).Put(" ", default);
                return line.Put(RowKit.Repeat('─', width - line.Columns()), theme.BorderStyle);
            }

            case PagerLine.Progress when !_typing && _word.Length == 0:
            {
                string text = Percent(part);
                bool keys = NamesKeys && page >= 40;
                int room = page - (keys ? 16 : 6), done = (int)Math.Round(room * part);
                if (room < 4) return RowKit.Of(text, theme.MutedStyle).Cut(width);
                Row line = RowKit.Of(RowKit.Space(margin), default).Put(RowKit.Repeat('━', done), _style.Tone.Style(theme).Bold(false))
                    .Put(RowKit.Repeat('─', room - done), theme.BorderStyle).Put(text.PadLeft(6), theme.MutedStyle);
                return keys ? line.Put("   q", theme.TextStyle).Put(" " + Said("close"), theme.MutedStyle) : line;
            }

            case PagerLine.Progress:
                return RowKit.Of(RowKit.Space(margin), default).Put(Where(page, part, theme));
            default:
                return still || width < 12 ? Where(width, part, theme)
                    : RowKit.Of(" ", default).Put(Where(width - 2, part, theme)).Pad(width).On(theme.Surface);
        }
    }

    private static string Percent(double part) => string.Create(CultureInfo.InvariantCulture, $"{Math.Floor(part * 100):0} %");

    /// <summary>"12–34 of 310  11 %", the search, and the keys as far as there is room.</summary>
    private Row Where(int room, double part, UiTheme theme)
    {
        room = Math.Max(1, room);
        PagerText text = _text!;
        var row = new Row();
        int most = NamesKeys && room >= 30 ? room - 11 : room; // everybody has to see how to close it
        if (_typing)
        {
            row.Put("/", theme.AccentStyle).Put(_editor.Show(Math.Clamp(room / 3, 4, 40), true, theme.TextStyle, theme.MutedStyle, Caret.Style(theme),
                _editor.Text.Length == 0 ? Said("text to look for") : string.Empty));
        }
        else if (text.Rows.Count > 0)
        {
            int last = Math.Min(text.Rows.Count, _top + _page) - 1;
            Add(string.Create(CultureInfo.InvariantCulture, $"{text.LineOf(_top):N0}–{text.LineOf(last):N0}"),
                " " + Said($"of {text.LineCount:N0}"), theme.TextStyle);
            if (NewLines is > 0 and var more) Add(more == 1 ? Said("1 new line") : Said($"{more:N0} new lines"), string.Empty, theme.AccentStyle);
            else Add(string.Empty, _sticks && _follows ? Said("following") : Percent(part), default);
            if (text.Columns > _room) Add(string.Empty, Said($"columns {_side + 1}–{Math.Min(text.Columns, _side + _room)} of {text.Columns}"), default);
            if (_word.Length > 0) Add($"\"{_word}\"", string.Empty, theme.AccentStyle.Bold(false));
        }

        if (_word.Length > 0) Add(_found.Count == 0 ? Said("not found") : Said($"{_at + 1:N0} of {_found.Count:N0}"), string.Empty,
            _found.Count == 0 ? theme.WarningStyle.Bold(false) : theme.TextStyle);
        int used = row.Columns() + (row.Count > 0 ? 4 : 0), left = room - used;
        if (!NamesKeys || left < 7 || PromptLook.Keys(left, string.Empty, theme, LineKeys(text, left, theme)) is not { Count: > 0 } keys) return row.Cut(room);
        return row.Pad(used).Put(keys);

        void Add(string strong, string quiet, UiStyle style)
        {
            if (row.Count > 0 && row.Columns() + 2 + CharacterWidth.Width(strong) + CharacterWidth.Width(quiet) > most) return;
            if (row.Count > 0) row.Put("  ", default);
            row.Put(strong, style).Put(quiet, theme.MutedStyle);
        }
    }

    /// <summary>The key that shows more of a long text.</summary>
    private (string Key, string What) PageKey => _top > 0 && _top + _page >= _text!.Rows.Count ? ("Home", "start") : ("Space", "next page");

    private (string Key, string What)[] LineKeys(PagerText text, int room, UiTheme theme)
    {
        if (_typing || _outline is not null) return [("Enter", "go there"), ("Esc", "back")];
        if (text.Rows.Count == 0) return EndKeys;
        List<(string, string)> keys = _word.Length > 0 ? [("n", "next"), ("N", "previous"), ("Esc", "end search")]
            : _follows && !_sticks ? [("End", "follow")]
            : text.Rows.Count <= _page ? []
            : [PageKey];
        if (text.Columns > _room) keys.Add(("←→", "sideways"));
        if (_word.Length == 0) keys.Add(("/", "search"));
        if (Headings.Count > 1) keys.Add(("o", "headings"));
        (string, string)[] all = [.. keys, .. EndKeys.Where(key => key.Key != "Esc" || _word.Length == 0), ("?", "all keys")];
        // How to close it is the most important one, so it comes first where the others would take its room.
        return _word.Length > 0 || PromptLook.Keys(int.MaxValue, string.Empty, theme, all[..(keys.Count + 1)]).Columns() <= room ? all : [.. EndKeys, .. keys];
    }

    private List<(string Key, string What)> AllKeys
    {
        get
        {
            List<(string, string)> names = [("↑↓", "one line"), ("Space b", "one page"), ("d u", "half a page"), ("Home End", "start, end")];
            if (!UI.Plain) names.AddRange([("←→", "sideways"), ("w", "wrap long lines")]); // there every line goes on in the next row
            names.AddRange([("/", "search"), ("n N", "next, previous"), ("Esc", "end search"), .. EndKeys]);
            if (Headings.Count > 0) names.AddRange([("o", "headings"), ("] [", "next, previous heading")]);
            return names;
        }
    }

    private List<Row> Help(int width, int height, UiTheme theme)
    {
        List<Row> keys = KeyHelp.Own([.. AllKeys]).ShowAll().RowsFor(width);
        Row line = RowKit.Of("── ", theme.BorderStyle).Put(Said("Keys"), theme.HeadingStyle).Put(" ", default);
        return [.. new List<Row> { line.Put(RowKit.Repeat('─', width - line.Columns()), theme.BorderStyle) }.Concat(keys).Take(Math.Max(0, height - 3))];
    }
}
