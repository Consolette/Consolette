using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;

namespace Consolette;

/// <summary>
/// Makes objects of a class, a struct or a record from the values of its properties: with the constructor when its parameters have the
/// names of the properties, else with the setters.
/// </summary>
internal sealed class ObjectMaker<[DynamicallyAccessedMembers(Members)] T> where T : notnull
{
    public const DynamicallyAccessedMemberTypes Members = DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicConstructors;

    private const BindingFlags Plain = BindingFlags.DoNotWrapExceptions; // the program sees its own exceptions

    private static readonly MethodInfo Copy = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private readonly bool _hasGiven;
    private readonly T _given;
    private readonly List<PropertyInfo> _properties;
    private readonly ConstructorInfo? _constructor;
    private readonly ParameterInfo[] _parameters = [];
    private readonly object? _example;

    /// <param name="given">The object to change, when <paramref name="hasGiven"/> is true.</param>
    /// <param name="hasGiven">False: a new object is made.</param>
    public ObjectMaker(T given, bool hasGiven)
    {
        (_given, _hasGiven) = (given, hasGiven);
        _properties = [.. typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetMethod is { IsPublic: true } && property.GetIndexParameters().Length == 0)];
        ConstructorInfo[] constructors = typeof(T).GetConstructors();
        _constructor = constructors.FirstOrDefault(one => one.GetParameters().Length == 0)
            ?? constructors.Where(one => Array.TrueForAll(one.GetParameters(), parameter => Find(parameter.Name) is not null)).MaxBy(one => one.GetParameters().Length);
        _parameters = _constructor?.GetParameters() ?? [];
        if (hasGiven) _example = given;
        else if (_constructor is null && !typeof(T).IsValueType) throw new InvalidOperationException(
            $"A new {TypeNames.Of(typeof(T))} cannot be made: it has no public constructor that is empty or takes its properties. Give the form an object: new Form<{TypeNames.Of(typeof(T))}>(item).");
        else if (_parameters.Length == 0) _example = New([]);
    }

    /// <summary>The properties that can be filled, in their order.</summary>
    public IEnumerable<PropertyFacts> Fillable() => _properties.Where(property => CanSet(property) || ParameterOf(property) is not null).Select(Facts);

    /// <summary>The property with this name.</summary>
    public PropertyFacts Facts(string name)
    {
        if (Find(name) is not { } property) throw new ArgumentException($"{TypeNames.Of(typeof(T))} has no property \"{name}\".");
        if (!CanSet(property) && ParameterOf(property) is null) throw new ArgumentException($"{TypeNames.Of(typeof(T))}.{property.Name} cannot be set. It needs \"set\", \"init\" or a parameter of the constructor.");
        return Facts(property);
    }

    private PropertyFacts Facts(PropertyInfo property)
    {
        (_, object? start) = StartOf(property);
        return new PropertyFacts(property, ParameterOf(property), _hasGiven || !IsNothing(start) ? start : null);
    }

    /// <summary>The value that a property has without the form, when that is known.</summary>
    private (bool IsKnown, object? Value) StartOf(PropertyInfo property) =>
        _example is not null ? (true, property.GetValue(_example)) : ParameterOf(property) is { HasDefaultValue: true } parameter ? (true, parameter.DefaultValue) : (false, null);

    /// <summary>An empty field changes nothing when there was no text and no list before.</summary>
    private object? Kept(PropertyInfo property, object? value) => IsEmpty(value) && StartOf(property) is (true, null) ? null : value;

    private static bool IsEmpty(object? value) => value is "" or System.Collections.ICollection { Count: 0 };

    /// <summary>0, no and an empty text of a new object are no values that somebody has chosen.</summary>
    private static bool IsNothing(object? value) => value switch
    {
        null or false or "" => true,
        Enum one => EnumChoices.IsUnnamedZero(one),
        string or char => false,
        DateTime moment => moment == default,
        DateOnly day => day == default,
        TimeOnly time => time == default,
        TimeSpan span => span == default,
        Guid id => id == default,
        IConvertible number => number.ToDouble(CultureInfo.InvariantCulture) == 0,
        _ => false,
    };

    /// <summary>A new object with these values. The given one stays as it is, its other values are copied.</summary>
    public T Make(Dictionary<string, object?> values)
    {
        if (!_hasGiven) return New(values);
        if (!values.Keys.All(name => CanSet(Find(name)!))) return New(values);
        object copy = Copy.Invoke(_given, null)!;
        foreach ((string name, object? value) in values)
        {
            PropertyInfo property = Find(name)!;
            Set(property, copy, Kept(property, value));
        }

        return (T)copy;
    }

    /// <summary>
    /// Brings the values of <paramref name="made"/> into the object that was given, and returns that one. An object that never changes, such as
    /// most records, stays as it is, and the new one is returned.
    /// </summary>
    public T Keep(T made, IEnumerable<string> names)
    {
        List<PropertyInfo> changed = [.. names.Select(name => Find(name)!)];
        if (!_hasGiven || typeof(T).IsValueType || !changed.TrueForAll(property => CanSet(property) && !IsInit(property))) return made;
        foreach (PropertyInfo property in changed) Set(property, _given, property.GetValue(made));
        return _given;
    }

    private T New(Dictionary<string, object?> values)
    {
        object made = default(T)!;
        if (_constructor is not null)
        {
            object?[] arguments = Array.ConvertAll(_parameters, parameter =>
            {
                PropertyInfo property = Find(parameter.Name)!;
                return values.TryGetValue(property.Name, out object? value) ? Kept(property, value)
                    : _hasGiven ? property.GetValue(_given)
                    : parameter.HasDefaultValue ? parameter.DefaultValue : null;
            });
            made = _constructor.Invoke(Plain, null, arguments, null);
        }

        foreach (PropertyInfo property in _properties)
        {
            if (!CanSet(property) || ParameterOf(property) is not null) continue;
            if (values.TryGetValue(property.Name, out object? value))
            {
                if (!IsEmpty(value) || property.GetValue(made) is not null) Set(property, made, value);
            }
            else if (_hasGiven) Set(property, made, property.GetValue(_given));
        }

        return (T)made;
    }

    private PropertyInfo? Find(string? name) =>
        _properties.Find(property => property.Name == name) ?? _properties.Find(property => string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase));

    private ParameterInfo? ParameterOf(PropertyInfo property) => Array.Find(_parameters, parameter => Find(parameter.Name) == property);

    // null is the zero of a type that cannot be null.
    private static void Set(PropertyInfo property, object item, object? value) => property.SetValue(item, value, Plain, null, null, null);

    private static bool CanSet(PropertyInfo property) => property.SetMethod is { IsPublic: true };

    private static bool IsInit(PropertyInfo property) =>
        Array.Exists(property.SetMethod!.ReturnParameter.GetRequiredCustomModifiers(), one => one == typeof(System.Runtime.CompilerServices.IsExternalInit));
}
