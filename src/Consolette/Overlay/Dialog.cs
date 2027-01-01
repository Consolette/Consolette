namespace Consolette;

/// <summary>
/// A question with buttons: <c>new Dialog("Save the changes?").Button("Save").Button("Discard", Tone.Error).Button("Cancel").Ask()</c>
/// returns the text of the button. In a full screen it lies on the picture and gives it back, outside it is a normal question.
/// Anything can stand in it, also a <see cref="Form"/>. The short way for yes and no is <c>UI.Dialog("Delete 3 files?")</c>.
/// </summary>
public sealed partial class Dialog : Prompt<Dialog, string>
{
    /// <summary>A sentence is easy to read as long as its rows are not too long.</summary>
    private const int TextColumns = 56, LeastColumns = 28;

    private sealed record Choice(string Text, Tone Tone);

    private readonly List<Choice> _buttons = [];
    private readonly List<UiComponent> _content = [];
    private IInnerForm? _form;
    private string? _way;
    private DialogStyle? _look;
    private bool _inForm, _moved;
    private int _at, _top, _hidden;

    /// <summary>Creates the dialog. Without a button it has one, "OK".</summary>
    public Dialog(StyledLine? title = null, IInputReader? reader = null) : base(title, reader)
    {
    }

    /// <summary>Puts something into the dialog: a text, a table, a whole <see cref="Form"/>, or one question that has its answer afterwards.</summary>
    public Dialog Show(UiComponent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (content is IFormInput question)
        {
            if (_form is not null) throw new ArgumentException("A dialog can have one form. Put all questions into it.", nameof(content));
            _form = question as IInnerForm ?? new Form().Question(question);
            _form.IsInDialog = true;
            _form.Inner.Reopen(); // another dialog can have asked it before
            _inForm = true;
        }

        _content.Add(content);
        return this;
    }

