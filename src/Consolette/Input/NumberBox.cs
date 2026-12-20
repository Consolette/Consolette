using System.Globalization;
using System.Numerics;

namespace Consolette;

/// <summary>Asks for a whole number: <c>new NumberBox("Port").Range(1, 65535).Ask()</c>. Up and down change it by one step.</summary>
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
    private static readonly bool Decimals = T.CreateSaturating(0.5) != T.Zero;

    private T? _min, _max;
    private T _step = T.One;
    private string _unit = string.Empty;

    /// <summary>For a property like <c>int?</c>: nothing typed is an answer too.</summary>
    internal bool MayBeEmpty { get; set; }

    private bool IsNothing => MayBeEmpty && !HasDefault && string.IsNullOrWhiteSpace(Text);

    private protected override object? Boxed(T answer) => IsNothing ? null : answer;

    private protected NumberPrompt(StyledLine? label, IInputReader? reader) : base(label, reader) => Editor.Allows = MayType;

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
    public TSelf Unit(string unit)
    {
        _unit = unit ?? string.Empty;
        return (TSelf)this;
    }

    /// <summary>Makes the number one step bigger.</summary>
    public void Increment() => Move(_step, up: true);

    /// <summary>Makes the number one step smaller.</summary>
    public void Decrement() => Move(_step, up: false);

    private protected override string Behind => _unit;

    private protected override string Hint => HasDefault ? Written(DefaultValue) : (_min, _max) switch
    {
        ({ } min, { } max) => $"{Written(min)} to {Written(max)}",
        ({ } min, null) => $"from {Written(min)}",
        (null, { } max) => $"up to {Written(max)}",
        _ => string.Empty,
    };

    private protected override bool Use(ConsoleKeyInfo key)
    {
        T ten = T.CreateSaturating(10);
        switch (key.Key)
        {
            case ConsoleKey.UpArrow: return Move(_step, up: true);
            case ConsoleKey.DownArrow: return Move(_step, up: false);
            case ConsoleKey.PageUp: return Move(_step * ten, up: true);
            case ConsoleKey.PageDown: return Move(_step * ten, up: false);
            default: return base.Use(key);
        }
    }

    private protected override bool TryRead(out T answer, out string problem)
    {
        if (IsNothing)
        {
            (answer, problem) = (T.Zero, string.Empty);
            return true;
        }

        bool empty = string.IsNullOrWhiteSpace(Text);
        T? number = empty && HasDefault ? DefaultValue : Read(Text);
        answer = number ?? T.Zero;
        problem = number is null ? !empty && Text.Trim('-').All(char.IsAsciiDigit) && Text.Trim('-').Length > 0 ? "This number is too big" : Decimals ? "Please type a number" : "Please type a whole number"
            : Inside(answer) == answer ? string.Empty
            : (_min, _max) switch
            {
                ({ } min, { } max) => $"Please type a number from {Written(min)} to {Written(max)}",
                ({ } min, _) => $"Please type {Written(min)} or more",
                (_, { } max) => $"Please type {Written(max)} or less",
                _ => string.Empty,
            };
        return problem.Length == 0;
    }

    private protected override Row Describe(T answer, UiTheme theme) => IsNothing ? RowKit.Of("(empty)", theme.MutedStyle) :
        RowKit.Of(Written(answer), theme.AccentStyle.WithBold(false)).Put(_unit.Length > 0 ? " " + _unit : string.Empty, theme.MutedStyle);

    private static string Written(T value) => value.ToString(null, CultureInfo.InvariantCulture);

    /// <summary>Digits, a minus sign at the start, and one point or comma for numbers with decimal places.</summary>
    private static bool MayType(char c, string text, int at) => c switch
    {
        >= '0' and <= '9' => at > 0 || !text.StartsWith('-'),
        '-' => at == 0 && !text.StartsWith('-') && T.IsNegative(-T.One),
        '.' or ',' => Decimals && !text.Contains('.') && !text.Contains(',') && (at > 0 || !text.StartsWith('-')),
        _ => false,
    };

    private static T? Read(string text) =>
        T.TryParse(text.Trim().Replace(',', '.'), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out T number) ? number : null;

    private T Inside(T value) => _min is { } min && value < min ? min : _max is { } max && value > max ? max : value;

    private bool Move(T by, bool up)
    {
        T before = Value;
        // From nothing the first step goes to the nearest number of the range.
        T after = Read(Text) is null && !HasDefault && Inside(T.Zero) != T.Zero ? Inside(T.Zero) : Add(before, by, up);
        string text = Written(after);
        Editor.Replace(text, text.Length, joins: true);
        return true;
    }

    private T Add(T value, T by, bool up)
    {
        try
        {
            return Inside(checked(up ? value + by : value - by));
        }
        catch (OverflowException)
        {
            return value;
        }
    }
}
