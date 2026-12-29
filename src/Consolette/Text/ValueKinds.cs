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
    // Asked for every value that is shown, so it must cost nothing without a description. It is made for the first one, and a program
    // without any has nothing of it.
    private volatile Described? _described;

    internal ValueKinds()
    {
    }

    /// <summary>Describes a type. The second call for the same type goes on with the same description.</summary>
    public ValueKind<T> For<T>()
    {
        if (_described is null) Interlocked.CompareExchange(ref _described, new Described(), null);
        return _described.For<T>();
    }

    /// <summary>Removes the description of a type.</summary>
    public ValueKinds Forget<T>()
    {
        _described?.Forget(typeof(T));
        return this;
    }

    /// <summary>The description of this type, or of the nearest type it is made from.</summary>
    internal ValueKind? Find(Type type) => _described?.Find(type);

    internal ValueKind? Of(object? value) => value is null || _described is not { } all ? null : all.Find(value.GetType());

    private sealed class Described
    {
        private readonly ConcurrentDictionary<Type, ValueKind> _own = new();

        // The answer for types that were looked up, also for derived ones and for types that nobody described.
        private readonly ConcurrentDictionary<Type, ValueKind?> _found = new();

        public ValueKind<T> For<T>()
        {
            var kind = (ValueKind<T>)_own.GetOrAdd(typeof(T), _ => new ValueKind<T>());
            _found.Clear();
            return kind;
        }

        public void Forget(Type type)
        {
            _own.TryRemove(type, out _);
            _found.Clear();
        }

        public ValueKind? Find(Type type)
        {
            if (_found.TryGetValue(type, out ValueKind? known)) return known;
            ValueKind? kind = null;
            for (Type? at = Nullable.GetUnderlyingType(type) ?? type; at is not null && kind is null; at = at.BaseType) _own.TryGetValue(at, out kind);
            if (kind is null)
            {
                foreach ((Type described, ValueKind own) in _own)
                {
                    if (kind is null && described.IsInterface && described.IsAssignableFrom(type)) kind = own;
                }
            }

            return _found[type] = kind;
        }
    }
}
