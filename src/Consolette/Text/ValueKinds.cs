using System.Collections.Concurrent;

namespace Consolette;

/// <summary>
/// How values of your own types become text and how text becomes a value again. Say it once, and tables, lists, trees,
/// key and value lists, logs, questions and the options of <c>UI.App</c> all know it.
/// <code>
/// UI.Values.For&lt;Money&gt;()
///     .Show(m => $"{m.Amount:0.00} {m.Currency}")
///     .Read(Money.Parse)
///     .Wanted("an amount like 12.50 EUR")
///     .Right();
///
/// Money price = UI.Ask&lt;Money&gt;("Price");
/// </code>
/// </summary>
public sealed class ValueKinds
{
    private readonly ConcurrentDictionary<Type, ValueKind> _own = new();

    // The answer for types that were looked up, also for derived ones and for types that nobody described.
    private readonly ConcurrentDictionary<Type, ValueKind?> _found = new();

    // Asked for every value that is shown, so it must cost nothing: IsEmpty of the list above takes all its locks.
    private volatile bool _any;

    internal ValueKinds()
    {
    }

    /// <summary>Describes a type. The second call for the same type goes on with the same description.</summary>
    public ValueKind<T> For<T>()
    {
        var kind = (ValueKind<T>)_own.GetOrAdd(typeof(T), _ => new ValueKind<T>());
        _any = true;
        _found.Clear();
        return kind;
    }

    /// <summary>Removes the description of a type.</summary>
    public ValueKinds Forget<T>()
    {
        _own.TryRemove(typeof(T), out _);
        _found.Clear();
        return this;
    }

    /// <summary>The description of this type, or of the nearest type it is made from.</summary>
    internal ValueKind? Find(Type type)
    {
        if (!_any) return null;
        if (_found.TryGetValue(type, out ValueKind? known)) return known;
        ValueKind? kind = null;
        for (Type? at = Nullable.GetUnderlyingType(type) ?? type; at is not null && kind is null; at = at.BaseType) _own.TryGetValue(at, out kind);
        kind ??= _own.FirstOrDefault(one => one.Key.IsInterface && one.Key.IsAssignableFrom(type)).Value;
        return _found[type] = kind;
    }

    internal ValueKind? Of(object? value) => value is null || !_any ? null : Find(value.GetType());
}

/// <summary>The part of <see cref="ValueKind{T}"/> that does not need the type.</summary>
public abstract class ValueKind
{
    private protected ValueKind()
    {
    }

    internal string? Expected { get; private protected set; }

    internal bool IsRight { get; private protected set; }

    internal abstract bool CanRead { get; }

    internal abstract bool HasChoices { get; }

    /// <summary>The text, or null when nothing was said about it.</summary>
    internal abstract string? Text(object value);

    /// <summary>What a table cell shows, or null for the text.</summary>
    internal abstract UiComponent? Look(object value);

    internal abstract IEnumerable<object?> Choices();

    /// <summary>Reads a text. The problem is empty when there are no words for it.</summary>
    internal abstract bool TryRead(string text, out object? value, out string problem);
}

/// <summary>Describes how values of one type are shown and read. Get it from <c>UI.Values.For&lt;T&gt;()</c>.</summary>
public sealed class ValueKind<T> : ValueKind
{
    private Func<T, StyledLine>? _show;
    private Func<T, string>? _text;
    private Func<T, UiComponent>? _look;
    private Func<string, T>? _read;
    private Func<IEnumerable<T>>? _choices;

    internal ValueKind()
    {
    }

    /// <summary>The text of a value.</summary>
    public ValueKind<T> Show(Func<T, string> text)
    {
        _text = text ?? throw new ArgumentNullException(nameof(text));
        return this;
    }

    /// <summary>The text of a value in colors: <c>.Show(x => UI.Line(x.Name).Muted(x.Region))</c>.</summary>
    public ValueKind<T> Show(Func<T, StyledLine> text)
    {
        _show = text ?? throw new ArgumentNullException(nameof(text));
        _text = value => text(value).PlainText;
        return this;
    }

    /// <summary>What a table cell shows instead of the text, for example a badge: <c>.Look(s => new Badge(s.Name, Tone.Success))</c>.</summary>
    public ValueKind<T> Look(Func<T, UiComponent> look)
    {
        _look = look ?? throw new ArgumentNullException(nameof(look));
        return this;
    }

    /// <summary>
    /// Makes a value from what a person typed. A <see cref="FormatException"/>, <see cref="ArgumentException"/> or
    /// <see cref="OverflowException"/> means that the text is wrong.
    /// </summary>
    public ValueKind<T> Read(Func<string, T> read)
    {
        _read = read ?? throw new ArgumentNullException(nameof(read));
        return this;
    }

    /// <summary>Words for what a right text is, best with an example: <c>.Wanted("an amount like 12.50 EUR")</c>.</summary>
    public ValueKind<T> Wanted(string example)
    {
        Expected = example;
        return this;
    }

    /// <summary>All values there are. A question for one becomes a list, and Tab offers them on the command line.</summary>
    public ValueKind<T> OneOf(params T[] values) => OneOf(() => values);

    /// <summary>All values there are, looked up when they are needed.</summary>
    public ValueKind<T> OneOf(Func<IEnumerable<T>> values)
    {
        _choices = values ?? throw new ArgumentNullException(nameof(values));
        return this;
    }

    /// <summary>Table cells with such a value stand on the right side, like numbers.</summary>
    public ValueKind<T> Right(bool right = true)
    {
        IsRight = right;
        return this;
    }

    internal override bool CanRead => _read is not null || _choices is not null;

    internal override bool HasChoices => _choices is not null;

    internal override string? Text(object value) => _text?.Invoke((T)value);

    internal override UiComponent? Look(object value) => _look is { } look ? look((T)value) : _show?.Invoke((T)value);

    internal override IEnumerable<object?> Choices() => _choices?.Invoke().Cast<object?>() ?? [];

    internal override bool TryRead(string text, out object? value, out string problem)
    {
        (value, problem) = (null, string.Empty);
        if (_choices is not null)
        {
            foreach (T one in _choices())
            {
                if (one is null || !Answers.Text(one).Equals(text.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                value = one;
                return true;
            }
        }

        if (_read is null) return false;
        try
        {
            value = _read(text);
            return value is not null;
        }
        catch (Exception e) when (e is FormatException or ArgumentException or OverflowException or KeyNotFoundException)
        {
            problem = e.Message;
            return false;
        }
    }
}