    /// <summary>
    /// Adds a button. Its first free letter presses it. The first button is the one for Enter; when it is red, the last one is,
    /// so nobody deletes something by accident. <see cref="Prompt{TSelf,TResult}.Default"/> chooses another one.
    /// </summary>
    public Dialog Button(StyledLine text, Tone tone = Tone.Accent)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text?.PlainText, nameof(text));
        _buttons.Add(new Choice(text.PlainText, tone));
        return this;
    }

    /// <summary>
    /// Sets the button that Esc presses, normally the last one. A form is not checked for it; when it has only one button, Esc cancels the dialog.
    /// </summary>
    public Dialog Cancel(string button)
    {
        _way = button;
        return this;
    }

    /// <summary>Applies a preset from <see cref="DialogStyles"/>.</summary>
    public Dialog Style(DialogStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    // ------------------------------------------------------------------ buttons

    private static readonly Choice Ok = new("OK", Tone.Accent);

    private List<Choice> Buttons => _buttons.Count == 0 ? [Ok] : _buttons;

    /// <summary>The button of Esc, or -1: the only button of a form takes its answers, so it is no way out.</summary>
    private int Way => Find(_way) is >= 0 and var at ? at : _form is not null && Buttons.Count == 1 ? -1 : Buttons.Count - 1;

    private int Find(string? text) => Buttons.ToList().FindIndex(button => string.Equals(button.Text, text, StringComparison.OrdinalIgnoreCase));

    /// <summary>The button of Enter.</summary>
    private int Start => HasDefault && Find(DefaultValue) is >= 0 and var at ? at : Buttons[0].Tone == Tone.Error ? Math.Max(0, Way) : 0;

    private int At => _moved ? Math.Clamp(_at, 0, Buttons.Count - 1) : Start;

    private void Go(int at) => (_at, _moved, _inForm) = (at, true, false);

    /// <summary>The letters that press the buttons: the first one that no button before it has.</summary>
    private List<int> Letters()
    {
        var used = new HashSet<char>();
        var places = new List<int>();
        foreach (Choice button in Buttons)
        {
            int place = -1;
            for (int i = 0; i < button.Text.Length && place < 0; i++)
            {
                if (char.IsLetterOrDigit(button.Text[i]) && used.Add(char.ToUpperInvariant(button.Text[i]))) place = i;
            }

            places.Add(place);
        }

        return places;
    }

    private int ButtonOf(char typed)
    {
        List<int> letters = Letters();
        for (int i = 0; i < letters.Count; i++)
        {
            if (letters[i] >= 0 && char.ToUpperInvariant(Buttons[i].Text[letters[i]]) == char.ToUpperInvariant(typed)) return i;
        }

        return -1;
    }

    // ------------------------------------------------------------------ keys

    private protected override bool Use(ConsoleKeyInfo key)
    {
        bool back = key.Key == ConsoleKey.Tab && (key.Modifiers & ConsoleModifiers.Shift) != 0;
        if (_inForm)
        {
            if (((IQuestion)_form!).Handle(key)) return true;
            if (key.Key is not (ConsoleKey.Tab or ConsoleKey.DownArrow) || (back && Leave())) return false;
            Go(back ? Buttons.Count - 1 : Start);
            return true;
        }

        if (key.Key == ConsoleKey.Tab && !back && Leave()) return false;

        int step = key.Key switch
        {
            ConsoleKey.Tab => back ? -1 : 1,
            ConsoleKey.RightArrow => 1,
            ConsoleKey.LeftArrow => -1,
            _ => 0,
        };
        if (step != 0)
        {
            int next = At + step;
            // Tab goes round through the form, the arrows only through the buttons.
            if (_form is not null && key.Key == ConsoleKey.Tab && (next < 0 || next >= Buttons.Count)) ToForm(last: next < 0);
            else Go((next + Buttons.Count) % Buttons.Count);
            return true;
        }

        if (key.Key is ConsoleKey.UpArrow or ConsoleKey.DownArrow or ConsoleKey.PageUp or ConsoleKey.PageDown or ConsoleKey.Home or ConsoleKey.End) return Turn(key.Key);
        if (key.Key == ConsoleKey.Spacebar)
        {
            Press(At);
            return true;
        }

        if (key.KeyChar <= ' ' || KeyBurst.IsPasted || (key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0 || ButtonOf(key.KeyChar) is < 0) return false;
        Press(ButtonOf(key.KeyChar));
        return true;
    }

    /// <summary>In a window with other parts Tab does not go round in the dialog, but to the next part. The arrows go to another button.</summary>
    private bool Leave()
    {
        _wasLeft = IsAmongOthers;
        return IsAmongOthers;
    }

    // What a question needs besides its keys, it gets in a dialog too: Enter in a long text, items that load, the editor of the user, work of the program.
    private protected override bool Ends(ConsoleKeyInfo key) => _inForm ? _form!.Inner.Ends(key) : base.Ends(key);

    private protected override bool TakesLines => _form?.Inner.TakesLines == true;

    private protected override bool Proceed(bool now) => _form?.Inner.Proceed(now) == true;

    private protected override void StopWork() => _form?.Inner.StopWork();

    private protected override Action? TakeOutside() => _form?.Inner.TakeOutside();

    private protected override Action? TakeWork() => _form?.Inner.TakeWork();

    private protected override IMarking? Marking => _inForm ? _form?.Inner.Marking : null;

    private protected override bool Holds(IKeyTaker part) => _form is not null && (ReferenceEquals(_form.Inner, part) || _form.Inner.Holds(part));

    private protected override int WheelSteps => _hidden > 0 && _form is null ? 3 : 0;

    /// <summary>A click presses a button, or goes into the form.</summary>
    private protected override bool Clicked(UiClick click)
    {
        if (click.Inner is { } inner)
        {
            bool before = _inForm;
            _inForm = true;
            return _form!.Inner.Click(Within(inner, click), TakeEnter) || !before;
        }

        if (click.Item < 0 || click.Item >= Buttons.Count) return false;
        _inForm = false;
        Go(click.Item);
        TakeEnter();
        return true;
    }

    private protected override bool HasMenu => _form?.Inner.HasMenu == true;

    private protected override bool Offers(UiClick click) => click.Inner is { } inner && _form!.Inner.Offers(Within(inner, click));

    private protected override bool MenuClicked(UiClick click)
    {
        if (!Offers(click)) return false;
        _inForm = true;
        return _form!.Inner.Click(Within(click.Inner!, click), null);
    }

    private UiClick Within(IKeyTaker inner, UiClick click) => ReferenceEquals(_form!.Inner, inner) ? click with { Inner = null } : click;

    private protected override Action? TakeMenu() => _form?.Inner.TakeMenu();

    private void ToForm(bool last)
    {
        _inForm = true;
        _form!.GoToEnd(last);
    }

    /// <summary>Up and down: a long text scrolls, else they go to another row of buttons or back into the form.</summary>
    private bool Turn(ConsoleKey key)
    {
        int page = key switch { ConsoleKey.PageUp or ConsoleKey.PageDown => 8, ConsoleKey.Home or ConsoleKey.End => Math.Max(1, _hidden), _ => 1 };
        int step = key is ConsoleKey.UpArrow or ConsoleKey.PageUp or ConsoleKey.Home ? -1 : 1;
        if (_hidden > 0 && _form is null)
        {
            _top = Math.Clamp(_top + step * page, 0, _hidden);
            return true;
        }

        if (_form is not null && step < 0 && (At == 0 || !Lined)) ToForm(last: true);
        else Go(Math.Clamp(At + step, 0, Buttons.Count - 1));
        return true;
    }

    private void Press(int button)
    {
        Go(button);
        if (button == Way || _form is null || _form.CheckAll()) AnswersNow = true;
        else _inForm = true;
    }

    private protected override void Enter()
    {
        if (_inForm)
        {
            if (!_form!.Next()) Go(Start);
            return;
        }

        Press(At);
        if (!AnswersNow) return;
        AnswersNow = false;
        base.Enter();
    }

    private protected override bool Escaped()
    {
        if (Way < 0) return false;
        Go(Way);
        ((IQuestion)this).Accept(finish: true);
        return true;
    }

    // ------------------------------------------------------------------ the answer

    private protected override bool TryRead(out string answer, out string problem)
    {
        (answer, problem) = (Buttons[At].Text, string.Empty);
        if (_form is null || At == Way) return true;
        if (((IQuestion)_form).Accept(finish: false)) return true;
        _inForm = true;
        return false;
    }

    // The program reads the answers from its form, so the form is answered together with the dialog.
    private protected override void Finished(string answer)
    {
        if (_form is not null && Find(answer) != Way) _form.Inner.Finish();
    }

    private protected override void Reopen()
    {
        base.Reopen();
        _form?.Inner.Reopen();
    }

    private protected override bool ChecksWhileTyping => false;

    private protected override IReadOnlyList<IQuestion> Questions => _form is null ? [] : ((IQuestion)_form).Parts;

    private protected override string? HeadingOf(IQuestion question) => _form?.Inner.HeadingOf(question);

    // The button that leaves the dialog does not wait for a slow check.
    private protected override bool HasSlowCheck => base.HasSlowCheck || (_form is not null && At != Way && ((IQuestion)_form).IsSlow);

    private protected override async Task<string?> CheckSlowly(string answer, CancellationToken cancellationToken)
    {
        if (_form is not null && ((IQuestion)_form).CheckSlowly(cancellationToken) is { } check && await check.ConfigureAwait(false) is { Length: > 0 } problem) return problem;
        return base.CheckSlowly(answer, cancellationToken) is { } own ? await own.ConfigureAwait(false) : null;
    }

    private protected override bool TakeSlowProblem(string problem)
    {
        if (_form is null) return false;
        ((IQuestion)_form).EndCheck(problem);
        _inForm = true;
        return true;
    }

    private protected override string? ReadLine(string line)
    {
        line = line.Trim();
        if (line.Length == 0 && HasDefault) return null;
        int at = Find(line);
        if (at < 0 && line.Length == 1) at = ButtonOf(line[0]);
        if (at < 0 && Buttons.Count == 2 && Answers.YesOrNo(line) is { } yes) at = yes ? 1 - Way : Way;
        if (at < 0) return Said($"Please use one of these: {string.Join(", ", Buttons.Select(button => button.Text))}.");
        Go(at);
        return null;
    }

    private protected override void Clear()
    {
        (_moved, _top) = (false, 0);
        _inForm = _form is not null;
        if (_form is not null) ((IQuestion)_form).Reset();
    }

    private protected override string Aside => string.Empty;

    private protected override Row Describe(string answer, UiTheme theme)
    {
        int at = Find(answer);
        UiStyle color = at == Way && Buttons.Count > 1 ? theme.TextStyle : at >= 0 && Buttons[at].Tone == Tone.Error ? theme.ErrorStyle : theme.SuccessStyle;
        return RowKit.Of(answer, color.Bold(false));
    }

    // ------------------------------------------------------------------ the picture

    private DialogStyle Shape => _look ?? (UI.Prompts.Style.Ascii ? DialogStyles.Ascii : Buttons[0].Tone == Tone.Error ? DialogStyles.Danger : DialogStyles.Window);

    private protected override bool IsAscii => Shape.Ascii || base.IsAscii;

    private protected override LayerPlace? OnTop => new(Shape.Overlay, Shape.Spot, Shape.Wide);

    private protected override PromptParts Inside(UiTheme theme, bool active) =>
        With(theme, body: (room, rows) => IsSpoken ? [.. Content(theme, active, room, rows), .. SaidButtons(theme, active, room)] : Content(theme, active, room, rows));

    private protected override string? EnterDoes => _inForm ? "next" : null;

    private protected override (string Key, string What)[] ChangesWith => _inForm ? _form!.Inner.ChangesWith : Buttons.Count == 1 ? [] : [(Lined && _hidden == 0 && !IsSpoken ? "↑↓" : "←→", "move")];

    private bool Lined { get; set; }

    private protected override List<Row> Paint(UiTheme theme, bool active, int width, int limit)
    {
        if (limit == int.MaxValue) return Paint(theme, active, width, limit, Shape);
        int top = _top;
        List<Row> all = Paint(theme, active, width, int.MaxValue, Shape);
        if (all.Count <= limit) return all;
        _top = top; // without a limit nothing scrolls
        return Paint(theme, active, width, limit, Shape);
    }

    private List<Row> Paint(UiTheme theme, bool active, int width, int limit, DialogStyle look)
    {
        PromptParts parts = Inside(theme, active);
        UiStyle main = look.Tone.Style(theme).Bold(false);
        bool open = (look.Frame.Sides & (PaneSides.Top | PaneSides.Bottom)) == 0; // only a background: it needs an edge above and below
        var frame = new Frame(look.Frame, theme) { Sides = width < 16 ? 0 : 2, Rows = open && limit > 9 ? 1 : 0 };
        bool framed = width >= 10 && limit >= 6;
        int room = Math.Max(1, width - (framed ? frame.Across : 0));

        Row title = parts.Question;
        if (title.Count > 0)
        {
            title = [.. title.Select(s => new TextSegment(s.Text, s.Style == theme.TextStyle.Bold() ? main.Bold() : s.Style))];
            if (look.Sign.Length > 0 && width >= 20) title = RowKit.Of(look.Sign + " ", main.Bold()).Put(title);
        }

        bool inLine = framed && !look.Centered && title.Columns() + 6 <= width;
        List<Row> head = inLine || title.Count == 0 ? [] : TextLayout.Wrap(title, room);
        List<Row> problem = parts.Busy.Length > 0 ? RowKit.Wrap(parts.Busy, theme.MutedStyle, room)
            : parts.Problem.Length > 0 ? [.. RowKit.Wrap(parts.Problem, theme.ErrorStyle.Bold(false), Math.Max(1, room - 2)).Select((row, i) => RowKit.Of(i == 0 ? "✗ " : "  ", theme.ErrorStyle).Put(row))]
            : parts.Help.Count > 0 ? TextLayout.Wrap(parts.Help, room) : [];
        List<Row> buttons = ButtonRows(theme, active && !_inForm, room, look, limit);

        // In a low window the empty rows go first. Then many buttons scroll, the content gets what is left, and the end of the title goes.
        int used = problem.Count + (framed ? frame.Down + (inLine && look.Frame.TitleBand ? 1 : 0) : 0);
        int both = limit - used - head.Count; // for the content and the buttons
        if (Lined && buttons.Count > 1 && limit < int.MaxValue)
        {
            int top = _top, wanted = _content.Count == 0 ? 0 : Content(theme, active, room, int.MaxValue).Count;
            _top = top; // without a limit nothing scrolls
            if (buttons.Count + wanted > both) buttons = Near(buttons, Math.Max(1, both - Math.Min(wanted, both / 2)), room, theme);
        }

        used += buttons.Count;
        if (head.Count > Math.Max(1, limit - used)) head = head.GetRange(0, Math.Max(1, limit - used));
        used += head.Count;
        List<Row> content = Fits() ? parts.Body!(room, limit == int.MaxValue ? limit : Math.Max(1, limit - used)) : [];
        int free = limit == int.MaxValue ? 9 : limit - used - content.Count;
        bool gapAbove = free >= 3, gapBelow = free >= 2, gapEnd = free >= 1;

        int inner = Math.Max(Math.Max(RowKit.Widest([.. head, .. problem, .. content]), RowKit.Widest(buttons)), Math.Min(room, LeastColumns));
        if (inLine) inner = Math.Max(inner, title.Columns() + 6 - frame.Across);
        if (look.Wide && OnScreen) inner = room;
        inner = Math.Min(inner, room);
        TextAlignment side = look.Centered ? TextAlignment.Center : TextAlignment.Left;

        var rows = new List<Row>();
        if (gapAbove && framed && frame.Rows == 0) rows.Add([]);
        rows.AddRange(head.Select(row => row.Aligned(inner, side)));
        if (gapEnd && head.Count > 0 && content.Count > 0) rows.Add([]);
        bool isText = _content.TrueForAll(part => part.AsText is not null);
        rows.AddRange(content.Select(row => isText ? row.Aligned(inner, side) : row));
        if (problem.Count > 0 && gapEnd) rows.Add([]);
        rows.AddRange(problem.Select(row => row.Aligned(inner, side)));
        if (gapBelow && rows.Count > 0) rows.Add([]);
        if (Lined) buttons = [.. buttons.Select(row => row.Pad(RowKit.Widest(buttons)))]; // the names stay below each other
        rows.AddRange(buttons.Select(row => row.Aligned(inner, Lined && !look.Centered ? TextAlignment.Left : look.ButtonsAt)));
        if (framed) rows = new Frame(look.Frame, theme) { Sides = frame.Sides, Rows = frame.Rows, Title = inLine ? title : [], Border = look.Frame.BorderTone is null && !look.Frame.Gradient ? main : null }.Around(rows, inner + frame.Across);
        if (!OnScreen && KeysShown && rows.Count < limit && KeyRow(width - 2, theme) is { Count: > 0 } keys) rows.Add(RowKit.Of("  ", default).Put(keys));
        if (rows.Count > limit) rows.RemoveRange(0, rows.Count - limit); // the buttons are at the end
        return rows;

        // A form always shows its field with the cursor, because the keys go to it.
        bool Fits()
        {
            if (_content.Count > 0 && (_form is not null || limit > used)) return true;
            _hidden = 0; // nothing that could scroll
            return false;
        }
    }

    /// <summary>The buttons around the current one when there is no room for all of them, with a bar that says so.</summary>
    private List<Row> Near(List<Row> buttons, int most, int room, UiTheme theme)
    {
        if (buttons.Count <= most) return buttons;
        int first = Math.Clamp(At - most / 2, 0, buttons.Count - most), wide = RowKit.Widest(buttons);
        List<Row> near = buttons.GetRange(first, most);
        if (most > 1 && wide + 2 <= room) RowMarks.Bar(near, wide + 1, first, most, buttons.Count, theme, IsAscii);
        return near;
    }

    /// <summary>On a picture the buttons say enough, and a line below the frame would hide more of it.</summary>
    private static bool OnScreen => UiScreen.Of(UI.Output) is not null;

    private Row KeyRow(int room, UiTheme theme)
    {
        if (Marking?.MarkKeys is { Length: > 0 } marked) return PromptLook.Keys(room, string.Empty, theme, marked);
        (string, string) enter = ("Enter", Buttons[At].Text.ToLowerInvariant()), escape = ("Esc", Way < 0 ? "cancel" : Buttons[Way].Text.ToLowerInvariant());
        if (_inForm) return PromptLook.Keys(room, string.Empty, theme, ("Tab", "next"), ("Enter", "next"), escape);
        (string, string) move = (Lined && _hidden == 0 ? "↑↓" : "←→", "move"); // a long text needs the others for itself
        return Buttons.Count == 1 ? Way < 0 ? PromptLook.Keys(room, string.Empty, theme, enter, escape) : PromptLook.Keys(room, string.Empty, theme, enter)
            : At == Way ? PromptLook.Keys(room, string.Empty, theme, move, enter) : PromptLook.Keys(room, string.Empty, theme, move, enter, escape);
    }

    private List<Row> Content(UiTheme theme, bool active, int room, int left)
    {
        var rows = new List<Row>();
        int texts = Math.Min(room, TextColumns);
        foreach (UiComponent part in _content)
        {
            if (rows.Count > 0 && left > 8) rows.Add([]);
            if (part is not IFormInput)
            {
                rows.AddRange(part.RowsFor(part.AsText is not null ? texts : room));
                continue;
            }

            // The form scrolls by itself: the field with the cursor is always there.
            PromptParts parts = ((IQuestion)_form!).Inside(theme, active && _inForm);
            if (parts.Question.Count > 0) rows.Add(parts.Question);
            rows.AddRange(parts.Body!(room, left == int.MaxValue ? left : Math.Max(1, left - rows.Count)));
            if (parts.Problem.Length > 0) rows.AddRange(RowKit.Wrap(UI.Plain ? PlainLooks.Error(parts.Problem) : "✗ " + parts.Problem, theme.ErrorStyle.Bold(false), room));
        }

        _hidden = rows.Count > left && _form is null ? rows.Count - Math.Max(1, left - 1) : 0;
        _top = Math.Clamp(_top, 0, _hidden);
        if (rows.Count <= left) return rows;
        if (_form is not null) return rows.GetRange(rows.Count - left, left);
        int shown = Math.Max(1, left - 1);
        List<Row> part2 = rows.GetRange(_top, shown);
        if (left > 1) part2.Add(RowKit.Of(_top < _hidden ? Said($"↓ {_hidden - _top} more") : Said("↑ back"), theme.MutedStyle));
        return part2;
    }

    private List<Row> ButtonRows(UiTheme theme, bool active, int room, DialogStyle look, int limit)
    {
        List<int> letters = _form is null ? Letters() : [.. Buttons.Select(_ => -1)];
        bool clicks = UiScreen.TakesClicks(this);
        List<List<Row>> all = [.. Buttons.Select((_, i) => Button(i, look.Buttons == ButtonShape.Framed && limit < 9 ? ButtonShape.Solid : look.Buttons))];
        int gap = look.Buttons == ButtonShape.Framed ? 1 : 2, width = all.Sum(button => RowKit.Widest(button)) + gap * (all.Count - 1);
        Lined = look.Buttons == ButtonShape.Rows || width > room;
        if (Lined) return [.. Buttons.SelectMany((_, i) => Button(i, ButtonShape.Rows))];

        var rows = new List<Row>();
        for (int y = 0; y < all[0].Count; y++)
        {
            var row = new Row();
            for (int i = 0; i < all.Count; i++) row.Put(RowKit.Space(i > 0 ? gap : 0), default).Put(all[i][y]);
            rows.Add(row);
        }

        return rows;

        List<Row> Button(int i, ButtonShape shape)
        {
            List<Row> one = One(Buttons[i], letters[i], i == At, active, theme, shape);
            if (clicks) ClickMap.Mark(one, this, i);
            return one;
        }
    }

    private static List<Row> One(Choice button, int letter, bool chosen, bool active, UiTheme theme, ButtonShape shape)
    {
        bool on = chosen && active;
        UiStyle color = button.Tone.Style(theme).Bold(false);
        UiStyle text = on && shape is ButtonShape.Solid ? RowKit.Filled(color.Foreground).Bold() : on ? color.Bold() : theme.TextStyle;
        Row name = letter < 0 ? RowKit.Of(button.Text, text)
            : RowKit.Of(button.Text[..letter], text).Put(button.Text[letter].ToString(), text.Underline()).Put(button.Text[(letter + 1)..], text);
        switch (shape)
        {
            case ButtonShape.Solid when on:
                return [RowKit.Of("▐", color).Put(" ", text).Put(name).Put(" ", text).Put("▌", color)];
            case ButtonShape.Solid:
                return [RowKit.Of(" ", default).Put(RowKit.Of(" ", default).Put(name).Put(" ", default).On(theme.Surface)).Put(" ", default)];
            case ButtonShape.Brackets:
                return [RowKit.Of(on ? "[ " : "  ", color.Bold()).Put(name).Put(on ? " ]" : "  ", color.Bold())];
            case ButtonShape.Rows:
                return [RowKit.Of(on ? "❯ " : "  ", color.Bold()).Put(name)];
            default:
                return RowKit.Frame([name], name.Columns() + 4, on ? PaneStyles.Heavy : PaneStyles.Rounded, on ? color : theme.BorderStyle, theme);
        }
    }
}
