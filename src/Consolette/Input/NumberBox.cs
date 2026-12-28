using System.Globalization;
using System.Numerics;

namespace Consolette;

/// <summary>Asks for a whole number: <c>new NumberBox("Port").Range(1, 65535).Ask()</c>. Up and down change it by one step; in a form they go to the next field.</summary>
public sealed class NumberBox : NumberPrompt<NumberBox, long>
{
    /// <summary>Creates the question.</summary>
    public NumberBox(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a number field that reads from <paramref name="reader"/>.</summary>
    public NumberBox(IInputReader reader) : base(null, reader)
    {
    }
}

/// <summary>Asks for a number of any type: <c>new NumberBox&lt;decimal&gt;("Price").Step(0.5m).Unit("€").Ask()</c>.</summary>
public sealed class NumberBox<T> : NumberPrompt<NumberBox<T>, T> where T : struct, INumber<T>
{
    /// <summary>Creates the question.</summary>
    public NumberBox(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a number field that reads from <paramref name="reader"/>.</summary>
    public NumberBox(IInputReader reader) : base(null, reader)
    {
    }
}

/// <summary>The base of the questions for a number.</summary>
public abstract class NumberPrompt<TSelf, T> : TextPrompt<TSelf, T>
    where TSelf : NumberPrompt<TSelf, T>
    where T : struct, INumber<T>
{
    // Only types with decimal places keep one half.
    private static readonly bool Decimals = T.CreateSaturating(0.5) != T.Zero, Positive = !T.IsNegative(-T.One);

    private T? _min, _max;
    private T _step = T.One;
    private string _unit = string.Empty;

    /// <summary>For a property like <c>int?</c>: nothing typed is an answer too.</summary>
    internal bool MayBeEmpty { get; set; }

    private bool IsNothing => MayBeEmpty && !HasDefault && string.IsNullOrWhiteSpace(Text);

    private protected override object? Boxed(T answer) => IsNothing ? null : answer;

    private protected NumberPrompt(StyledLine? label, IInputReader? reader) : base(label, reader)
    {
        Editor.Allows = MayType;
        Editor.Break = " | "; // two pasted numbers are never one
    }

    /// <summary>The number that is typed now, inside the range. 0 when nothing is typed.</summary>
    public T Value => Inside(Read(Text) ?? (HasDefault ? DefaultValue : T.Zero));

    /// <summary>Sets the smallest number.</summary>
    public TSelf Min(T smallest)
    {
        _min = smallest;
        return (TSelf)this;
    }

    /// <summary>Sets the largest number.</summary>
    public TSelf Max(T largest)
    {
        _max = largest;
        return (TSelf)this;
    }

    /// <summary>Sets the smallest and the largest number.</summary>
    public TSelf Range(T smallest, T largest) => Min(smallest).Max(largest);

    /// <summary>Sets how much the up and down arrows change the number. Page Up and Page Down change it by ten steps.</summary>
    public TSelf Step(T step)
    {
        _step = step;
        return (TSelf)this;
    }

    /// <summary>Shows a unit behind the number, for example "GB" or "€".</summary>
    public TSelf Unit(StyledLine unit)
    {
        _unit = unit.Plain();
        return (TSelf)this;
    }

    /// <summary>Makes the number one step bigger.</summary>
    public void Increment() => Move(1);

    /// <summary>Makes the number one step smaller.</summary>
    public void Decrement() => Move(-1);

    private protected override string Behind => _unit;

    private protected override string Hint => HasDefault ? Written(DefaultValue) : (_min, _max) switch
    {
        ({ } min, { } max) => Said($"{Written(min)} to {Written(max)}"),
        ({ } min, null) => Said($"from {Written(min)}"),
        (null, { } max) => Said($"up to {Written(max)}"),
        _ => string.Empty,
    };

    private protected override bool Use(ConsoleKeyInfo key) => key.Key switch
    {
        // In a form the arrows go from field to field. Somebody who walks through it must not change a number on the way.
        ConsoleKey.UpArrow when !InForm => Move(1),
        ConsoleKey.DownArrow when !InForm => Move(-1),
        ConsoleKey.PageUp when !InForm => Move(10),
        ConsoleKey.PageDown when !InForm => Move(-10),
        _ => base.Use(key),
    };

    private protected override bool TryRead(out T answer, out string problem)
    {
        if (IsNothing)
        {
            (answer, problem) = (T.Zero, string.Empty);
            return true;
        }

        problem = string.Empty;
        if (HasDefault && string.IsNullOrWhiteSpace(Text)) answer = DefaultValue;
        else if (!TryRead(Text, out answer, out problem)) return false;
        problem = Inside(answer) == answer ? string.Empty
            : (_min, _max) switch
            {
                ({ } min, { } max) => Said($"Please type a number from {Written(min)} to {Written(max)}"),
                ({ } min, _) => Said($"Please type {Written(min)} or more"),
                (_, { } max) => Said($"Please type {Written(max)} or less"),
                _ => string.Empty,
            };
        return problem.Length == 0;
    }

    private protected override Row Describe(T answer, UiTheme theme) => IsNothing ? RowKit.Of(Said("(empty)"), theme.MutedStyle) :
        RowKit.Of(Written(answer), theme.AccentStyle.Bold(false)).Put(_unit.Length > 0 ? " " + _unit : string.Empty, theme.MutedStyle);

    private static string Written(T value) => NumberText.Write(value);

    /// <summary>
    /// Everything that stands in numbers. What was pasted is shown as it is, and Enter says when it is not a number. Only a blank of a finger is left
    /// out: it stands between thousands and changes nothing.
    /// </summary>
    private static bool MayType(char c, string text, int at) => KeyBurst.IsFast || (c != ' ' && NumberText.IsPart(c, Decimals));

    private bool TryRead(string text, out T number, out string problem) => NumberText.TryRead(WithoutUnit(text.Trim()), Decimals, Positive, out number, out problem);

    /// <summary>"5 GB" is 5 when GB is the unit of the question.</summary>
    private string WithoutUnit(string text) => _unit.Length == 0 ? text
        : text.EndsWith(_unit, StringComparison.OrdinalIgnoreCase) ? text[..^_unit.Length]
        : text.StartsWith(_unit, StringComparison.OrdinalIgnoreCase) ? text[_unit.Length..] : text;

    private T? Read(string text) => TryRead(text, out T number, out _) ? number : null;

    private T Inside(T value) => _min is { } min && value < min ? min : _max is { } max && value > max ? max : value;

    private bool Move(int steps)
    {
        // From nothing the first step goes to the nearest number of the range.
        T after = Read(Text) is null && !HasDefault && Inside(T.Zero) != T.Zero ? Inside(T.Zero) : Add(Value, steps);
        string text = NumberText.WriteForField(after);
        Editor.Replace(text, text.Length, joins: true);
        return true;
    }

    private T Add(T value, int steps)
    {
        try
        {
            // 0.1 + 0.2 is 0.3 only when it is counted with decimal.
            if (Decimals && TryExact(value, out decimal from) && TryExact(_step, out decimal step)) return Inside(T.CreateSaturating(from + step * steps));
            T by = checked(_step * T.CreateSaturating(Math.Abs(steps)));
            return Inside(checked(steps > 0 ? value + by : value - by));
        }
        catch (OverflowException)
        {
            return value;
        }
    }

    private static bool TryExact(T value, out decimal exact) =>
        decimal.TryParse(value.ToString(null, CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out exact);
}
