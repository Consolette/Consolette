using System.Globalization;

namespace Consolette;

/// <summary>
/// Several questions on one screen: <c>new Form("New user").Text("name", "Name").Number("age", "Age").Confirm("news", "Send news?").Ask()</c>.
/// Tab and the arrows go from field to field, Enter goes on, and the button at the end checks everything.
/// </summary>
public sealed partial class Form : Prompt<Form, FormAnswers>
{
    /// <summary>A question with its name, or a component that is only shown.</summary>
    private sealed record Field(string Name, IFormInput? Input, UiComponent? Shown)
    {
        public bool WasUsed { get; set; }
    }

    private readonly List<Field> _fields = [];
    private int _at, _slowAt = -1, _top;
    private string? _submit;

    /// <summary>Creates the form.</summary>
    public Form(StyledLine? title = null, IInputReader? reader = null) : base(title, reader) => _submit = title is null ? null : "Submit";

    /// <summary>Creates a form that reads from <paramref name="reader"/>.</summary>
    public Form(IInputReader reader) : base(null, reader)
    {
    }

    // ------------------------------------------------------------------ fields

    /// <summary>Adds a field for a text.</summary>
    public Form Text(string name, StyledLine label, Action<TextBox>? more = null) => Add(name, new TextBox(label), more);

    /// <summary>Adds a field for a password.</summary>
    public Form Password(string name, StyledLine label, Action<PasswordBox>? more = null) => Add(name, new PasswordBox(label), more);

    /// <summary>Adds a field for a whole number.</summary>
    public Form Number(string name, StyledLine label, Action<NumberBox>? more = null) => Add(name, new NumberBox(label), more);

    /// <summary>Adds a yes/no field.</summary>
    public Form Confirm(string name, StyledLine label, Action<Confirm>? more = null) => Add(name, new Confirm(label), more);

    /// <summary>Adds a field for one item of a list.</summary>
    public Form Select<T>(string name, StyledLine label, IEnumerable<T> items, Func<T, string>? show = null, Action<Select<T>>? more = null) =>
        Add(name, With(new Select<T>(label), items, show), more);

    /// <summary>Adds a field for some items of a list.</summary>
    public Form SelectMany<T>(string name, StyledLine label, IEnumerable<T> items, Func<T, string>? show = null, Action<MultiSelect<T>>? more = null) =>
        Add(name, With(new MultiSelect<T>(label), items, show), more);

