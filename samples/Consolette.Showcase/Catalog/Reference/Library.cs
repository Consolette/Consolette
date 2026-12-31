using System.ComponentModel;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Consolette.Showcase.Catalog.Reference;

/// <summary>What stands in the code: a text, or a type of the library that is described somewhere else.</summary>
internal readonly record struct CodePart(string Text, Type? Type = null);

/// <summary>One thing that a program can write: a method, a property, a way to make an object, or a value of an enum.</summary>
/// <param name="Name">For example <c>Border</c>, and the name of the type for a way to make an object.</param>
/// <param name="Code">How it is written, with the types and the values that are taken when nothing is given.</param>
/// <param name="About">What it does, in Markdown. It is the comment of the library.</param>
/// <param name="Id">The name that the compiler gives it, as in the file with the comments.</param>
internal sealed record Option(string Name, IReadOnlyList<CodePart> Code, string About, string Id)
{
    /// <summary>The code as a text.</summary>
    public string Text => string.Concat(Code.Select(part => part.Text));
}

/// <summary>A public type of the library with everything that it offers itself. What it has from its base type stands there.</summary>
/// <param name="Type">The type.</param>
/// <param name="About">What it is for, in Markdown.</param>
/// <param name="Make">How a program gets one: with <c>new</c>, or with a method of the type.</param>
/// <param name="Options">Methods, properties and values.</param>
/// <param name="Id">The name that the compiler gives it.</param>
internal sealed record LibraryType(Type Type, string About, IReadOnlyList<Option> Make, IReadOnlyList<Option> Options, string Id)
{
    /// <summary>The name without the types in angle brackets.</summary>
    public string Name => Library.ShortName(Type);

    /// <summary>The name as in C#, for example <c>Select&lt;T&gt;</c>.</summary>
    public string FullName { get; } = string.Concat(Signature.NameOf(Type).Select(part => part.Text));

    /// <summary>The nearest base that a program can see, with the types that this class gives it. Null when there is none.</summary>
    public Type? Base { get; } = Library.BaseOf(Type);

    /// <summary>A class with parts that are written at once: <c>new TableStyle { Sides = false }</c>.</summary>
    public bool IsLook => Library.IsLook(Type);

    /// <summary>A class with nothing but ready-made looks. The pictures of a component show all of them.</summary>
    public bool IsLooks => Library.IsNames(Type);
}

/// <summary>
/// Everything that the library offers, read from the library itself and from the comments in its code. So a list on the website has every
/// option, and none that does not exist.
/// </summary>
internal static class Library
{
    private const BindingFlags Own = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static readonly Dictionary<string, Type> ByName = typeof(UI).Assembly.GetExportedTypes().Where(type => !type.IsNested && !type.IsGenericType).ToDictionary(type => type.Name);

    /// <summary>All public types by their names.</summary>
    public static IReadOnlyList<LibraryType> Types { get; } = [.. typeof(UI).Assembly.GetExportedTypes().Where(type => !type.IsNested && !IsHidden(type))
        .OrderBy(ShortName, StringComparer.Ordinal).ThenBy(type => type.GetGenericArguments().Length).Select(Read)];

    private static readonly Dictionary<Type, LibraryType> ByType = Types.ToDictionary(type => type.Type);

    /// <summary>The description of a type, or null for a type of .NET.</summary>
    public static LibraryType? Find(Type type) => ByType.GetValueOrDefault(Definition(type));

    /// <summary>"Select" for <c>Select&lt;T&gt;</c>.</summary>
    public static string ShortName(Type type) => type.Name.Split('`')[0];

    /// <summary><c>Select&lt;T&gt;</c> for <c>Select&lt;string&gt;</c>.</summary>
    public static Type Definition(Type type) => type.IsGenericType ? type.GetGenericTypeDefinition() : type;

    /// <summary>The class with the ready-made looks of a style: <c>TableStyles</c> for <c>TableStyle</c>. Null when there is none.</summary>
    public static Type? Named(Type look) => ByName.GetValueOrDefault(look.Name + "s");

    /// <summary>True for a class such as <c>TableStyles</c>.</summary>
    public static bool IsNames(Type type) => type.Name.EndsWith("Styles", StringComparison.Ordinal) && ByName.ContainsKey(type.Name[..^1]);

