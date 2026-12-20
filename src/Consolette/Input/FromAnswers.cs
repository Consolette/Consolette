using System.Collections;

namespace Consolette;

/// <summary>
/// Something that the program makes from the answers so far, for example the items of a list. It is made again only when one of the
/// answers that it has read is another one, so it may be slow, and a list does not jump back to its first item.
/// </summary>
internal sealed class FromAnswers<T>(Func<FormAnswers, T> make)
{
    private readonly List<KeyValuePair<string, object?>> _read = [];
    private bool _isMade;

    public T Value { get; private set; } = default!;

    /// <summary>Makes the value when it is not made yet or too old. True when it was made.</summary>
    public bool Renew(FormAnswers answers)
    {
        if (_isMade && !IsOld(answers)) return false;
        _read.Clear();
        answers.Reads = _read;
        try
        {
            Value = make(answers);
        }
        finally
        {
            answers.Reads = null;
        }

        return _isMade = true;
    }

    private bool IsOld(FormAnswers answers)
    {
        foreach ((string name, object? value) in _read)
        {
            if (!Same(value, answers[name])) return true;
        }

        return false;
    }

    private static bool Same(object? one, object? other) =>
        Equals(one, other) || (one is IEnumerable and not string && other is IEnumerable and not string && ((IEnumerable)one).Cast<object?>().SequenceEqual(((IEnumerable)other).Cast<object?>()));
}
