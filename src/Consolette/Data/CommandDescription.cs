using System.Collections;

namespace Consolette;

/// <summary>
/// Describes a command for other programs, with <c>--help --json</c>: how it is written, and what each argument and option can be. The words for a
/// value are those of JSON Schema.
/// </summary>
internal static class CommandDescription
{
    /// <summary>One command with everything below it. When it is not the program itself, the options that it shares with others stand there too.</summary>
    public static void Write(DataWriter data, CommandDefinition command, bool isTop = true) => data.Object(() =>
    {
        data.Pair("name", command.Name);
        Several(data, "aliases", [.. command.Names.Skip(1)], data.Text);
        Text(data, "description", command.Help);
        Text(data, "about", command.About?.PlainText);
        if (command.Parent is null) data.Pair("version", command.VersionText);
        data.Pair("usage", CommandHelp.Usage(command));
        Several(data, "arguments", [.. command.Parameters.Where(p => p.Kind is ParameterKind.Argument or ParameterKind.Rest)], p => Write(data, p));
        Several(data, "options", [.. command.Options], p => Write(data, p));
        if (isTop) Several(data, "sharedOptions", [.. command.SharedOptions], p => Write(data, p));
        Several(data, "examples", command.Examples, example => data.Object(() =>
        {
            data.Pair("command", example.Code);
            Text(data, "description", example.What);
        }));
        Several(data, "exitCodes", CommandHelp.ExitCodes(command), code => data.Object(() =>
        {
            data.Pair("code", code.Code);
            Text(data, "description", code.What);
        }));
        if (command.Chain.Any(c => c.IsReadOnly)) data.Pair("readOnly", true);
        if (command.Commands.FindAll(c => !c.IsHidden) is not { Count: > 0 } commands) return;
        data.Name("commands");
        data.List(commands, c => Write(data, c, isTop: false), lines: true);
    });

    private static void Write(DataWriter data, Parameter parameter) => data.Object(() =>
    {
        data.Pair("name", parameter.IsNamed ? parameter.Label : parameter.Name);
        Several(data, "aliases", [.. parameter.Names.Select(name => "--" + name).Concat(parameter.Letters.Select(letter => "-" + letter)).Skip(1)], data.Text);
        Text(data, "description", parameter.Help);
        if (parameter.Kind == ParameterKind.Count) data.Type("boolean"); // -vvv: a switch that is repeated, it takes no number
        else Schema(data, parameter);
        Text(data, "value", Expected(parameter));
        if (!parameter.HasFallback) data.Pair("required", true);
        if (parameter.IsNamed && (parameter.IsMany || parameter.Kind == ParameterKind.Count)) data.Pair("repeated", true);
        if (parameter.MayBeAlone) data.Pair("valueOptional", true);
        if (parameter.Kind == ParameterKind.Rest) data.Pair("after", "--");
        if (parameter.Kind == ParameterKind.Flag && parameter.Fallback is true) data.Pair("off", "--no-" + parameter.Name);
        Text(data, "environmentVariable", parameter.Environment);
        if (parameter.IsSecret) data.Pair("secret", true);
    });

    // ------------------------------------------------------------------ values

    /// <summary>The kind of a value, the words and the numbers that are possible, and what it is when nobody gives it.</summary>
    /// <param name="data">Gets it.</param>
    /// <param name="parameter">The option or argument.</param>
    /// <param name="isKept">True when the reader keeps it for a while. Then words that can change are only examples.</param>
    public static void Schema(DataWriter data, Parameter parameter, bool isKept = false)
    {
        if (parameter.Kind is ParameterKind.Flag or ParameterKind.Count) data.Type(parameter.Kind == ParameterKind.Flag ? "boolean" : "integer");
        else if (parameter is Parameter<IReadOnlyDictionary<string, string>>)
        {
            data.Type("object");
            data.Name("additionalProperties");
            data.Object(() => data.Type("string"));
        }
        else if (parameter.IsMany || parameter.Kind == ParameterKind.Rest)
        {
            data.Type("array");
            data.Name("items");
            data.Object(() => One(data, parameter, isKept));
            if (parameter.AtLeast > 0) data.Pair("minItems", parameter.AtLeast);
        }
        else One(data, parameter, isKept);

        if (parameter.Kind == ParameterKind.Count) data.Pair("minimum", 0);
        if (parameter.Kind == ParameterKind.Flag && parameter.Fallback is true) data.Pair("default", true);
        if (parameter.FallbackText.Length == 0) return;
        data.Name("default");
        if (parameter.Fallback is IEnumerable many and not string) data.List(many.Cast<object?>(), value => Value(data, parameter, value));
        else Value(data, parameter, parameter.Fallback);
    }

