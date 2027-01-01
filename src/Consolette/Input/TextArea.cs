using System.Globalization;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Asks for a text with several lines: <c>new TextArea("Release notes").MaxLength(500).Ask()</c>. Enter starts a new line and
/// Ctrl+D ends the text. The keys of a shell work, long lines wrap between words, and a long text scrolls. With Ctrl+O
/// or F4 the user can write in the own editor. The short way is <c>UI.AskText("Release notes")</c>.
/// </summary>
public sealed partial class TextArea : TextPrompt<TextArea, string>
{
    /// <summary>Lines longer than this are hard to read, also in a wide window.</summary>
    private const int WidestLine = 80, WidthOfAPicture = 40;

    private string _note = string.Empty;
    private string? _editor;
    private bool _numbers, _wantsEditor, _asksBack, _enterSends;
    private AnswerHistory? _history;
    private int _top, _page = 5, _goal = -1;
    private bool _stands; // the mouse marks what is seen, so it does not scroll
    private WrappedText _wrapped = new(string.Empty, WidthOfAPicture);

    /// <summary>Creates the question.</summary>
    public TextArea(StyledLine? label = null, IInputReader? reader = null) : base(label, reader) => Editor.Lines = true;

    /// <summary>Creates a text field that reads from <paramref name="reader"/>.</summary>
    public TextArea(IInputReader reader) : this(null, reader)
    {
    }

    /// <summary>The user has to type something.</summary>
    public TextArea Required(StyledLine? message = null)
    {
        Needed = message.Or(Said("Please type something"));
        return this;
    }

    /// <summary>Shows the number of every line at the left side.</summary>
    public TextArea LineNumbers(bool show = true)
    {
        _numbers = show;
        return this;
    }

    /// <summary>
    /// The program for Ctrl+O and F4, for example <c>"code --wait"</c>. Without this the variables VISUAL and EDITOR say which one it is.
    /// An empty text turns it off.
    /// </summary>
    public TextArea EditIn(string command)
    {
        _editor = command?.Trim() ?? string.Empty;
        return this;
    }

    /// <summary>Shows the text in the colors of a language while it is typed: <c>.Language("json")</c>. <see cref="CodeLanguages.All"/> has the names.</summary>
    public TextArea Language(string name)
    {
        Colors = new TypedColors(name);
        return this;
    }

    /// <summary>
    /// For a chat: Enter sends the text, and the field begins with one row and grows. Shift+Enter, Alt+Enter and Ctrl+J start a new line.
    /// Not every terminal can tell Shift+Enter from Enter, Ctrl+J works in all of them.
    /// </summary>
    public TextArea EnterSends(bool sends = true)
    {
        _enterSends = sends;
        return this;
    }

    /// <summary>In the first row the arrow up brings back the older answers. The new answer is added to the end of the list.</summary>
    public TextArea History(IList<string> answers)
    {
        _history = new AnswerHistory(answers);
        return this;
    }

    /// <summary>
    /// Keeps the last 500 answers under this name, also after the end of the program. In the first row the arrow up brings them back. Only the
    /// user can read them. The path of a file works too.
    /// </summary>
    public TextArea History(string name)
    {
        _history = new AnswerHistory(name);
        return this;
    }

    // ------------------------------------------------------------------ keys

    /// <summary>Who sits at the other end of a connection gets no program of this computer: an editor can open every file and start others.</summary>
    private string EditorCommand => RemoteTerminal.Now is not null ? string.Empty : _editor ?? ExternalEditor.Command;

    /// <summary>The window of this computer is an old one of Windows, which has rules of its own for a pasted text.</summary>
    private static bool IsWindows => OperatingSystem.IsWindows() && RemoteTerminal.Now is null;

    // Ctrl+J and a new line that is pasted without marks arrive as Ctrl+Enter on Linux and macOS. They must not end the text.
    private protected override bool Ends(ConsoleKeyInfo key) =>
        (key.Key == ConsoleKey.D && key.Modifiers == ConsoleModifiers.Control)
        || (_enterSends ? Sends(key) : key.Key == ConsoleKey.Enter && (key.Modifiers & (ConsoleModifiers.Alt | ConsoleModifiers.Control)) != 0 && (key.KeyChar != '\n' || IsWindows));

    /// <summary>The old window of Windows gives a pasted text as keys, so there an Enter between other keys is a new line.</summary>
    private static bool Sends(ConsoleKeyInfo key) =>
        key is { Key: ConsoleKey.Enter, Modifiers: 0, KeyChar: not '\n' } && !(IsWindows && (KeyBurst.Begins || KeyBurst.GoesOn));

    private protected override string? EnterDoes => _enterSends ? null : Said("new line");

    private protected override bool TakesLines => true;

    private protected override bool TellsShiftEnter => _enterSends;

