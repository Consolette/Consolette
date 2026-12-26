namespace Consolette;

/// <summary>A line of text for a property of any type that can be read from one. An empty line is nothing when the property may be empty.</summary>
internal sealed class PropertyBox : WordPrompt<PropertyBox, object?>
{
    private readonly PropertyFacts _facts;

    public PropertyBox(PropertyFacts facts) : base(facts.Label, null)
    {
        _facts = facts;
        Placeholder(facts.Example);
        if (facts.Start is { } start) StartWith(Answers.Text(start));
    }

    private protected override bool TryParse(string text, out object? answer, out string problem)
    {
        answer = null;
        problem = string.Empty;
        bool good = UI.Values.Find(_facts.Type) is { CanRead: true } own ? own.TryRead(text, out answer, out problem) : ValueText.TryRead(_facts.Type, text, out answer);
        if (!good && problem.Length == 0) problem = (DateText.Knows(_facts.Type) ? DateText.TwoDays(text) : null) ?? Said($"Please type {ValueText.Expected(_facts.Type)}");
        return good;
    }

    private protected override bool TryEmpty(out object? answer, out string problem)
    {
        (answer, problem) = (null, _facts.MayBeEmpty ? string.Empty
            : _facts.Missing ?? (ValueText.Knows(_facts.Type) ? Said($"Please type {ValueText.Expected(_facts.Type)}") : Said("Please type something")));
        return _facts.MayBeEmpty;
    }

    private protected override string QuietText => base.QuietText.Length > 0 ? base.QuietText : DateText.OrderOf(_facts.Type);

    private protected override string TextOf(object? answer) => Answers.Text(answer);
}