    /// <summary>True for a class such as <c>TableStyle</c>.</summary>
    public static bool IsLook(Type type) => (type.Name.EndsWith("Style", StringComparison.Ordinal) || type == typeof(UiTheme) || type == typeof(ThemeGlyphs)) && type.GetConstructor(Type.EmptyTypes) is not null;

    /// <summary>The nearest public base of a class in the library.</summary>
    public static Type? BaseOf(Type type)
    {
        Type? above = type.IsClass ? type.BaseType : null;
        while (above is not null && !above.IsPublic) above = above.BaseType;
        return above?.Assembly == typeof(UI).Assembly ? above : null;
    }

    /// <summary>Reads a type. A base with the types that a class gives it is described with these types.</summary>
    public static LibraryType Read(Type type)
    {
        var signature = new Signature(new Filled(type));
        if (type.IsConstructedGenericType) type = type.GetGenericTypeDefinition();
        string about = Comments.Of(type), id = Comments.IdOf(type);
        if (type.IsEnum)
        {
            return new LibraryType(type, about, [], [.. type.GetFields(BindingFlags.Public | BindingFlags.Static)
                .Select(field => new Option(field.Name, [new($"{type.Name}."), new(field.Name)], Comments.Of(field), Comments.IdOf(field)))], id);
        }

        List<Option> make = [.. type.GetConstructors(Own).Where(IsForPrograms).Select(maker => new Option(ShortName(type), signature.Of(maker), Comments.Of(maker), Comments.IdOf(maker)))], options = [];
        object? look = IsLook(type) ? Activator.CreateInstance(type) : null;
        foreach (MemberInfo member in type.GetMembers(Own).Where(IsForPrograms).OrderBy(member => member.MetadataToken))
        {
            IReadOnlyList<CodePart>? code = member switch
            {
                PropertyInfo property when look is not null && Signature.IsPart(property) => signature.Of(property, look),
                PropertyInfo property => signature.Of(property),
                MethodInfo method => signature.Of(method),
                _ => null,
            };
            if (code is not null && !IsAgain(member)) (Makes(type, member) ? make : options).Add(new Option(member.Name, code, Comments.Of(member), Comments.IdOf(member)));
        }

        return new LibraryType(type, about, make, options, id);
    }

    /// <summary><c>Table.From(people)</c> makes a table. <c>UiThemes.Find(name)</c> makes no UiThemes.</summary>
    private static bool Makes(Type type, MemberInfo member) => member is MethodInfo { IsStatic: true } method && Definition(method.ReturnType) == type;

    /// <summary>A method that takes the place of the one in a public base. It does the same, and it is described there.</summary>
    private static bool IsAgain(MemberInfo member) =>
        (member as MethodInfo ?? (member as PropertyInfo)?.GetMethod) is { IsVirtual: true } method && method.GetBaseDefinition().DeclaringType is { IsPublic: true } first && first != method.DeclaringType;

    private static bool IsHidden(MemberInfo member) => member.GetCustomAttribute<EditorBrowsableAttribute>() is { State: EditorBrowsableState.Never };

    /// <summary>What a program can use. A record has many methods that nobody wrote, and every object has some more.</summary>
    private static bool IsForPrograms(MemberInfo member)
    {
        if (IsHidden(member) || member.GetCustomAttribute<CompilerGeneratedAttribute>() is not null) return false;
        return member switch
        {
            MethodInfo method => (method.IsPublic || method.IsFamily) && !method.IsSpecialName && !IsOfEveryObject(method),
            PropertyInfo property => property.GetMethod is { IsPublic: true } or { IsFamily: true } && property.Name != "EqualityContract",
            ConstructorInfo maker => maker.IsPublic && !IsCopy(maker) && !maker.DeclaringType!.IsAbstract,
            _ => false,
        };

        static bool IsCopy(ConstructorInfo maker) => maker.GetParameters() is [var only] && only.ParameterType == maker.DeclaringType;
        static bool IsOfEveryObject(MethodInfo method) => method.GetBaseDefinition().DeclaringType == typeof(object) || method.Name is "Equals" or "GetHashCode" or "Deconstruct" or "<Clone>$";
    }
}
