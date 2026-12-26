using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>
/// Asks for a value of any type. <c>UI.Values.For&lt;Money&gt;()</c> or <c>.Read(…)</c> says how a text becomes a value:
/// <c>new ValueBox&lt;Money&gt;("Price").Read(Money.Parse).Ask()</c>.
/// </summary>
public sealed class ValueBox<T> : WordPrompt<ValueBox<T>, T>
{
    private Func<string, T>? _read;
    private Func<T, string>? _show;
    private string? _message;

    /// <summary>Creates the question.</summary>
    public ValueBox(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
        if (UI.Values.Find(typeof(T)) is { HasChoices: true } kind) Suggest(_ => kind.Choices().Select(Answers.Text));
    }

    /// <summary>Makes a value from the typed text. An exception about the text means that it is wrong, and its message is shown.</summary>
    public ValueBox<T> Read(Func<string, T> read)
    {
        _read = read ?? throw new ArgumentNullException(nameof(read));
        return this;
    }

    /// <summary>The text of a value, for the default, the suggestions and the answer: <c>.Show(size => $"{size:bytes}")</c>.</summary>
    [OverloadResolutionPriority(1)]
    public ValueBox<T> Show(Func<T, StyledLine> show)
    {
        ArgumentNullException.ThrowIfNull(show);
        return Show((Func<T, string>)(value => show(value).Plain()));
    }

    /// <summary>Names a method that gives the text of a value.</summary>
    public ValueBox<T> Show(Func<T, string> show)
    {
        _show = show ?? throw new ArgumentNullException(nameof(show));
        return this;
    }

    /// <summary>Sets the message for a text that is not such a value.</summary>
    public ValueBox<T> WrongText(StyledLine message)
    {
        _message = message.Plain();
        return this;
    }

    private protected override bool TryParse(string text, out T answer, out string problem)
    {
        bool good = _read is null ? Answers.TryReadKnown(text, out answer, out problem) : Answers.TryReadWith(_read, text, out answer, out problem);
        if (!good) problem = _message ?? (problem.Length > 0 ? problem : Answers.Wanted(typeof(T)));
        return good;
    }

    private protected override bool TryEmpty(out T answer, out string problem)
    {
        answer = default!;
        problem = _message ?? Answers.Wanted(typeof(T));
        return false;
    }

    private protected override string TextOf(T answer) => _show is null ? Answers.Text(answer) : _show(answer);
}