    private protected override bool Use(ConsoleKeyInfo key)
    {
        (_note, _asksBack, _stands) = (string.Empty, false, false);
        bool control = (key.Modifiers & ConsoleModifiers.Control) != 0, shift = (key.Modifiers & ConsoleModifiers.Shift) != 0;
        int step = key.Key switch
        {
            ConsoleKey.UpArrow => -1,
            ConsoleKey.DownArrow => 1,
            ConsoleKey.P when control => -1,
            ConsoleKey.N when control => 1,
            ConsoleKey.PageUp => 1 - _page,
            ConsoleKey.PageDown => _page - 1,
            _ => 0,
        };
        if (step != 0) return MoveRows(step, marks: shift);
        _goal = -1;
        switch (key.Key)
        {
            case ConsoleKey.F4:
            case ConsoleKey.O when control:
                return _wantsEditor = EditorCommand.Length > 0;
            case ConsoleKey.Home when control: return MoveTo(0, shift);
            case ConsoleKey.End when control: return MoveTo(Text.Length, shift);
            case ConsoleKey.Enter:
            case ConsoleKey.J when control: return Editor.Insert('\n');
            // In a form Tab goes to the next field.
            case ConsoleKey.Tab: return !InForm && key.Modifiers == 0 && Editor.Insert('\t');
            case ConsoleKey.None when key.KeyChar is '\n' or '\t': return Editor.Insert(key.KeyChar);
        }

        int before = Editor.Changes;
        bool used = Editor.Press(key);
        if (Editor.Changes != before) _history?.Leave();
        return used;
    }

    /// <summary>A click puts the cursor there, and behind a row to its end.</summary>
    private protected override bool Clicked(UiClick click)
    {
        if (ClickMap.IndexOf(click.Item) is not { } at) return false;
        WrappedText rows = Wrapped(_wrapped.Width);
        (_goal, _note, _asksBack, _stands) = (-1, string.Empty, false, true);
        Editor.PointAt(click.IsBehind ? rows.Place(rows.Find(at).Row, int.MaxValue) : at, click);
        return true;
    }

    /// <summary>Above and below the rows that are seen the text scrolls, the faster the further away the pointer is.</summary>
    private protected override bool Dragged(MarkDrag drag)
    {
        if (ClickMap.IndexOf(drag.Item) is not { } at) return false;
        WrappedText rows = Wrapped(_wrapped.Width);
        int count = rows.Rows.Count, to = rows.Find(at).Row + (drag.Rows != 0 ? drag.Rows : drag.Edge);
        _stands = drag.Rows == 0 && (drag.Edge == 0 || to < 0 || to >= count);
        if (_stands) return !drag.Rests && Editor.DragTo(at, drag.Side);
        if (to < 0) return Editor.DragTo(0, side: -1);
        return to >= count ? Editor.DragTo(Text.Length, side: 1) : Editor.DragTo(rows.Place(to, Math.Max(0, drag.Column)), Math.Sign(Math.Min(0, drag.Column)));
    }

    private protected override int WheelSteps => 3;

    /// <summary>Moves the cursor, with <paramref name="marks"/> also the end of what is marked. False when nothing has changed.</summary>
    private bool MoveTo(int place, bool marks = false)
    {
        (int cursor, (int, int) marked) = (CursorPosition, Editor.Marked);
        Editor.MoveTo(place, marks);
        return CursorPosition != cursor || Editor.Marked != marked;
    }

    /// <summary>Up and down go through the visible rows and come back to the same column after a short one.</summary>
    private bool MoveRows(int by, bool marks)
    {
        WrappedText rows = Wrapped(_wrapped.Width);
        (int row, int column) = rows.Find(CursorPosition);
        if (_goal < 0) _goal = column;
        int to = Math.Clamp(row + by, 0, rows.Rows.Count - 1);
        // In a form the arrows leave the text at its first and last row. Alone they go to the start or the end of it.
        if (to == row && marks) return MoveTo(by < 0 ? 0 : Text.Length, marks) || InForm; // who marks a text does not leave it
        if (to == row) return !InForm && (TurnHistory(Math.Sign(by)) || MoveTo(by < 0 ? 0 : Text.Length));
        return MoveTo(rows.Place(to, _goal), marks);
    }

    private bool TurnHistory(int by)
    {
        if (_history?.Turn(by, Text) is not { } text) return false;
        text = Clean(text);
        // Up goes on to the older one at once, so the cursor stays in the first row then.
        Editor.Replace(text, by < 0 && text.IndexOf('\n') is >= 0 and var end ? end : text.Length, joins: true);
        _goal = -1;
        return true;
    }

    private protected override void Finished(string answer) => _history?.Add(answer);

