using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Consolette.Showcase.Catalog.Reference;

/// <summary>The comments of the library. The compiler puts them into a file beside it, the same one that an editor shows.</summary>
internal static partial class Comments
{
    private static readonly Dictionary<string, XElement> ById = Load(Path.Combine(AppContext.BaseDirectory, "Consolette.xml"));

    [GeneratedRegex(@"\s+")] private static partial Regex Blanks();

    private static Dictionary<string, XElement> Load(string file)
    {
        if (!File.Exists(file)) throw new FileNotFoundException("The comments of the library are missing. They come with its build.", file);
        return XDocument.Load(file, LoadOptions.PreserveWhitespace).Descendants("member").ToDictionary(member => (string)member.Attribute("name")!);
    }

    /// <summary>
    /// Everything that has a comment of its own here and none in another version of the library, by the names that the compiler gives.
    /// Everything public has one, so this is what the other version does not have.
    /// </summary>
    /// <param name="file">The comments of the other version, for example those in the package on nuget.org.</param>
    public static HashSet<string> NewSince(string file)
    {
        Dictionary<string, XElement> old = Load(file);
        return [.. ById.Keys.Where(id => !old.ContainsKey(id))];
    }

    /// <summary>
    /// What the comment says, in Markdown: one line, and more only when it has an example. A member without a comment does what the interface or
    /// the base class says. Empty when nobody says anything. A class in several files has a comment in each, and the longest one is about all of it.
    /// </summary>
    public static string Of(MemberInfo member)
    {
        string about = ById.GetValueOrDefault(IdOf(member))?.Elements("summary").Select(TextOf).MaxBy(text => text.Length) ?? "";
        if (about.Length > 0) return about;
        if (AboveOf(member) is { } above) return Of(above);
        return member switch
        {
            ConstructorInfo maker when maker.GetParameters().Length == 0 => "A new one in which nothing is set yet.",
            MethodInfo { Name: "Dispose" } => "Ends it. With `using` this happens by itself.",
            _ => "",
        };
    }

    /// <summary>The words in one line. An example is a block of its own between them and keeps its lines.</summary>
    private static string TextOf(XElement summary)
    {
        var blocks = new List<string>();
        var words = new StringBuilder();
        foreach (XNode node in summary.Nodes())
        {
            if (node is XElement { Name.LocalName: "code" } code)
            {
                EndWords();
                blocks.Add($"```csharp\n{LinesOf(code.Value)}\n```");
            }
            else
            {
                words.Append(Markdown(node));
            }
        }

        EndWords();
        return string.Join("\n\n", blocks);

        void EndWords()
        {
            if (Blanks().Replace(words.ToString(), " ").Trim() is { Length: > 0 } text) blocks.Add(text);
            words.Clear();
        }
    }

    /// <summary>The lines of an example without the blanks that the file has in front of all of them.</summary>
    private static string LinesOf(string code)
    {
        string[] lines = code.ReplaceLineEndings("\n").Trim('\n').TrimEnd().Split('\n');
        int left = lines.Where(line => line.Trim().Length > 0).Min(line => line.Length - line.TrimStart().Length);
        return string.Join('\n', lines.Select(line => line[Math.Min(left, line.Length)..].TrimEnd()));
    }

    /// <summary>The member that this one takes the place of, in the base class or in an interface.</summary>
    private static MemberInfo? AboveOf(MemberInfo member)
    {
        if (member is PropertyInfo property && AboveOf(property.GetMethod!) is MethodInfo above)
            return above.DeclaringType!.GetProperties().FirstOrDefault(other => other.GetMethod == above);
        if (member is not MethodInfo { IsVirtual: true, DeclaringType: { IsInterface: false } type } method) return null;
        if (method.GetBaseDefinition() is var first && first != method) return first;
        foreach (Type one in type.GetInterfaces())
        {
            InterfaceMapping map = type.GetInterfaceMap(one);
            int at = Array.IndexOf(map.TargetMethods, method);
            if (at >= 0) return map.InterfaceMethods[at];
        }

        return null;
    }

    private static string Markdown(XNode node) => node switch
    {
        XText text => text.Value,
        XElement { Name.LocalName: "c" } code => $"`{code.Value}`",
        XElement { Name.LocalName: "see" or "seealso" } see when see.Attribute("cref") is { } to => $"`{Name(to.Value)}`",
        XElement { Name.LocalName: "see" } see when see.Attribute("langword") is { } word => $"`{word.Value}`",
        XElement { Name.LocalName: "see" } see when see.Attribute("href") is { } link => $"[{(see.IsEmpty ? link.Value : see.Value)}]({link.Value})",
        XElement { Name.LocalName: "paramref" or "typeparamref" } name => $"`{name.Attribute("name")!.Value}`",
        XElement other => " " + string.Concat(other.Nodes().Select(Markdown)) + " ",
        _ => "",
    };

    /// <summary>
    /// "Table.Border" for "M:Consolette.Table.Border(Consolette.BorderStyle)", and "Table" for a type. A base that only holds what several
    /// classes have in common has no page, so its name helps nobody.
    /// </summary>
    private static string Name(string id)
    {
        string path = id[2..].Split('(')[0];
        string[] names = [.. path.Split('.').Select(name => name.Split('`')[0])];
        if (id.StartsWith("T:", StringComparison.Ordinal)) return names[^1];
        return names[^1] == "#ctor" ? names[^2] : OptionPlaces.IsBase(names[^2]) ? names[^1] : $"{names[^2]}.{names[^1]}";
    }

    // ------------------------------------------------------------------ the names that the compiler gives

    /// <summary>"M:Consolette.Table.Border(Consolette.BorderStyle)".</summary>
    public static string IdOf(MemberInfo member) => member switch
    {
        Type type => $"T:{type.FullName}",
        FieldInfo field => $"F:{field.DeclaringType!.FullName}.{field.Name}",
        PropertyInfo property => $"P:{property.DeclaringType!.FullName}.{property.Name}{Parameters(property.GetIndexParameters())}",
        MethodInfo method => $"M:{method.DeclaringType!.FullName}.{method.Name}{(method.IsGenericMethod ? $"``{method.GetGenericArguments().Length}" : "")}{Parameters(method.GetParameters())}",
        ConstructorInfo maker => $"M:{maker.DeclaringType!.FullName}.#ctor{Parameters(maker.GetParameters())}",
        _ => throw new ArgumentException($"{member} has no comment", nameof(member)),
    };

    private static string Parameters(ParameterInfo[] parameters) => parameters.Length == 0 ? "" : $"({string.Join(',', parameters.Select(parameter => Id(parameter.ParameterType)))})";

    private static string Id(Type type)
    {
        if (type.IsByRef) return Id(type.GetElementType()!) + "@";
        if (type.IsArray) return $"{Id(type.GetElementType()!)}[{(type.GetArrayRank() == 1 ? "" : string.Join(',', Enumerable.Repeat("0:", type.GetArrayRank())))}]";
        if (type.IsGenericParameter) return (type.DeclaringMethod is null ? "`" : "``") + type.GenericParameterPosition;
        if (!type.IsGenericType) return type.FullName!.Replace('+', '.');
        var name = new StringBuilder(type.GetGenericTypeDefinition().FullName!.Split('`')[0]);
        return name.Append('{').AppendJoin(',', type.GetGenericArguments().Select(Id)).Append('}').ToString();
    }
}
