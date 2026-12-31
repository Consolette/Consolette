using System.Reflection;
using System.Runtime.CompilerServices;

namespace Consolette.Showcase.Catalog.Reference;

/// <summary>Writes a member the way it stands in C#, with the types of what goes in and what comes out.</summary>
/// <param name="filled">The real types when the member comes from the base of a class.</param>
internal readonly struct Signature(Filled filled)
{
    /// <summary><c>new Table(params string[] columns)</c>.</summary>
    public IReadOnlyList<CodePart> Of(ConstructorInfo maker) => [new("new "), .. NameOf(maker.DeclaringType!), new("("), .. All(maker.GetParameters()), new(")")];

    /// <summary>
    /// <c>.Border(BorderStyle border)</c>. A method that gives back its own object says nothing about it, because then the next call can follow.
    /// </summary>
    public IReadOnlyList<CodePart> Of(MethodInfo method)
    {
        ParameterInfo[] parameters = method.GetParameters();
        bool isExtension = method.IsDefined(typeof(ExtensionAttribute), false);
        List<CodePart> code = [];
        if (isExtension) code.AddRange([.. TypeText.Of(parameters[0], filled), new(".")]);
        else code.Add(new(method.IsStatic ? Library.ShortName(method.DeclaringType!) + "." : method.IsPublic ? "." : ""));
        code.Add(new(method.Name));
        if (method.IsGenericMethod) code.Add(new($"<{string.Join(", ", method.GetGenericArguments().Select(type => type.Name))}>"));
        code.AddRange([new("("), .. All(isExtension ? parameters[1..] : parameters), new(")")]);
        if (method.ReturnType != typeof(void) && !IsItself(method)) code.AddRange([new(" → "), .. TypeText.Of(method.ReturnParameter, filled)]);
        return code;
    }

    /// <summary><c>.Width → int</c>, and <c>.Seconds → int { get; set; }</c> when a program can set it.</summary>
    public IReadOnlyList<CodePart> Of(PropertyInfo property)
    {
        ParameterInfo[] keys = property.GetIndexParameters();
        List<CodePart> code = keys.Length > 0 ? [new("["), .. All(keys), new("]")]
            : [new(property.GetMethod!.IsStatic ? Library.ShortName(property.DeclaringType!) + "." : property.GetMethod.IsPublic ? "." : ""), new(property.Name)];
        code.AddRange([new(" → "), .. TypeText.Of(property, filled)]);
        if (property.SetMethod is { IsPublic: true }) code.Add(new(IsPart(property) ? " { get; init; }" : " { get; set; }"));
        return code;
    }

    /// <summary><c>Sides = true</c>: a part of a look, with the value that it has when nobody writes another one.</summary>
    /// <param name="property">The part.</param>
    /// <param name="look">A look in which nobody changed anything.</param>
    public IReadOnlyList<CodePart> Of(PropertyInfo property, object look)
    {
        object? value = property.GetValue(look);
        List<CodePart> code = [new(property.Name), new(" = "), .. Value.Of(value)];
        if (value is null) code.AddRange([new("  // "), .. TypeText.Of(property, filled)]); // "null" does not say what can stand there
        return code;
    }

    /// <summary>A part of a look, or of another object that is written once: <c>new TableStyle { Sides = false }</c>.</summary>
    public static bool IsPart(PropertyInfo property) =>
        property.SetMethod is { IsPublic: true } set && set.ReturnParameter.GetRequiredCustomModifiers().Contains(typeof(IsExternalInit));

    /// <summary><c>Select&lt;T&gt;</c>.</summary>
    public static IReadOnlyList<CodePart> NameOf(Type type) => [new(Library.ShortName(type)), .. type.IsGenericType ? [new($"<{string.Join(", ", type.GetGenericArguments().Select(part => part.Name))}>")] : Array.Empty<CodePart>()];

    private static bool IsItself(MethodInfo method)
    {
        if (method.IsStatic) return false;
        Type back = method.ReturnType, own = method.DeclaringType!;
        return back == own || (back.IsGenericParameter && back.Name == "TSelf");
    }

    private List<CodePart> All(ParameterInfo[] parameters)
    {
        List<CodePart> code = [];
        foreach (ParameterInfo parameter in parameters)
        {
            if (code.Count > 0) code.Add(new(", "));
            if (parameter.IsDefined(typeof(ParamArrayAttribute)) || parameter.IsDefined(typeof(ParamCollectionAttribute))) code.Add(new("params "));
            if (parameter.ParameterType.IsByRef) code.Add(new(parameter.IsOut ? "out " : parameter.IsIn ? "in " : "ref "));
            code.AddRange([.. TypeText.Of(parameter, filled), new(" " + parameter.Name)]);
            if (parameter.HasDefaultValue) code.AddRange([new(" = "), .. Value.OfDefault(parameter)]);
        }

        return code;
    }
}