    private WrappedText Wrapped(int width)
    {
        if (!_wrapped.IsOf(Text, width)) _wrapped = new WrappedText(Text, width);
        return _wrapped;
    }

    /// <summary>Esc after a long text is often a mistake, so it is asked once.</summary>
    private protected override bool Escaped()
    {
        if (_asksBack || InForm || Text.Length == 0 || Text == Given.Start) return false;
        (_asksBack, _note) = (true, Said("Esc again throws the text away"));
        return true;
    }

    private protected override Action? TakeOutside()
    {
        if (!_wantsEditor) return null;
        _wantsEditor = false;
        return () =>
        {
            string text = Text;
            if (ExternalEditor.Edit(EditorCommand, ref text) is { } problem) _note = problem;
            else if (text != Text) Editor.Replace(text, text.Length);
        };
    }

    // ------------------------------------------------------------------ the answer

    private protected override bool TryRead(out string answer, out string problem)
    {
        answer = Text.Length == 0 && HasDefault ? DefaultValue : Text;
        int over = answer.Length - Editor.MaxLength;
        problem = Needed is not null && string.IsNullOrWhiteSpace(answer) ? Said(Needed)
            : over > 0 ? over == 1 ? Said("The text is 1 character too long") : Said($"The text is {over} characters too long") : string.Empty;
        return problem.Length == 0;
    }

    private protected override string Clean(string text) => ExternalEditor.Clean(text);

    private protected override string Aside => string.Empty;

    private protected override Row Describe(string answer, UiTheme theme)
    {
        if (string.IsNullOrWhiteSpace(answer)) return RowKit.Of(Said("(empty)"), theme.MutedStyle);
        string[] lines = answer.ReplaceLineEndings("\n").Split('\n');
        string first = RowKit.Clean(Array.Find(lines, line => !string.IsNullOrWhiteSpace(line))!.Replace('\t', ' ').Trim());
        if (lines.Length == 1) return RowKit.Of(first, theme.AccentStyle.Bold(false));
        // The number of lines stays visible: the first line is made shorter for it.
        string more = " " + Said($"… {lines.Length} lines");
        int room = (Room > 0 ? Room : UI.Output.Width) - CharacterWidth.Width(LabelText) - 4 - more.Length;
        return RowKit.Of(RowKit.Shorten(first, Math.Max(12, room)).TrimEnd('…'), theme.AccentStyle.Bold(false)).Put(more, theme.MutedStyle);
    }

    private protected override void Clear()
    {
        base.Clear();
        _history?.Leave();
        (_top, _goal, _note, _asksBack, _wantsEditor, _stands) = (0, -1, string.Empty, false, false, false);
    }

    // ------------------------------------------------------------------ the picture

    private protected override PromptParts Inside(UiTheme theme, bool active) => With(theme, typed: true, body: (room, rows) => Area(theme, active, room, rows), keys: room =>
    {
        // The key that ends the text is the one that nobody can guess, so it stays also in a very narrow window.
        if (room < 11) return RowKit.Of(_enterSends ? "Enter" : "Ctrl+D", theme.TextStyle);
        (string, string)[] keys = _enterSends ? [("Enter", "send"), NewLineKey, ("Esc", "cancel")]
            : [("Ctrl+D", "done"), ("Enter", "new line"), ("Esc", "cancel")];
        // The editor of this computer is not in a picture: that looks the same everywhere.
        if (EditorCommand.Length > 0 && (IsAsked || _editor is not null)) keys = [.. keys, ("Ctrl+O", "editor")];
        return PromptLook.Keys(room, string.Empty, theme, keys);
    });

    /// <summary>The key for a new line where Enter sends the text. Not every terminal tells Shift+Enter from Enter.</summary>
    private (string Key, string Text) NewLineKey => (IsAsked && TerminalDetection.TellsShiftEnter() ? "Shift+Enter" : "Ctrl+J", "new line");

    /// <summary>The sign before the first row and the one before all others.</summary>
    private (string First, string Other) Edge(PromptStyle look, int room) =>
        IsBare || InForm || room < 8 || look.Frame is not null || look.Side is not null ? (string.Empty, string.Empty)
        : look.Pointer is { } pointer ? (pointer, RowKit.Space(CharacterWidth.Width(pointer)))
        : look.Filled || look.Line is not null ? (" ", " ")
        : ("│ ", "│ ");