    private static void One(DataWriter data, Parameter parameter, bool isKept)
    {
        string kind = KindOf(parameter);
        data.Type(kind);
        if (parameter.OnlyChoices && !(isKept && parameter.ChoicesChange)) Several(data, "enum", parameter.Offered(), word => Word(data, kind, word));
        else Several(data, "examples", [.. parameter.Offered().Take(12)], word => Word(data, kind, word));
        if (kind == "string" && !parameter.IsReadByItself && Format(parameter.ValueType) is { } format) data.Pair("format", format);
        if (kind == "string" || Limits(parameter) is not { } limits) return;
        data.Pair("minimum", limits.Least);
        data.Pair("maximum", limits.Most);
    }

    /// <summary>The smallest and the largest value. For several values they stand in a list: <c>.Range([1], [5])</c>.</summary>
    private static (object Least, object Most)? Limits(Parameter parameter)
    {
        return (One(parameter.Limits.Least), One(parameter.Limits.Most)) is ({ } least, { } most) ? (least, most) : null;
        static object? One(object? limit) => limit is Array all ? all.Length == 1 ? all.GetValue(0) : null : limit;
    }

    public static string KindOf(Parameter parameter)
    {
        if (parameter.IsReadByItself || UI.Values.Find(parameter.ValueType) is not null) return "string"; // only the program knows how it is written
        string kind = ValueText.NameOf(parameter.ValueType) switch
        {
            "number" => IsWhole(Nullable.GetUnderlyingType(parameter.ValueType) ?? parameter.ValueType) ? "integer" : "number",
            "yes|no" => "boolean",
            _ => "string",
        };
        return kind != "string" && parameter.OnlyChoices && !Array.TrueForAll(parameter.Offered(), DataNames.IsNumber) ? "string" : kind;
    }

    private static bool IsWhole(Type type) => type == typeof(int) || type == typeof(long) || type == typeof(short) || type == typeof(byte);

    /// <summary>The names that JSON Schema has for a form. The others are told in words, see <see cref="Expected"/>.</summary>
    private static string? Format(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type == typeof(DateOnly) ? "date" : type == typeof(DateTime) || type == typeof(DateTimeOffset) ? "date-time" : type == typeof(Uri) ? "uri" : type == typeof(Guid) ? "uuid" : null;
    }

    /// <summary>What to write for a value that is more than any text or number: "a duration like 90s, 5m or 1h30m, from 1m to 5h".</summary>
    public static string? Expected(Parameter parameter)
    {
        string? form = Form(parameter) ?? (IsSwitch(parameter) || parameter.OnlyChoices || parameter.ValueName is "text" or "number" or "yes|no" ? null : parameter.ValueName); // "file", or what .Called("columns") says
        return KindOf(parameter) != "string" || Range(parameter) is not { } range ? form : form is null ? range : $"{form}, {range}";
    }

    /// <summary>What the help says about a value: from where to where, or how it is written when nothing else shows it.</summary>
    public static string? Allowed(Parameter parameter) => Range(parameter) ?? (IsShown(parameter) ? null : Form(parameter));

    /// <summary>True when the default or the name of the value tells how it is written: "&lt;08:30&gt;", but not "&lt;time&gt;". Everybody can write a letter.</summary>
    private static bool IsShown(Parameter parameter) =>
        parameter.FallbackText.Length > 0 || parameter.ValueName != ValueText.NameOf(parameter.ValueType) || parameter.ValueName == "letter";

    private static string? Range(Parameter parameter) => Limits(parameter) is { } limits ? Said($"from {ValueText.Write(limits.Least)} to {ValueText.Write(limits.Most)}") : null;

    /// <summary>"a date like 2027-03-31". Null for a value that everybody can write.</summary>
    private static string? Form(Parameter parameter) => parameter switch
    {
        { IsReadByItself: true } or { OnlyChoices: true } => null,
        _ when IsSwitch(parameter) => null,
        _ when UI.Values.Find(parameter.ValueType)?.Expected is { } own => own,
        _ => ValueText.NameOf(parameter.ValueType) is "date" or "time" or "duration" or "address" or "letter" or "color" or "id" ? ValueText.Expected(parameter.ValueType) : null,
    };

    private static bool IsSwitch(Parameter parameter) => parameter.Kind is ParameterKind.Flag or ParameterKind.Count;

    private static void Value(DataWriter data, Parameter parameter, object? value)
    {
        if (KindOf(parameter) == "string") data.Text(ValueText.Write(value));
        else data.Value(value);
    }

    private static void Word(DataWriter data, string kind, string word)
    {
        if (kind == "string") data.Text(word);
        else data.Number(word);
    }

    // ------------------------------------------------------------------ what is not there is not written

    private static void Several<T>(DataWriter data, string name, IReadOnlyCollection<T> items, Action<T> write)
    {
        if (items.Count == 0) return;
        data.Name(name);
        data.List(items, write);
    }

    private static void Text(DataWriter data, string name, string? text)
    {
        if (!string.IsNullOrEmpty(text)) data.Pair(name, text);
    }
}
