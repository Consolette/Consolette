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
