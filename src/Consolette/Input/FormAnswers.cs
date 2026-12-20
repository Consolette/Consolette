using System.Collections;
using System.Globalization;

namespace Consolette;

/// <summary>
/// The answers of a <see cref="Form"/>, by the names of its fields. A field that was hidden has no answer, see <see cref="Has"/>.
/// In a condition (<see cref="Form.When"/>) a field without a good answer counts as nothing: an empty text, 0 or no.
/// </summary>
public sealed class FormAnswers : IEnumerable<KeyValuePair<string, object?>>
{
    private readonly List<KeyValuePair<string, object?>> _answers;
    private readonly IReadOnlyList<string> _hidden;
    private readonly bool _soFar;

    internal FormAnswers(List<KeyValuePair<string, object?>> answers, IReadOnlyList<string>? hidden = null, bool soFar = false) =>
        (_answers, _hidden, _soFar) = (answers, hidden ?? [], soFar);

    /// <summary>Takes down what a condition reads, so that it is asked again only when one of these answers is another one.</summary>
    internal List<KeyValuePair<string, object?>>? Reads { get; set; }

    /// <summary>The names of the fields in their order.</summary>
    public IReadOnlyList<string> Names => [.. _answers.Select(answer => answer.Key)];

    /// <summary>True when the field has an answer. False for a field that was hidden: <c>if (app.Has("port")) …</c>.</summary>
    public bool Has(string name) => IndexOf(name) is >= 0 and var at && (!_soFar || Read(at) is not null);

    /// <summary>The answer of a field.</summary>
    public object? this[string name] => Find(name);

    /// <summary>The answer of a field in its type. Numbers become the type of number you ask for.</summary>
    public T Get<T>(string name)
    {
        object? answer = Find(name);
        if (answer is T typed) return typed;
        if (answer is null && (_soFar || default(T) is null)) return typeof(T) == typeof(string) ? (T)(object)string.Empty : default!;
        if (typeof(T) == typeof(string)) return (T)(object)Answers.Text(answer);
        Type type = Nullable.GetUnderlyingType(typeof(T)) ?? typeof(T);
        try
        {
            if (answer is IConvertible && (type.IsPrimitive || type == typeof(decimal))) return (T)Convert.ChangeType(answer, type, CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is FormatException or OverflowException or InvalidCastException)
        {
            throw Wrong(e);
        }

        throw Wrong(null);

        // The answer itself stays out of the message: it can be a password.
        InvalidCastException Wrong(Exception? inner)
        {
            string own = TypeNames.Of(answer?.GetType() ?? typeof(object));
            return new InvalidCastException($"The answer of the field \"{name}\" is of the type {own} and does not become {TypeNames.Of(typeof(T))}. Read it with Get<{own}>(\"{name}\").", inner);
        }
    }

    /// <summary>The answer of a field as a text.</summary>
    public string Text(string name) => Get<string>(name);

    /// <summary>The answer of a field for a whole number.</summary>
    public long Number(string name) => Get<long>(name);

    /// <summary>The answer of a yes/no field.</summary>
    public bool Yes(string name) => Get<bool>(name);

    /// <summary>The chosen items of a field with a list.</summary>
    public IReadOnlyList<T> Items<T>(string name) => _soFar ? Get<IReadOnlyList<T>?>(name) ?? [] : Get<IReadOnlyList<T>>(name);

    /// <summary>All answers with their names.</summary>
    public IEnumerator<KeyValuePair<string, object?>> GetEnumerator()
    {
        Reads?.AddRange(_answers);
        return _answers.GetEnumerator();
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    private int IndexOf(string name) => _answers.FindIndex(answer => string.Equals(answer.Key, name, StringComparison.OrdinalIgnoreCase));

    private object? Read(int at)
    {
        Reads?.Add(_answers[at]);
        return _answers[at].Value;
    }

    private object? Find(string name)
    {
        if (IndexOf(name) is >= 0 and var at) return Read(at);
        throw new KeyNotFoundException(_hidden.Contains(name, StringComparer.OrdinalIgnoreCase)
            ? $"The field \"{name}\" was hidden, so it has no answer. Ask with Has(\"{name}\") first."
            : $"The form has no field \"{name}\". Its fields are: {string.Join(", ", Names)}.");
    }
}
