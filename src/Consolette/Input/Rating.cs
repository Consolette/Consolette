using System.Globalization;
using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>
/// Asks for some stars: <c>int stars = new Rating("How was it?").Words("bad", "poor", "okay", "good", "great").Ask();</c>.
/// The arrows or a digit choose. The short way is <c>UI.Rate("How was it?")</c>.
/// </summary>
public sealed partial class Rating : Prompt<Rating, int>
{
    private int _low = 1, _high = 5, _typed;
    private int _value; // what somebody said. It can be more than the most points, because Max can come later.
    private string[] _words = [];
    private RatingStyle? _look;

    /// <summary>Creates the question: 1 to 5 stars.</summary>
    public Rating(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a question that reads from <paramref name="reader"/>.</summary>
    public Rating(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>Sets the most points, up to 20. The default is 5.</summary>
    public Rating Max(int points)
    {
        _high = Math.Clamp(points, 1, 20);
        return this;
    }

    /// <summary>The answer can be 0 too: a user who does not want to say anything only presses Enter.</summary>
    public Rating Optional(bool optional = true)
    {
        _low = optional ? 0 : 1;
        return this;
    }

    /// <summary>Sets a word for every number of points, beginning with 1.</summary>
    [OverloadResolutionPriority(1)]
    public Rating Words(params StyledLine[] words)
    {
        ArgumentNullException.ThrowIfNull(words);
        _words = [.. words.Select(word => word.Plain().ReplaceLineEndings(" "))];
        return this;
    }

    /// <summary>The words for the numbers of points, from a list.</summary>
    public Rating Words(IEnumerable<string> words)
    {
        ArgumentNullException.ThrowIfNull(words);
        return Words([.. words]);
    }

    /// <summary>Applies a preset from <see cref="RatingStyles"/>.</summary>
    public Rating Style(RatingStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>The points that are chosen now. 0: nothing yet.</summary>
    public int Value => Math.Min(_value, _high);

    private RatingStyle StarLook => _look ?? RatingStyles.Stars;

    private protected override PromptStyle OwnLook => StarLook.Question ?? base.OwnLook;

    private protected override bool IsAscii => StarLook.Ascii || base.IsAscii;

    private protected override string Aside => string.Empty;

    private protected override void DefaultChanged(int value) => _value = Math.Max(value, 0);

    private protected override void Clear() => (_value, _typed) = (HasDefault ? Math.Max(DefaultValue, 0) : 0, 0);

    // ------------------------------------------------------------------ keys

    private bool IsList => StarLook.Shape == RatingShape.Rows;

    private protected override PasteUse Paste => PasteUse.Line;

    private protected override (string Key, string What)[] ChangesWith => [(IsList ? "↑↓" : "←→", "choose")];

    private protected override bool Use(ConsoleKeyInfo key)
    {
        int typed = _typed;
        _typed = 0;
        switch (key.Key)
        {
            case ConsoleKey.LeftArrow: return Set(Value - 1);
            case ConsoleKey.RightArrow: return Set(Value + 1);
            // In the list the most points stand at the top.
            case ConsoleKey.UpArrow when IsList || !InForm: return Set(Value + 1);
            case ConsoleKey.DownArrow when IsList || !InForm: return Set(Value == 0 && IsList ? _high : Value - 1);
            case ConsoleKey.Home: return Set(1);
            case ConsoleKey.End: return Set(_high);
            case ConsoleKey.Backspace or ConsoleKey.Delete when _low == 0:
                _value = 0;
                return true;
        }

        char c = key.KeyChar;
        if ((key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0) return false;
        if (c == '+') return Set(Value + 1);
        if (c == '-') return Set(Value - 1);
        if (!char.IsAsciiDigit(c)) return false;
        int digit = c - '0', both = typed * 10 + digit;
        // With 10 points "10" is typed with two keys.
        int points = both <= _high ? both : digit;
        if (points > _high || (points == 0 && _low > 0)) return true;
        (_value, _typed) = (points, points);
        return true;
    }

    /// <summary>One click chooses, and two quick ones answer.</summary>
    private protected override bool Clicked(UiClick click)
    {
        if (click.Item < 1 || (click.IsBehind && !IsList)) return false;
        Set(click.Item);
        if (click.IsDouble) TakeEnter();
        return true;
    }

    private bool Set(int points)
    {
        _value = Math.Clamp(points, _low, _high);
        return true;
    }

    // ------------------------------------------------------------------ the answer

    private protected override bool TryRead(out int answer, out string problem)
    {
        answer = Value;
        problem = answer >= _low ? string.Empty : Said($"Please choose 1 to {_high}");
        return problem.Length == 0;
    }

    private string WordOf(int points) => points >= 1 && points <= _words.Length ? _words[points - 1] : string.Empty;

    private protected override Row Describe(int answer, UiTheme theme)
    {
        if (answer <= 0) return RowKit.Of(Said("no answer"), theme.MutedStyle);
        string word = WordOf(answer);
        Row row = UI.Plain || StarLook.Shape == RatingShape.Numbers || _high > 10 ? RowKit.Of(Of(answer), theme.AccentStyle.Bold(false)) : Signs(answer, theme, true, 1);
        return word.Length > 0 ? row.Put("  " + word, theme.TextStyle) : row;
    }

    private string Of(int points) => Said($"{points} of {_high}");

    private protected override string? ReadLine(string line)
    {
        line = line.Trim();
        if (line.Length == 0 && (HasDefault || _low == 0)) return null;
        int word = Array.FindIndex(_words, one => string.Equals(one, line, StringComparison.OrdinalIgnoreCase)) + 1;
        if (word > 0 && word <= _high) _value = word;
        else if (int.TryParse(line, NumberStyles.None, CultureInfo.InvariantCulture, out int points) && points >= _low && points <= _high) _value = points;
        else return Said($"Please write a number from {_low} to {_high}.");
        return null;
    }

    // ------------------------------------------------------------------ the picture

    private UiStyle ColorOf(int points, UiTheme theme) => StarLook.ByValue
        ? UiStyle.Plain.Color(Gradient.Traffic.Reversed().At(_high < 2 ? 1 : (points - 1) / (double)(_high - 1)))
        : StarLook.Tone.Style(theme).Bold(false);

    private int SignWidth => StarLook.Shape == RatingShape.Bars ? 1 : Math.Max(CharacterWidth.Width(StarLook.Full), CharacterWidth.Width(StarLook.Empty));

    private Row Signs(int points, UiTheme theme, bool active, int gap, bool clicks = false)
    {
        RatingStyle look = StarLook;
        var row = new Row();
        UiStyle color = ColorOf(Math.Max(1, points), theme);
        for (int i = 1; i <= _high; i++)
        {
            bool on = i <= points;
            string sign = look.Shape == RatingShape.Bars ? on ? "▂▃▄▅▆▇█"[_high < 2 ? 6 : (i - 1) * 6 / (_high - 1)].ToString() : "▁" : on ? look.Full : look.Empty;
            Row one = new Row().Put(sign, on ? color.Bold(active) : theme.BorderStyle).Pad(SignWidth).Put(i < _high ? RowKit.Space(gap) : string.Empty, default);
            row.Put(clicks ? ClickMap.Mark(one, this, i) : one);
        }

        return row;
    }

    private Row Field(UiTheme theme, bool active, int room)
    {
        bool clicks = UiScreen.TakesClicks(this);
        // The words have the room of the longest one, so nothing moves.
        int word = _words.Take(_high).Select(CharacterWidth.Width).DefaultIfEmpty(0).Max();
        if (StarLook.Shape == RatingShape.Numbers)
        {
            var numbers = new Row();
            for (int i = 1; i <= _high; i++)
            {
                Row button = PromptLook.Button(i.ToString(CultureInfo.InvariantCulture), i == Value, theme, StarLook.Tone);
                numbers.Put(clicks ? ClickMap.Mark(button, this, i) : button);
            }

            if (numbers.Columns() <= room) return WithWord(numbers);
        }
        else
        {
            int wide = _high * SignWidth;
            if (wide + (_high - 1) <= room) return WithWord(Signs(Value, theme, active, 1, clicks));
            if (wide <= room) return Signs(Value, theme, active, 0, clicks);
        }

        // Too narrow for the signs: the number says it too.
        string text = Value == 0 ? Said($"– of {_high}") : Of(Value);
        return RowKit.Of(RowKit.Shorten(text, room), Value == 0 ? theme.MutedStyle : ColorOf(Value, theme));

        Row WithWord(Row row)
        {
            string text = WordOf(Value);
            return word == 0 || row.Columns() + 2 + word > room ? row : row.Put("  ", default).Put(new Row().Put(text, theme.TextStyle).Pad(word));
        }
    }

    /// <summary>One row for every number of points, the most at the top.</summary>
    private List<Row> List(UiTheme theme, bool active, int room, int rows)
    {
        var list = new List<Row>();
        bool clicks = UiScreen.TakesClicks(this);
        int gap = 2 + _high * SignWidth + (_high - 1) <= room ? 1 : 0;
        for (int i = _high; i >= Math.Max(1, _low); i--)
        {
            bool here = i == Value;
            Row row = RowKit.Of(here ? "❯ " : "  ", active ? theme.AccentStyle : theme.MutedStyle);
            Row signs = 2 + _high * SignWidth <= room ? Signs(i, theme, here, gap) : RowKit.Of(Of(i), here ? ColorOf(i, theme) : theme.MutedStyle);
            if (WordOf(i) is { Length: > 0 } word) signs.Put("  " + word, here ? theme.TextStyle.Bold() : theme.MutedStyle);
            row = row.Put(signs).Cut(room);
            list.Add(clicks ? ClickMap.Mark(row, this, i) : row);
        }

        if (list.Count <= rows) return list;
        int first = Math.Clamp(_high - Math.Max(1, Value) - rows / 2, 0, list.Count - rows);
        return list.GetRange(first, rows);
    }

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        Func<int, Row> keys = room => PromptLook.Keys(room, string.Empty, theme, (IsList ? "↑↓" : "←→", "choose"), ("Enter", "take"), (_high < 10 ? $"1-{_high}" : "0-9", "type"));
        return IsList ? With(theme, body: (room, rows) => List(theme, active, room, rows), keys: keys, openRows: 10)
            : With(theme, field: room => Field(theme, active, room), fieldRoom: Math.Min(24, _high * (SignWidth + 1) - 1), keys: keys);
    }
}
