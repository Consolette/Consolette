namespace Consolette;

/// <summary>
/// The base of your own question. It has three methods: what a key does, how it looks, and what the answer is.
/// <code>
/// public sealed class Volume() : CustomPrompt&lt;int&gt;("Volume")
/// {
///     private int _value;
///
///     protected override bool Key(ConsoleKeyInfo key)
///     {
///         int step = key.Key switch { ConsoleKey.LeftArrow => -1, ConsoleKey.RightArrow => 1, _ => 0 };
///         _value = Math.Clamp(_value + step, 0, 10);
///         return step != 0;
///     }
///
///     protected override UiComponent Draw() => UI.Line().Accent(new string('▮', _value)).Muted(new string('▯', 10 - _value));
///
///     protected override string? Check(out int answer) => (answer = _value) > 0 ? null : "Please choose more than nothing";
/// }
/// int volume = new Volume().Ask();
/// </code>
/// Everything else is there: <c>Label</c>, <c>Help</c>, <c>Default</c>, <c>Validate</c>, <c>Timeout</c>, <c>AskAsync</c>, all looks of
/// <see cref="PromptStyles"/>, <see cref="Form.Question"/>, pipes, <c>UI.Test</c> and the line that stays after the answer.
/// </summary>
public abstract partial class CustomPrompt<T> : Prompt<CustomPrompt<T>, T>
{
    private bool _began, _used, _hasStart = true;

    /// <summary>Creates the question.</summary>
    protected CustomPrompt(StyledLine? label = null) : base(label, null)
    {
    }

    // ------------------------------------------------------------------ the three methods

    /// <summary>
    /// One key of the user. Return false when it means nothing here, so that a form can use it. Enter, Esc and Ctrl+C never come here:
    /// they answer and cancel.
    /// </summary>
    protected abstract bool Key(ConsoleKeyInfo key);

    /// <summary>
    /// The picture of what is typed or chosen now, made of any components. One row stands beside the question, more rows stand below it.
    /// Show a cursor only when <see cref="Prompt{TSelf, TResult}.IsFocused"/> is true.
    /// </summary>
    protected abstract UiComponent Draw();

    /// <summary>Gives the answer. Returns null when it is good, else what the user has to change: "Please type 4 digits".</summary>
    protected abstract string? Check(out T answer);

    // ------------------------------------------------------------------ what can be changed

    /// <summary>
    /// Puts the question at its start: with the value of <c>Default</c>, or with null or 0 when there is none. Called before the first key
    /// and before the question is asked again. A question with it also takes its answer from a pipe as a value, for example 50 for a number.
    /// </summary>
    protected virtual void Start(T? value) => _hasStart = false;

    /// <summary>The text of an answer, for the default and for the line that stays. Without it a value looks the same as in a table.</summary>
    protected virtual StyledLine Show(T answer) => Answers.Text(answer);

    /// <summary>The keys that work here, for the quiet line below the question: <c>[("←→", "change")]</c>. Enter comes by itself.</summary>
    protected virtual IReadOnlyList<(string Key, string What)> Keys => [];

    /// <summary>What <see cref="UI.Plain"/> says instead of the picture: "Type 4 digits." Without it the texts of the picture are shown.</summary>
    protected virtual string Words => string.Empty;

    /// <summary>Answers now, without Enter. For <see cref="Key"/>, for example after the last digit.</summary>
    protected void AnswerNow() => AnswersNow = true;

    // ------------------------------------------------------------------ the parts of every question

    private void Begin()
    {
        if (_began) return;
        _began = true;
        Start(HasDefault ? DefaultValue : default);
    }

    private protected override void Clear() => (_began, _used) = (false, false);

    private protected override void DefaultChanged(T value) => Clear();

    private protected override bool Use(ConsoleKeyInfo key)
    {
        // Tab always leaves the field of a form, so a question that takes every key is no trap.
        if (key == default || (InForm && key.Key == ConsoleKey.Tab)) return false;
        Begin();
        if (!Key(key)) return false;
        return _used = true;
    }

    private protected override bool TryRead(out T answer, out string problem)
    {
        Begin();
        problem = string.Empty;
        if (!_used && HasDefault) answer = DefaultValue;
        else problem = Check(out answer) ?? string.Empty;
        return problem.Length == 0;
    }

    /// <summary>A line of a pipe: a value when the question can start with one, else every character is a key.</summary>
    private protected override string? ReadLine(string line)
    {
        Clear();
        Begin();
        if (line.Length == 0) return null;
        if (_hasStart && typeof(T) != typeof(string) && Answers.CanRead<T>())
        {
            if (!Answers.TryReadKnown(line.Trim(), out T value, out string problem)) return problem;
            Start(value);
            _used = true;
            return null;
        }

        foreach (char c in line)
        {
            if (!Use(new ConsoleKeyInfo(c, KeyDecoder.KeyOf(c), false, false, false))) return Said($"\"{c}\" is not possible here.");
        }

        return null;
    }

    private protected override Row Describe(T answer, UiTheme theme) => Show(answer).Row(theme, theme.AccentStyle.Bold(false));

    // The picture of a question with a start shows the default already.
    private protected override string Aside => _hasStart ? string.Empty : base.Aside;

    private protected override (string Key, string What)[] ChangesWith => [.. Keys];

    private protected override string HowTo => Words;

    private protected override bool IsDrawn => Words.Length > 0;

    /// <summary>As long as there is no value, such as after the second of four digits, a picture with one row says how far it is.</summary>
    private protected override Row Told(UiTheme theme) =>
        !TryRead(out _, out _) && Picture(IsFocused, Draw)?.RowsFor(200) is [var row] ? row : base.Told(theme);

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        Begin();
        if (IsSpoken && Words.Length > 0) return With(theme, below: (room, _) => RowKit.Wrap(Words, theme.MutedStyle, room), keys: room => PromptLook.Keys(room, string.Empty, theme, [.. Keys, ("Enter", "take")]));
        UiComponent picture = Picture(active, Draw) ?? throw new InvalidOperationException($"{GetType().Name}.Draw() returned null.");
        Func<int, Row> keys = room => PromptLook.Keys(room, string.Empty, theme, [.. Keys, ("Enter", "take")]);
        // A frame and a sign need some of the columns.
        List<Row> rows = picture.RowsFor(Math.Max(1, (Room > 0 ? Room : 80) - 6));
        if (rows.Count > 1) return With(theme, body: (room, most) => Below(picture, room, most), keys: keys, openRows: rows.Count);
        Row row = rows.Count > 0 ? rows[0] : [];
        return With(theme, field: room => [.. row.Cut(room)], fieldRoom: Math.Max(1, row.Columns()), keys: keys);
    }

    /// <summary>A picture of several rows. It begins below the first letter of the question.</summary>
    private List<Row> Below(UiComponent picture, int room, int most)
    {
        int indent = InForm || IsBare ? 0 : PromptLook.IndentOf(Look, room);
        List<Row> rows = picture.RowsFor(room - indent);
        if (rows.Count > most) rows = rows[..most];
        return indent == 0 ? rows : [.. rows.Select(row => RowKit.Of(RowKit.Space(indent), default).Put(row))];
    }
}

public abstract partial class Prompt<TSelf, TResult>
{
    /// <summary>Draws a part of the question that asks <see cref="IsFocused"/> for the cursor, also for a picture of the question.</summary>
    private protected TPicture Picture<TPicture>(bool active, Func<TPicture> draw)
    {
        bool? before = _focused;
        _focused = active;
        try
        {
            return draw();
        }
        finally
        {
            _focused = before;
        }
    }
}