    /// <summary>Adds a field for any other question: <c>.Ask("price", new NumberBox&lt;decimal&gt;("Price").Unit("€"))</c>.</summary>
    public Form Question(string name, IFormInput question)
    {
        ArgumentNullException.ThrowIfNull(question);
        if (_fields.Exists(field => field.Input is not null && string.Equals(field.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new ArgumentException($"The form already has a field \"{name}\".", nameof(name));
        }

        question.Inner.InForm = true;
        question.Blur();
        _fields.Add(new Field(name, question, null));
        FocusedField?.Focus();
        return this;
    }

    /// <summary>Adds a question without a name of its own. Its label is the name.</summary>
    public Form AddField(IFormInput question)
    {
        ArgumentNullException.ThrowIfNull(question);
        string name = question.Inner.Name;
        if (name.Length == 0 || _fields.Exists(field => field.Name == name)) name = $"field{Fields.Count + 1}";
        return Question(name, question);
    }

    /// <summary>Shows a component between the fields, for example a line of text or a picture.</summary>
    public Form Show(UiComponent component)
    {
        _fields.Add(new Field(string.Empty, null, component ?? throw new ArgumentNullException(nameof(component))));
        return this;
    }

    /// <summary>Sets the text of the button.</summary>
    public Form Submit(string text)
    {
        _submit = string.IsNullOrWhiteSpace(text) ? "Submit" : text;
        return this;
    }

    private Form Add<TInput>(string name, TInput input, Action<TInput>? more) where TInput : IFormInput
    {
        more?.Invoke(input);
        return Question(name, input);
    }

    private static TList With<TList, T, TResult>(ListPrompt<TList, T, TResult> list, IEnumerable<T> items, Func<T, string>? show) where TList : ListPrompt<TList, T, TResult> =>
        show is null ? list.Items(items) : list.Items(items, show);

    // ------------------------------------------------------------------ state

    /// <summary>The questions of the form.</summary>
    public IReadOnlyList<IFormInput> Fields => [.. _fields.Where(one => one.Input is not null).Select(one => one.Input!)];

    /// <summary>The number of the field with the cursor. It is the number of fields when the button has the cursor.</summary>
    public int FocusedFieldIndex => _at;

    /// <summary>The field with the cursor, or null when the button has it.</summary>
    public IFormInput? FocusedField => _at < Fields.Count ? Fields[_at] : null;

    /// <summary>Puts the cursor into the field with this name.</summary>
    public Form FocusOn(string name)
    {
        int at = Named().FindIndex(field => string.Equals(field.Name, name, StringComparison.OrdinalIgnoreCase));
        if (at >= 0) Go(at);
        return this;
    }

    private List<Field> Named() => _fields.FindAll(field => field.Input is not null);

    /// <summary>The form stands in a dialog, whose buttons end it: it has no button of its own, and Tab leaves it at both ends.</summary>
    internal bool IsInDialog { get; set; }

    /// <summary>The number of the field with the cursor, for a dialog that comes back to the first or the last one.</summary>
    internal void GoToEnd(bool last)
    {
        if (Stops > 0) Go(last ? Stops - 1 : 0);
    }

    private int Stops => Fields.Count + (HasButton ? 1 : 0);

    private bool HasButton => _submit is not null && !IsInDialog;

    private bool OnButton => HasButton && _at == Fields.Count;

    private void Go(int at)
    {
        IReadOnlyList<IFormInput> fields = Fields;
        if (_at < fields.Count) fields[_at].Blur();
        _at = at;
        if (_at < fields.Count) fields[_at].Focus();
    }

    // ------------------------------------------------------------------ keys

    private protected override bool Ends(ConsoleKeyInfo key) => FocusedField is { } field ? field.Inner.Ends(key) : base.Ends(key);

    private protected override bool TakesLines => Fields.Any(one => one.Inner.TakesLines);

    private protected override Action? TakeOutside() => FocusedField?.Inner.TakeOutside();

    private protected override Action? TakeWork() => FocusedField?.Inner.TakeWork();

    private protected override bool Proceed(bool now)
    {
        bool works = false;
        foreach (Field field in _fields) works |= field.Input?.Inner.Proceed(now) == true;
        return works;
    }

    private protected override void StopWork()
    {
        foreach (Field field in _fields) field.Input?.Inner.StopWork();
    }

    private protected override bool Use(ConsoleKeyInfo key)
    {
        if (Stops == 0) return false;
        Field? field = _at < Fields.Count ? Named()[_at] : null;
        bool back = key.Key == ConsoleKey.Tab && (key.Modifiers & ConsoleModifiers.Shift) != 0;
        if (field is not null && !back && field.Input!.Inner.Handle(key))
        {
            field.WasUsed = true;
            return true;
        }

        int step = key.Key switch
        {
            ConsoleKey.Tab => back ? -1 : 1,
            ConsoleKey.DownArrow => 1,
            ConsoleKey.UpArrow => -1,
            _ => 0,
        };
        if (step == 0) return false;
        // A field that was changed says at once when something is wrong, but it does not hold the user back.
        if (field is { WasUsed: true }) field.Input!.Inner.Accept(finish: false);
        if (IsInDialog && (_at + step < 0 || _at + step >= Stops)) return false;
        bool arrow = key.Key != ConsoleKey.Tab;
        Go(arrow ? Math.Clamp(_at + step, 0, Stops - 1) : (_at + step + Stops) % Stops);
        return true;
    }

    private protected override void Enter()
    {
        if (!OnButton && FocusedField is { } field)
        {
            if (field.Inner.NextPart() || !field.Inner.Accept(finish: false)) return;
            if (_at + 1 < Stops)
            {
                Go(_at + 1);
                return;
            }
        }

        CheckAll();
        base.Enter();
    }

    /// <summary>Enter in a dialog: goes to the next field. False when this was the last one.</summary>
    internal bool Next()
    {
        if (FocusedField is { } field && !field.Inner.Accept(finish: false)) return true;
        if (_at + 1 >= Stops) return false;
        Go(_at + 1);
        return true;
    }

    /// <summary>Checks every field. The first one with a problem gets the cursor.</summary>
    internal bool CheckAll()
    {
        IReadOnlyList<IFormInput> fields = Fields;
        int bad = -1;
        for (int i = fields.Count - 1; i >= 0; i--)
        {
            if (!fields[i].Inner.Accept(finish: false)) bad = i;
        }

        if (bad >= 0) Go(bad);
        return bad < 0;
    }

    private protected override bool ChecksWhileTyping => false;

    private protected override IReadOnlyList<IQuestion> Questions => [.. Fields.Select(one => one.Inner)];

    private protected override bool TryRead(out FormAnswers answer, out string problem)
    {
        problem = string.Empty;
        answer = new FormAnswers([]);
        List<Field> fields = Named();
        if (!fields.TrueForAll(field => field.Input!.Inner.IsGood)) return false;
        foreach (Field field in fields) field.Input!.Inner.Accept(finish: false);
        answer = new FormAnswers([.. fields.Select(field => KeyValuePair.Create(field.Name, field.Input!.Inner.Answer))]);
        return true;
    }

    private protected override bool HasSlowCheck => base.HasSlowCheck || Fields.Any(one => one.Inner.IsSlow);

    private protected override async Task<string?> CheckSlowly(FormAnswers answer, CancellationToken cancellationToken)
    {
        _slowAt = -1;
        IReadOnlyList<IFormInput> fields = Fields;
        for (int i = 0; i < fields.Count; i++)
        {
            if (fields[i].Inner.CheckSlowly(cancellationToken) is not { } check) continue;
            if (await check.ConfigureAwait(false) is not { Length: > 0 } problem) continue;
            _slowAt = i;
            return problem;
        }

        return base.CheckSlowly(answer, cancellationToken) is { } own ? await own.ConfigureAwait(false) : null;
    }

    private protected override bool TakeSlowProblem(string problem)
    {
        if (_slowAt < 0) return false;
        Go(_slowAt);
        Fields[_slowAt].Inner.EndCheck(problem);
        return true;
    }

    private protected override string? ReadLine(string line) => null;

    private protected override void Clear()
    {
        foreach (Field field in Named())
        {
            field.Input!.Inner.Reset();
            field.WasUsed = false;
        }

        _top = 0;
        if (Stops > 0) Go(0);
    }

    private protected override string Hint => string.Empty;

    private protected override Row Describe(FormAnswers answer, UiTheme theme)
    {
        var row = new Row();
        foreach (IFormInput field in Fields)
        {
            Row one = field.Inner.ShowAnswer(theme);
            if (one.Count > 0) row.Put(row.Count > 0 ? ", " : string.Empty, theme.MutedStyle).Put(one);
        }

        return row;
    }

    // ------------------------------------------------------------------ the picture

    private protected override PromptStyle OwnLook => UI.Prompts.Style == PromptStyles.Simple ? PromptStyles.Boxed : UI.Prompts.Style;

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        if (UI.Plain) return With(theme, body: (room, _) => PlainBody(theme, room));
        string enter = OnButton ? "send" : FocusedField?.Inner.EnterDoes ?? "next field";
        return With(theme, body: (room, rows) => Body(theme, active, room, rows),
            keys: room => PromptLook.Keys(room, string.Empty, theme, ("Tab", "next"), ("Enter", enter), ("Esc", "cancel"), ("Shift+Tab", "back")));
    }

    /// <summary>One field with everything that belongs to it.</summary>
    private readonly record struct Block(List<Row> Rows, bool HasCursor);

    private List<Row> Body(UiTheme theme, bool active, int room, int left)
    {
        List<Field> named = Named();
        int widest = named.Select(field => field.Input!.Inner.Label(theme).Columns()).DefaultIfEmpty(0).Max();
        // Label and field stand side by side when the field keeps at least half of the row.
        bool beside = room >= 28 && widest + 4 <= room / 2;
        int column = beside ? widest + 4 : 2;
        List<Block> blocks = Blocks(theme, active, room, beside, column, most: int.MaxValue);
        // An open list gives rows back when the window is low.
        if (blocks.Sum(block => block.Rows.Count) > left) blocks = Blocks(theme, active, room, beside, column, Math.Max(Math.Clamp(left - 1, 1, 2), left - 5));
        List<Row> all = Fit(blocks, left, theme);
        // The width does not depend on what is typed, and in a frame that fits exactly the labels stay at the side.
        if (beside && all.Count > 0) all[0] = all[0].Pad(Math.Max(28, (widest + 4) * 2));
        return all;
    }

    private List<Block> Blocks(UiTheme theme, bool active, int room, bool beside, int column, int most)
    {
        var blocks = new List<Block>();
        int number = 0;
        foreach (Field field in _fields)
        {
            if (field.Shown is { } shown)
            {
                blocks.Add(new Block(shown.RowsFor(room), false));
                continue;
            }

            bool here = active && number++ == _at;
            blocks.Add(new Block(FieldRows(theme, field.Input!.Inner, here, beside, column, room, most), here));
        }

        if (HasButton)
        {
            Row button = OnButton && active ? PromptLook.Button(" " + _submit + " ", true, theme)
                : RowKit.Of("[", theme.MutedStyle).Put(" " + _submit + " ", theme.TextStyle).Put("]", theme.MutedStyle);
            blocks.Add(new Block([RowKit.Of(OnButton && active ? "▸ " : "  ", theme.AccentStyle).Pad(column - 1).Put(button)], OnButton && active));
        }

        return blocks;
    }

    private static List<Row> FieldRows(UiTheme theme, IQuestion question, bool here, bool beside, int column, int room, int most)
    {
        PromptParts parts = question.Inside(theme, here);
        UiStyle color = parts.Refused ? theme.ErrorStyle.WithBold(false) : here ? theme.AccentStyle.WithBold(false) : theme.TextStyle;
        Row label = RowKit.Of(here ? "▸ " : "  ", color.Bold()).Put(question.Label(theme).Select(s => s.Style == theme.TextStyle ? new TextSegment(s.Text, here ? color.Bold() : color) : s).ToList());
        var rows = new List<Row>();
        int inner = Math.Max(1, room - column - 1);
        if (beside) label = label.Cut(column - 2).Pad(column);
        else rows.AddRange(TextLayout.Wrap(label.Skip(1), Math.Max(1, room - 2)).Select((row, i) => RowKit.Of(i == 0 && here ? "▸ " : "  ", color.Bold()).Put(row)));

        Row value;
        if (parts.IsTyped && parts.Body is { } text)
        {
            // A text with several lines: all of it while the user types, else its first line.
            int wide = inner + 1;
            List<Row> area = here ? text(Math.Max(1, wide - 2), most) : [question.Summary(theme).Cut(Math.Max(1, wide - 2))];
            area = [.. area.Select(row => wide > 6 ? RowKit.Of(" ", default).Put(row).Pad(here ? RowKit.Widest(area) + 2 : Math.Min(wide, 40)).On(theme.Surface) : RowKit.Of(" ", default).Put(row))];
            if (!beside) rows.AddRange(area.Select(row => RowKit.Of("  ", default).Put(row)));
            else rows.AddRange(area.Select((row, i) => (i == 0 ? label : RowKit.Of(RowKit.Space(column), default)).Put(row)));
            return [.. rows, .. Notes()];
        }

        if (parts.Field is { } field && parts.Body is null)
        {
            // Everything in this column starts below the first letter of the typed text.
            int wide = Math.Min(inner + 1, 40);
            value = parts.IsTyped && wide > 6 ? RowKit.Of(" ", default).Put(field(wide - 2)).Pad(wide).On(theme.Surface) : RowKit.Of(" ", default).Put(field(inner));
        }
        else
        {
            value = RowKit.Of(" ", default).Put(here && parts.Field is { } filter ? filter(inner) : question.Summary(theme).Cut(Math.Max(1, inner - 2)).Put(" ▼", theme.MutedStyle));
        }

        rows.Add(beside ? label.Put(value) : RowKit.Of("  ", default).Put(value));
        Row indent = RowKit.Of(RowKit.Space(column + 1), default);
        if (here && parts.Body is { } body)
        {
            // An open list: a few rows, the rest scrolls. A picture that is too wide for this column may use the whole form.
            List<Row> open = body(inner, Math.Min(most, parts.OpenRows));
            if (open.Count > 0) rows.AddRange(open.Select(row => new Row(indent).Put(row)));
            else rows.AddRange(body(Math.Max(1, room - 2), Math.Min(most, parts.OpenRows)).Select(row => RowKit.Of("  ", default).Put(row)));
        }

        return [.. rows, .. Notes()];

        // What is wrong, or the help of the field with the cursor.
        IEnumerable<Row> Notes()
        {
            Row left = RowKit.Of(RowKit.Space(column + 1), default);
            if (parts.Problem.Length > 0)
            {
                return RowKit.Wrap(parts.Problem, theme.ErrorStyle.WithBold(false), Math.Max(1, inner - 2)).Select((row, i) => new Row(left).Put(i == 0 ? "✗ " : "  ", theme.ErrorStyle).Put(row));
            }

            return here && parts.Help.Count > 0 ? TextLayout.Wrap(parts.Help, inner).Select(row => new Row(left).Put(row)) : [];
        }
    }

    /// <summary>
    /// One empty row between the fields when there is room. When the window is lower than the form, the empty rows go
    /// first, and then only the part around the cursor is shown.
    /// </summary>
    private List<Row> Fit(List<Block> blocks, int left, UiTheme theme)
    {
        if (blocks.Count == 0) return [RowKit.Of("(no fields)", theme.MutedStyle)];
        // A message or an open list below a field is already a border to the next one.
        List<Row> rows = [];
        int all = blocks.Sum(block => block.Rows.Count) + blocks.Count - 1;
        bool loose = all <= left;
        int from = 0, to = 0;
        for (int i = 0; i < blocks.Count; i++)
        {
            if (loose && i > 0) rows.Add([]);
            if (blocks[i].HasCursor) (from, to) = (rows.Count, rows.Count + blocks[i].Rows.Count);
            rows.AddRange(blocks[i].Rows);
        }

        if (rows.Count <= left) return rows;
        // Two rows say how many rows are hidden, but the open field is more important.
        bool tight = left < 4 || to - from > left - 2;
        int room = tight ? left : left - 2;
        if (from < _top) _top = from;
        if (to > _top + room) _top = Math.Min(from, to - room);
        _top = Math.Clamp(_top, 0, rows.Count - room);
        List<Row> shown = rows.GetRange(_top, room);
        if (tight) return shown;
        int after = rows.Count - _top - room;
        shown.Insert(0, More("↑", _top, theme));
        shown.Add(More("↓", after, theme));
        return shown;
    }

    private static Row More(string arrow, int rows, UiTheme theme) =>
        rows == 0 ? [] : RowKit.Of(string.Create(CultureInfo.InvariantCulture, $"  {arrow} {rows} more {(rows == 1 ? "row" : "rows")}"), theme.MutedStyle);
}
