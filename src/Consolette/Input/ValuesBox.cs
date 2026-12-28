namespace Consolette;

/// <summary>One line for a property with several simple values: <c>red, dark blue</c>.</summary>
internal sealed class ValuesBox : WordPrompt<ValuesBox, object?>
{
    private readonly PropertyFacts _facts;
    private readonly Type _item;
    private readonly Func<object?[], object> _make;
    private readonly string _first; // the values at the start as they stand in the field

    private ValuesBox(PropertyFacts facts, Type item, Func<object?[], object> make) : base(facts.Label, null)
    {
        (_facts, _item, _make) = (facts, item, make);
        facts.Become = all => all ?? make([]);
        Placeholder(facts.Example);
        if (ValueText.Choices(item) is { } names) Suggest(names);
        if (facts.Start is System.Collections.IEnumerable start) StartWith(ValuesInLine.Join(start.Cast<object?>().Select(Answers.Text)));
        _first = Text;
    }

    /// <summary>The question, or null for a property that is no list of simple values.</summary>
    public static ValuesBox? For(PropertyFacts facts) => ListTypes.MakerOf(facts.Type, out Type item) is { } make ? facts.On(new ValuesBox(facts, item, make)) : null;

    private protected override bool TryParse(string text, out object? answer, out string problem)
    {
        (answer, problem) = (_facts.Start, string.Empty);
        if (text == _first && answer is not null) return true; // nobody has changed it, so also what a line cannot show stays
        List<string> words = ValuesInLine.Split(text);
        var values = new object?[words.Count];
        for (int i = 0; i < values.Length; i++)
        {
            if (ValueText.TryRead(_item, words[i], out values[i])) continue;
            problem = $"\"{words[i]}\": {(ValueText.Choices(_item) is { } names ? Said($"Please type one of these: {string.Join(", ", names)}") : Said($"Please type {ValueText.Expected(_item)}"))}";
            return false;
        }

        answer = _make(values);
        return true;
    }

    private protected override bool TryEmpty(out object? answer, out string problem)
    {
        (answer, problem) = (_first.Length == 0 ? _facts.Start : null, _facts.MayBeEmpty ? string.Empty : _facts.Missing ?? Said("Please type something"));
        return _facts.MayBeEmpty;
    }

    private protected override string QuietText => base.QuietText is { Length: > 0 } example ? example : Said("with commas between them");

    private protected override string TextOf(object? answer) => answer is System.Collections.IEnumerable all ? ValuesInLine.Join(all.Cast<object?>().Select(Answers.Text)) : string.Empty;
}
