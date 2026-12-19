using System.Globalization;

namespace Consolette.Playground;

/// <summary>How a knob is changed.</summary>
public enum KnobKind
{
    /// <summary>One of several names, for example the looks of a component.</summary>
    Choice,

    /// <summary>One of some small sets of data.</summary>
    Data,

    /// <summary>"on" or "off".</summary>
    Toggle,

    /// <summary>A whole number between two limits.</summary>
    Number,

    /// <summary>Any text.</summary>
    Text,
}

/// <summary>
/// One thing that can be changed. Its value is always a text: a name out of <see cref="Choices"/>, "on" or "off", a number, or the
/// text itself. So a web page needs nothing but strings.
/// </summary>
public class Knob
{
    /// <summary>The word for a number that the component chooses by itself.</summary>
    public const string Auto = "auto";

    internal const string On = "on", Off = "off";

    internal Knob(KnobKind kind, string name, string start) => (Kind, Name, Start) = (kind, name, start);

    /// <summary>What it changes, for example "Style".</summary>
    public string Name { get; }

    /// <summary>How it is changed.</summary>
    public KnobKind Kind { get; }

    /// <summary>The value at the beginning. It does not stand in the code.</summary>
    public string Start { get; }

    /// <summary>The names to choose from. Empty for a number and a text.</summary>
    public IReadOnlyList<string> Choices { get; internal init; } = [];

    /// <summary>The smallest number.</summary>
    public int Smallest { get; internal init; }

    /// <summary>The largest number.</summary>
    public int Largest { get; internal init; }

    /// <summary>The distance between two numbers.</summary>
    public int Step { get; internal init; } = 1;

    /// <summary>True for a number that can also be <see cref="Auto"/>.</summary>
    public bool CanBeAuto => Kind == KnobKind.Number && Start == Auto;

    /// <summary>Makes a value that fits out of what somebody typed: a number gets into its limits, capital letters do not matter.</summary>
    internal string Fit(string value) => Kind switch
    {
        KnobKind.Text => value.Length > 400 ? value[..400] : value,
        KnobKind.Toggle => value.ToLowerInvariant() switch
        {
            On or "true" or "yes" or "1" => On,
            Off or "false" or "no" or "0" => Off,
            _ => throw Wrong(value, "on or off"),
        },
        KnobKind.Number when CanBeAuto && value.Equals(Auto, StringComparison.OrdinalIgnoreCase) => Auto,
        KnobKind.Number when int.TryParse(value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int number) =>
            Math.Clamp(number, Smallest, Largest).ToString(CultureInfo.InvariantCulture),
        KnobKind.Number => throw Wrong(value, $"a number from {Smallest} to {Largest}"),
        _ => Choices.FirstOrDefault(name => name.Equals(value, StringComparison.OrdinalIgnoreCase)) ?? throw Wrong(value, string.Join(", ", Choices)),
    };

    private ArgumentException Wrong(string value, string wanted) => new($"\"{value}\" does not fit to {Name}. It can be: {wanted}.", nameof(value));

    /// <summary>The value the way it stands in C#.</summary>
    internal virtual string Literal(string value) => Kind switch
    {
        KnobKind.Text => CodeText.Quote(value),
        KnobKind.Toggle => value == On ? "true" : "false",
        _ => value,
    };

    /// <summary>What the chosen option brings with it, or null.</summary>
    internal virtual Option? Chosen(string value) => null;
}

/// <summary>A knob with ready-made values.</summary>
internal sealed class ChoiceKnob<T>(KnobKind kind, string name, IReadOnlyList<Option<T>> options, string? start)
    : Knob(kind, name, start ?? options[0].Name), IChoice<T>
{
    public IReadOnlyList<Option<T>> Options => options;

    internal override string Literal(string value) => Find(value).Code;

    internal override Option? Chosen(string value) => Find(value);

    public T Value(string name) => Find(name).Value;

    private Option<T> Find(string name) => options.First(option => option.Name == name);
}

/// <summary>Finds the value of a name.</summary>
internal interface IChoice<out T>
{
    T Value(string name);
}
