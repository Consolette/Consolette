using System.ComponentModel;
using System.Reflection;

namespace Consolette.Tests;

/// <summary>
/// A text that is shown is a StyledLine, so that $"…" has tags and formats everywhere. This test goes over everything public and names the
/// parameters that still take a bare string. A new one is either a StyledLine, or it stands below with the reason why it is not.
/// </summary>
public sealed class BareStringTests
{
    /// <summary>Parameters that are not a text for a reader, whatever they belong to.</summary>
    private static readonly HashSet<string> Data =
    [
        // a place on the disk or in the web
        "address", "path", "paths", "folder", "startIn", "only", "file",
        // source code or data in a form of its own
        "code", "json", "patch", "before", "after", "hex", "pieces", "lines", "tags", "quotes",
        // a name of .NET or of a language
        "format", "pattern", "language", "property", "namespaces", "category",
        // a key to press
        "key", "keys",
        // another program or a command line
        "program", "arguments", "args", "commandLine", "command", "shell", "variable", "sequence", "output",
        // a name that finds something again
        "area", "areas", "header", "next", "to", "button",
        // signs that a style draws
        "frames", "icons", "marks", "sign", "symbol", "separator", "top", "middle", "bottom", "open", "close",
        // an answer, not a text about it
        "defaultValue", "startWith", "answers", "mustType",
        // a check gives back a plain message or null, also from a method of the user
        "check", "validate",
        // names from a culture or a list
        "months", "days", "titles",
        // a word to look for
        "word", "typed", "possible",
    ];

    /// <summary>Single places: "Type.Method.parameter".</summary>
    private static readonly HashSet<string> Places =
    [
        // a whole text in a language of its own: Markdown, codes of a terminal, a file
        "AnsiText.new.text", "BannerFont.Parse.text", "FlowChart.FromMermaid.text", "Markdown.Append.text", "Markdown.new.text", "UI.Markdown.text",
        "Pager.new.text", "Pager.Add.line", "UI.Pager.text", "Table.FromCsv.text", "UiCommandBase.Example.line",
        "CodeLanguageBuilder.Comments.line",
        // typed, copied, measured or looked for, but not shown
        "Confirm.MustType.text", "Prompt.Type.text", "TextPrompt.StartWith.text", "MemoryScreen.Type.text", "UiKeys.Type.text", "UiKeys.See.text", "UiKeys.Click.text", "UiKeys.RightClick.text", "UiKeys.Point.text", "UiKeys.Drag.from", "UiKeys.Drag.to",
        "TestInputReader.SendText.text", "TestTerminal.FindRow.text", "TestTerminal.Write.text", "Pager.Search.text", "Recording.Contains.text",
        "ListPrompt.Filter.text", "ListPrompt.SearchBy.text", "GridPrompt.SearchBy.text", "GridPrompt.Filter.words", "UI.Highlight.text",
        "UI.Copy.text", "QrCode.new.text", "CharacterWidth.Width.text", "CharacterWidth.Widths.texts", "Emoji.Replace.text",
        // a suggestion becomes the answer
        "WordPrompt.Suggest.text", "WordPrompt.Suggest.texts", "UiCommandBase.Suggest.words", "UiCommandBase.OneOf.words", "UiCommand.OneOf.values",
        // a name that finds something again; the text beside it is a StyledLine
        "FlowChart.Box.name", "FlowChart.Link.from", "Form.Color.name", "Form.Confirm.name", "Form.Date.name", "Form.Dates.name",
        "Form.Number.name", "Form.Password.name", "Form.Question.name", "Form.Rating.name", "Form.Select.name", "Form.SelectMany.name",
        "Form.Slider.name", "Form.Text.name", "Form.Time.name", "Form.Toggle.name", "FormAnswers.Get.name", "FormAnswers.Has.name",
        "FormAnswers.Items.name", "FormAnswers.Number.name", "FormAnswers.Text.name", "FormAnswers.Yes.name", "FormPrompt.FocusOn.name",
        "Split.Area.name", "Steps.Current.name", "Steps.Failed.name", "Steps.Skipped.name", "TabBar.Select.name", "Toggles.Add.name",
        "Toggles.IsOn.name", "Chips.Selected.texts", "Emoji.Find.name", "TagNames.Add.name", "TagNames.Remove.name", "UiThemes.Find.name",
        "WordPrompt.History.name", "TextArea.History.name", "Split.Movable.sizes",
        // words of the command line
        "UI.App.name", "UiCommand.Argument.name", "UiCommand.Arguments.name", "UiCommand.Count.name", "UiCommand.Flag.name",
        "UiCommand.Option.name", "UiCommand.Options.name", "UiCommand.Pairs.name", "UiCommand.Rest.name", "UiCommandBase.Command.name",
        // languages and the names in objects
        "TextArea.Language.name", "TextBox.Language.name", "CodeLanguages.Add.names", "CodeLanguages.Has.language", "CodeLanguageBuilder.Constants.words",
        "CodeLanguageBuilder.Keywords.words", "CodeLanguageBuilder.Types.words", "JsonView.Hide.names", "ObjectView.Hide.names",
        "FilePrompt.Only.names", "ColumnOptions.Name.name",
        // the texts of a list of strings; single texts go in as components
        "Columns.new.texts", "Stack.new.texts",
        // a dictionary of a language
        "UiWords.Add.words",
        // the signs for the end of work, such as an emoji
        "LiveStatus.Signs.ok", "LiveStatus.Signs.warn", "LiveStatus.Signs.error", "Progress.Signs.ok", "Progress.Signs.warn", "Progress.Signs.error",
        "TaskList.Signs.ok", "TaskList.Signs.warn", "TaskList.Signs.error",
        // data of a log
        "LogView.Add.from", "LogView.Add.values", "UiLog.With.name", "UiLog.WithData.values", "UiLog.Debug.values", "UiLog.Info.values",
        "UiLog.Ok.values", "UiLog.Warn.values", "UiLog.Error.values", "UiLog.Write.values",
        // a pair of a name and a function or a color
        "BarChart.From.series", "LineChart.From.series", "ColorPicker.Palette.colors",
        // colors are read from it
        "UiColor.Parse.text", "UiColor.TryParse.text",
        // the message of an exception is a string in .NET
        "UiAppException.new.message", "UiAppException.Unknown.kind",
        // the lowest level, below all texts
        "ScreenBuffer.WriteText.text", "ScreenText.Svg.title",
    ];