    private List<Row> Area(UiTheme theme, bool active, int room, int left)
    {
        if (IsSpoken) return SaidArea(theme, active, room);
        PromptStyle look = Look;
        UiStyle color = look.Tone.Style(theme).Bold(false);
        (string first, string other) = Edge(look, room);
        string note = _note.Length > 0 ? _note : active ? Editor.Note : string.Empty;
        bool line = look.Line is not null && first.Length > 0 && left > 2, counts = Editor.MaxLength < int.MaxValue && (left > 3 || InForm), says = note.Length > 0;
        int numbers = _numbers && room >= 16 ? Math.Max(2, Wrapped(_wrapped.Width).Lines.ToString(CultureInfo.InvariantCulture).Length) + 2 : 0;

        // One column more than the text is for the cursor, two are for the bar at the side.
        int most = Math.Max(1, Math.Min(room - first.Length - numbers, WidestLine)), width = Math.Max(1, most - 1);
        int others = (line ? 1 : 0) + (counts ? 1 : 0) + (says ? 1 : 0);
        int high = Math.Max(1, left == int.MaxValue ? int.MaxValue : left - others);
        int page = InForm || HasArea ? high : left == int.MaxValue ? 10 : Math.Min(high, Math.Max(10, left / 2));
        WrappedText text = Wrapped(width);
        bool scrolls = text.Rows.Count > page;
        if (scrolls) text = Wrapped(width = Math.Max(1, width - 2));
        _page = Math.Max(2, page);

        int count = Math.Min(page, text.Rows.Count), at = text.Find(CursorPosition).Row;
        if (!(active && _stands && Editor.IsMarked)) _top = active ? Math.Clamp(_top, Math.Max(0, at - count + 1), at) : 0;
        _top = Math.Clamp(_top, 0, text.Rows.Count - count);
        var rows = new List<Row>();
        bool clicks = UiScreen.TakesClicks(this);
        if (Text.Length == 0)
        {
            rows.AddRange(Example(theme, active, width).Take(page));
        }
        else
        {
            for (int i = _top; i < _top + count; i++)
            {
                Row row = text.Show(i, active ? CursorPosition : -1, theme.TextStyle, Caret.Style(theme), Colors?.Of(Text, theme), active ? Editor.Marked : default);
                if (clicks) row = Clickable(row, text, i);
                if (numbers > 0)
                {
                    string number = text.Rows[i].Line is > 0 and var n ? n.ToString(CultureInfo.InvariantCulture) : string.Empty;
                    row = RowKit.Of(number.PadLeft(numbers - 2) + "  ", active && i == at ? color : theme.MutedStyle).Put(row);
                }

                rows.Add(row);
            }
        }

        // An empty text already looks like a place for more than one line. A picture is as wide as its text needs.
        while (rows.Count < Math.Min(_enterSends ? 1 : 3, page))
            rows.Add(clicks && Text.Length > 0 ? RowKit.Of(RowKit.Space(numbers), default).Put(ClickMap.Mark(RowKit.Of(" ", default), this, ClickMap.TextAt(Text.Length))) : []);
        int wide = IsAsked ? most + numbers : Math.Min(most + numbers, Math.Max(WidthOfAPicture, RowKit.Widest(rows) + (scrolls ? 2 : 0)));
        if (scrolls) RowMarks.Bar(rows, wide - 1, _top, count, text.Rows.Count, theme);
        rows[0].Pad(wide);
        if (counts) rows.Add(Counter(theme, wide));
        rows = [.. rows.Select((row, i) => RowKit.Of(i == 0 ? first : other, look.Pointer is null && !line ? theme.BorderStyle : color).Put(row))];
        if (line) rows.Add(RowKit.Of(RowKit.Repeat(look.Line!.Value, Math.Min(room, wide + 1)), color));
        if (says) rows.Add(RowKit.Of(RowKit.Space(first.Length), default).Put(RowKit.Shorten("! " + note, Math.Max(1, room - first.Length)), theme.WarningStyle.Bold(false)));
        return rows;
    }

    /// <summary>Every character is a place for the cursor. An empty row gets a blank for it.</summary>
    private Row Clickable(Row row, WrappedText text, int number) =>
        ClickMap.Each(row.Columns() > 0 ? row : RowKit.Of(" ", default), this, column => ClickMap.TextAt(text.Place(number, column)));

    /// <summary>The placeholder, or the text that is taken when nothing is typed.</summary>
    private List<Row> Example(UiTheme theme, bool active, int width)
    {
        string text = Given.Example.Length > 0 ? Given.Example : HasDefault ? DefaultValue.ReplaceLineEndings("\n") : string.Empty;
        var rows = new WrappedText(text, width);
        return [.. rows.Rows.Select((_, i) => rows.Show(i, active ? 0 : -1, theme.MutedStyle, Caret.Style(theme)))];
    }

    private Row Counter(UiTheme theme, int width)
    {
        int now = Text.Length, most = Editor.MaxLength;
        UiStyle color = now >= most ? theme.ErrorStyle : now >= most * 0.9 ? theme.WarningStyle : theme.MutedStyle;
        return RowKit.Of(string.Create(CultureInfo.InvariantCulture, $"{now} / {most}"), color.Bold(false)).Aligned(width, TextAlignment.Right);
    }
}
