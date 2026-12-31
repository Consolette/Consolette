using System.Reflection;
using System.Runtime.CompilerServices;

namespace Consolette.Showcase.Catalog.Reference;

/// <summary>What a class puts in the place of the types of its base: <c>Confirm : Prompt&lt;Confirm, bool&gt;</c>.</summary>
/// <param name="Base">The base with the real types, or null for a class that is described itself.</param>
internal readonly record struct Filled(Type? Base)
{
    /// <summary>Every type stays as it is.</summary>
    public static Filled Nothing => default;

    /// <summary>The real type for a parameter of the base, or null.</summary>
    public Type? For(Type parameter) =>
        parameter.IsGenericTypeParameter && Base is { IsGenericType: true } && Base.GetGenericTypeDefinition() == parameter.DeclaringType ? Base.GetGenericArguments()[parameter.GenericParameterPosition] : null;
}

/// <summary>
/// Writes the type of a parameter, a property or a result as it stands in C#. The question marks and the names in a tuple are no part of a
/// type in .NET. The compiler puts them beside it: one for every type inside, in the order in which they are written.
/// </summary>
internal sealed class TypeText
{
    private const byte CanBeEmpty = 2;

    private readonly List<CodePart> _code = [];
    private readonly byte[] _marks;
    private readonly IList<string?> _names;
    private readonly byte _usual;
    private readonly Filled _filled;
    private int _mark, _name;

    private TypeText(byte[]? marks, byte usual, IList<string?>? names, Filled filled) => (_marks, _usual, _names, _filled) = (marks ?? [], usual, names ?? [], filled);

    /// <summary>The type of a parameter, or of the result of a method.</summary>
    public static List<CodePart> Of(ParameterInfo parameter, Filled filled) => new TypeText(parameter.GetCustomAttribute<NullableAttribute>(false)?.NullableFlags, Usual(parameter.Member),
        parameter.GetCustomAttribute<TupleElementNamesAttribute>(false)?.TransformNames, filled).Read(parameter.ParameterType);

    /// <summary>The type of a property.</summary>
    public static List<CodePart> Of(PropertyInfo property, Filled filled) => new TypeText(property.GetCustomAttribute<NullableAttribute>(false)?.NullableFlags, Usual(property),
        property.GetCustomAttribute<TupleElementNamesAttribute>(false)?.TransformNames, filled).Read(property.PropertyType);

    /// <summary>What counts where nothing stands beside a type. The compiler writes it once for a whole method or class.</summary>
    private static byte Usual(MemberInfo? member)
    {
        for (; member is not null; member = member.DeclaringType)
            if (member.GetCustomAttribute<NullableContextAttribute>(false) is { } usual) return usual.Flag;
        return 0;
    }

    private List<CodePart> Read(Type type)
    {
        Add(type);
        return _code;
    }

    private void Add(Type type)
    {
        if (type.IsByRef)
        {
            Add(type.GetElementType()!);
            return;
        }

        if (Nullable.GetUnderlyingType(type) is { } value)
        {
            Add(value);
            Add("?");
            return;
        }

        // A number or an enum has no mark, everything else has one.
        bool canBeEmpty = (type.IsGenericParameter || type.IsGenericType || !type.IsValueType) && Mark() == CanBeEmpty;
        if (type.IsGenericParameter && _filled.For(type) is { } real)
        {
            _code.AddRange(new TypeText(null, 0, null, Filled.Nothing).Read(real));
            canBeEmpty &= !real.IsValueType || real.IsGenericParameter; // "bool" cannot be empty, also not in the place of "TResult?"
        }
        else if (type.IsArray)
        {
            Add(type.GetElementType()!);
            Add($"[{new string(',', type.GetArrayRank() - 1)}]");
        }
        else if (IsTuple(type))
        {
            AddTuple(type.GetGenericArguments());
        }
        else
        {
            _code.Add(new(KeywordOf(type) ?? Library.ShortName(type), type.Assembly == typeof(UI).Assembly && !type.IsGenericParameter ? Library.Definition(type) : null));
            if (type.IsGenericType) AddArguments(type.GetGenericArguments());
        }

        if (canBeEmpty) Add("?");
    }

    private void AddTuple(Type[] parts)
    {
        // The names of a tuple stand together, before those of a tuple in it.
        string?[] names = [.. parts.Select((_, i) => _name + i < _names.Count ? _names[_name + i] : null)];
        _name += parts.Length;
        Add("(");
        for (int i = 0; i < parts.Length; i++)
        {
            if (i > 0) Add(", ");
            Add(parts[i]);
            if (names[i] is { } name) Add(" " + name);
        }

        Add(")");
    }

    private void AddArguments(Type[] types)
    {
        Add("<");
        for (int i = 0; i < types.Length; i++)
        {
            if (i > 0) Add(", ");
            Add(types[i]);
        }

        Add(">");
    }

    private void Add(string text) => _code.Add(new(text));

    /// <summary>One mark alone counts for all types inside.</summary>
    private byte Mark() => _marks.Length switch { 0 => _usual, 1 => _marks[0], _ => _mark < _marks.Length ? _marks[_mark++] : (byte)0 };

    private static bool IsTuple(Type type) => type.IsGenericType && type.Namespace == nameof(System) && type.Name.StartsWith("ValueTuple`", StringComparison.Ordinal);

    /// <summary>"int" for <see cref="int"/>, and null for a type that has no word of its own.</summary>
    private static string? KeywordOf(Type type) => type.IsEnum ? null : Type.GetTypeCode(type) switch
    {
        TypeCode.Boolean => "bool",
        TypeCode.Byte => "byte",
        TypeCode.Char => "char",
        TypeCode.Decimal => "decimal",
        TypeCode.Double => "double",
        TypeCode.Int16 => "short",
        TypeCode.Int32 => "int",
        TypeCode.Int64 => "long",
        TypeCode.Single => "float",
        TypeCode.String => "string",
        TypeCode.UInt32 => "uint",
        TypeCode.UInt64 => "ulong",
        _ => type == typeof(object) ? "object" : null,
    };
}