    [Fact]
    public void Every_place_that_shows_a_text_takes_a_styled_one()
    {
        string[] bare = [.. All().Where(p => !Data.Contains(p.Parameter.Name!) && !Places.Contains(NameOf(p.Type, p.Method, p.Parameter)))
            .Select(p => NameOf(p.Type, p.Method, p.Parameter)).Distinct().Order(StringComparer.Ordinal)];
        Assert.True(bare.Length == 0, "These take a bare string. Use StyledLine, or add the reason to this test:\n" + string.Join("\n", bare));
    }

    [Fact]
    public void Every_exception_is_still_needed()
    {
        var all = All().ToList();
        Assert.Empty(Places.Except(all.Select(p => NameOf(p.Type, p.Method, p.Parameter))));
        Assert.Empty(Data.Except(all.Select(p => p.Parameter.Name!)));
    }

    private static IEnumerable<(Type Type, MethodBase Method, ParameterInfo Parameter)> All()
    {
        const BindingFlags own = BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        foreach (Type type in typeof(UI).Assembly.GetExportedTypes().Where(type => !IsHidden(type)))
        {
            MethodBase[] methods = [.. type.GetMethods(own), .. type.GetConstructors(own)];
            foreach (MethodBase method in methods)
            {
                // The signs of a style, and what the compiler writes itself.
                if (method.IsSpecialName && !method.IsConstructor || method.Name == "Deconstruct" || IsHidden(method) || IsRecord(type) && method.IsConstructor) continue;
                foreach (ParameterInfo parameter in method.GetParameters())
                {
                    if (!Has(parameter.ParameterType, typeof(string)) || parameter.IsOut) continue;
                    if (methods.Any(other => other.Name == method.Name && other.GetParameters().Any(p => p.Name == parameter.Name && Shows(p.ParameterType)))) continue;
                    yield return (type, method, parameter);
                }
            }
        }
    }

    private static bool Shows(Type type) => Has(type, typeof(StyledLine)) || Has(type, typeof(UiComponent)) || Has(type, typeof(MarkupText));

    private static bool IsHidden(MemberInfo member) => member.GetCustomAttribute<EditorBrowsableAttribute>()?.State == EditorBrowsableState.Never;

    private static bool IsRecord(Type type) => type.GetMethod("<Clone>$") is not null || type.IsValueType && type.GetMethod("PrintMembers", BindingFlags.NonPublic | BindingFlags.Instance) is not null;

    /// <summary>True for the type itself, a list of it, a pair with it and a function that gives it. What a function gets does not count.</summary>
    private static bool Has(Type type, Type wanted)
    {
        if (type == wanted) return true;
        if (type.HasElementType) return Has(type.GetElementType()!, wanted);
        if (!type.IsGenericType) return false;
        Type[] parts = type.GetGenericArguments();
        return type.Name.StartsWith("Func", StringComparison.Ordinal) ? Has(parts[^1], wanted) : !type.Name.StartsWith("Action", StringComparison.Ordinal) && parts.Any(part => Has(part, wanted));
    }

    private static string NameOf(Type type, MethodBase method, ParameterInfo parameter) =>
        $"{type.Name.Split('`')[0]}.{(method.IsConstructor ? "new" : method.Name)}.{parameter.Name}";
}
