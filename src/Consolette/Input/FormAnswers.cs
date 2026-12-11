using System.Collections;
using System.Globalization;

namespace Consolette;

/// <summary>The answers of a <see cref="Form"/>, by the names of its fields.</summary>
public sealed class FormAnswers : IEnumerable<KeyValuePair<string, object?>>
{
    private readonly List<KeyValuePair<string, object?>> _answers;

    internal FormAnswers(List<KeyValuePair<string, object?>> answers) => _answers = answers;

    /// <summary>The names of the fields in their order.</summary>
    public IReadOnlyList<string> Names => [.. _answers.Select(answer => answer.Key)];

    /// <summary>The answer of a field.</summary>
    public object? this[string name] => Find(name);

    /// <summary>The answer of a field in its type. Numbers become the type of number you ask for.</summary>
    public T Get<T>(string name)
    {
        object? answer = Find(name);
        if (answer is T typed) return typed;
        if (typeof(T) == typeof(string)) return (T)(object)Answers.Text(answer);
        if (answer is IConvertible && typeof(T).IsPrimitive | typeof(T) == typeof(decimal))
        {
            return (T)Convert.ChangeType(answer, typeof(T), CultureInfo.InvariantCulture);
        }

        if (answer is null && default(T) is null) return default!;
        throw new InvalidCastException($"The field \"{name}\" has a value of the type {answer?.GetType().Name ?? "null"}, not {typeof(T).Name}.");
    }

    /// <summary>The answer of a field as a text.</summary>
    public string Text(string name) => Get<string>(name);

    /// <summary>The answer of a field for a whole number.</summary>
    public long Number(string name) => Get<long>(name);

    /// <summary>The answer of a yes/no field.</summary>
    public bool Yes(string name) => Get<bool>(name);

    /// <summary>The chosen items of a field with a list.</summary>
    public IReadOnlyList<T> Items<T>(string name) => Get<IReadOnlyList<T>>(name);

    /// <summary>All answers with their names.</summary>
    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator() => _answers.GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private object? Find(string name)
    {
        foreach (var (key, value) in _answers)
        {
            if (string.Equals(key, name, StringComparison.OrdinalIgnoreCase)) return value;
        }

        throw new KeyNotFoundException($"The form has no field \"{name}\". Its fields are: {string.Join(", ", Names)}.");
    }
}
