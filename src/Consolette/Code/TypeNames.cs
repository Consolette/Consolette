using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>Names of types the way C# writes them. It reads only names, never members, so it is safe in trimmed programs.</summary>
internal static class TypeNames
{
    /// <summary>The name of a type the way C# writes it: List&lt;int&gt;, string[], int?. Types without a name give an empty text.</summary>
    public static string Of(Type type)
    {
        if (type.IsArray) return $"{Of(type.GetElementType()!)}[{new string(',', type.GetArrayRank() - 1)}]";
        if (Nullable.GetUnderlyingType(type) is { } inner) return Of(inner) + "?";
        if (type.Name.StartsWith('<')) return type.Name.Contains("Anonymous", StringComparison.Ordinal) ? string.Empty : "IEnumerable";
        if (!type.IsVisible && type.Namespace == "System.Linq") return "IEnumerable";
        if (!type.IsGenericType) return type.IsEnum || type.Namespace != "System" ? type.Name : Short(type.Name);
        Type[] arguments = type.GetGenericArguments();
        if (typeof(ITuple).IsAssignableFrom(type)) return $"({string.Join(", ", arguments.Select(Of))})";
        int tick = type.Name.IndexOf('`');
        string name = tick < 0 ? type.Name : type.Name[..tick];
        return $"{name}<{string.Join(", ", arguments.Select(argument => Of(argument) is { Length: > 0 } known ? known : "object"))}>";
    }

    /// <summary>The C# word for a type of .NET: "String" is "string".</summary>
    public static string Short(string name) => name switch
    {
        "Boolean" => "bool",
        "Byte" => "byte",
        "SByte" => "sbyte",
        "Char" => "char",
        "Decimal" => "decimal",
        "Double" => "double",
        "Single" => "float",
        "Int16" => "short",
        "UInt16" => "ushort",
        "Int32" => "int",
        "UInt32" => "uint",
        "Int64" => "long",
        "UInt64" => "ulong",
        "String" => "string",
        "Object" => "object",
        "Void" => "void",
        _ => name,
    };
}
