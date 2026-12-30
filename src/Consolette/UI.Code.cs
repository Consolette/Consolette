using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Consolette;

/// <summary>Code, data, changes and errors in one line each.</summary>
public static partial class UI
{
    /// <summary>Writes code in colors: <c>UI.Code("var x = 1;", "csharp")</c>.</summary>
    public static int Code(string code, string language = "") => Print(new CodeBlock(code, language));

    /// <summary>Writes JSON in colors. In a pipe or a file it stays JSON that another program can read. Broken JSON is shown with a mark at the mistake.</summary>
    public static int Json(string json) => Print(JsonView.From(json));

    /// <summary>Writes JSON in colors.</summary>
    public static int Json(JsonElement json) => Print(JsonView.From(json));

    /// <summary>Writes any object as JSON: <c>UI.Json(order);</c>. Without options the names begin with a small letter as on the web, and enums are words.</summary>
    [RequiresUnreferencedCode(ObjectReader.Why), RequiresDynamicCode(ObjectReader.Why)]
    public static int Json<T>(T value, JsonSerializerOptions? options = null) => Print(JsonView.From(value, options));

    /// <summary>Writes an object as JSON in a native program: <c>UI.Json(order, MyJson.Default.Order);</c>.</summary>
    public static int Json<T>(T value, JsonTypeInfo<T> type) => Print(JsonView.From(value, type));

    /// <summary>Writes what changed between two texts.</summary>
    public static int Diff(string before, string after) => Print(DiffView.Of(before, after));

    /// <summary>Writes a text with headings, lists, tables and code that is written in Markdown.</summary>
    public static int Markdown(string text) => Print(new Markdown(text));

    /// <summary>Writes an error: the message, your own lines of code, and what caused it.</summary>
    public static int Error(Exception error) => Print(ErrorView(error));

    /// <summary>
    /// Writes any value with everything in it, and gives it back: <c>var total = UI.Dump(order).Total;</c>.
    /// </summary>
    [RequiresUnreferencedCode(ObjectReader.Why)]
    public static T Dump<T>(T value)
    {
        Print(new ObjectView(value));
        return value;
    }

    /// <summary>Writes any value with a title, and gives it back: <c>UI.Dump("The order", order);</c>.</summary>
    [RequiresUnreferencedCode(ObjectReader.Why)]
    public static T Dump<T>(StyledLine title, T value)
    {
        Print(new ObjectView(value).Title(title));
        return value;
    }
}
