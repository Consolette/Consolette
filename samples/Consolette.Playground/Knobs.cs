using System.Globalization;

namespace Consolette.Playground;

/// <summary>The values of all knobs of one component. The lambdas of <see cref="Play"/> read them with <c>k.Text("Title")</c>.</summary>
internal sealed class Knobs(IReadOnlyList<Knob> all)
{
    private readonly Dictionary<string, string> _values = all.ToDictionary(knob => knob.Name, knob => knob.Start);

    public IReadOnlyList<Knob> All => all;

    /// <summary>The value as a text.</summary>
    public string this[string name]
    {
        get => _values[Find(name).Name];
        set => _values[Find(name).Name] = Find(name).Fit(value);
    }

    public string Text(string name) => this[name];

    /// <summary>The words of a command line.</summary>
    public string[] Words(string name) => this[name].Split(' ', StringSplitOptions.RemoveEmptyEntries);

    public int Number(string name) => int.Parse(this[name], CultureInfo.InvariantCulture);

    public bool On(string name) => this[name] == Knob.On;

    public bool Changed(string name) => this[name] != Find(name).Start;

    public T Pick<T>(string name) => ((IChoice<T>)Find(name)).Value(this[name]);

    /// <summary>The rows of the data that is chosen.</summary>
    public Item[] Items => Pick<Item[]>(DataSets.Knob);

    /// <summary>The value the way it stands in C#.</summary>
    public string Literal(string name) => Find(name).Literal(this[name]);

    /// <summary>The options that are chosen now.</summary>
    public IEnumerable<Option> Chosen => all.Select(knob => knob.Chosen(_values[knob.Name])).OfType<Option>();

    public Knob Find(string name) =>
        all.FirstOrDefault(knob => knob.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"There is no knob \"{name}\". There are: {string.Join(", ", all.Select(knob => knob.Name))}.", nameof(name));
}
