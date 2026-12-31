using System.Text.RegularExpressions;
using Consolette.Showcase.Catalog.Site;

namespace Consolette.Showcase.Catalog.Reference;

/// <summary>
/// What the library has and the package on nuget.org does not have yet. The website describes the newest code, so it has to say what nobody
/// can use today.
/// </summary>
internal sealed class Unreleased
{
    /// <summary>The page of the programs to copy, in <see cref="OldNames"/>.</summary>
    internal const string Programs = "Programs";

    /// <summary>The page with one line of code for every task, in <see cref="OldNames"/>. Its examples are the tasks.</summary>
    internal const string Tasks = "Tasks";

    /// <summary>
    /// Examples, programs and tasks whose code looks as before and that show something new: another way to call it, or another behaviour. Each
    /// stands with something that came in the same version, by the name that the compiler gives, so its mark goes away by itself.
    /// </summary>
    internal static readonly (string Page, string Example, string With)[] OldNames =
    [
        ("JsonView", "From an object", "M:Consolette.UI.Json``1(``0,System.Text.Json.JsonSerializerOptions)"),
        ("TextBox", "Mark and copy", "M:Consolette.UiKeys.Drag(System.String,System.String)"),
        ("DataGrid", "Mark and copy rows", "P:Consolette.GridPrompt`3.MarkedItems"),
        ("DataGrid", "Rows that come live", "M:Consolette.GridPrompt`3.Follow(System.Boolean)"),
        (Programs, "logs", "M:Consolette.GridPrompt`3.Follow(System.Boolean)"),
        (Tasks, "JSON of an object", "M:Consolette.UI.Json``1(``0,System.Text.Json.JsonSerializerOptions)"),
        (Tasks, "The same without its colors", "P:Consolette.AnsiText.PlainText"),
        (Tasks, "Pictures in a full window", "P:Consolette.UI.WindowTitle"),
        (Tasks, "The tab says that the program works, waits for an answer, is done or went wrong", "P:Consolette.TerminalInfo.HasTabState"),
        (Tasks, "Mark, copy and cut what is typed", "M:Consolette.UiKeys.Drag(System.String,System.String)"),
        (Tasks, "A board with live data", "M:Consolette.GridPrompt`3.Follow(System.Boolean)"),
        (Tasks, "Copy rows of a table into a spreadsheet", "P:Consolette.GridPrompt`3.MarkedItems"),
        (Tasks, "A table that grows", "M:Consolette.GridPrompt`3.Follow(System.Boolean)"),
        (Tasks, "The same for an AI agent in a terminal", "P:Consolette.TerminalInfo.Agent"),
    ];

    /// <summary>
    /// What the program <c>cui</c> has learned, for the pages of text. Each stands with something of the library that came in the same version,
    /// like the examples above.
    /// </summary>
    internal static readonly (string Command, string Option, string With)[] Commands =
    [
        ("cui show", "", "M:Consolette.CodeLanguages.Has(System.String)"),
        ("cui init", "--show", "M:Consolette.CodeLanguages.Has(System.String)"),
        ("cui banner", "--move", "T:Consolette.BannerMove"),
        ("cui banner", "--list", "T:Consolette.BannerMove"),
        ("cui table", "--group", "P:Consolette.UI.WindowTitle"),
    ];

    private readonly HashSet<string> _ids;
    private readonly Regex? _names;

    /// <param name="released">The Consolette.xml of the package, or null when nobody gave one. Then nothing is new.</param>
    public Unreleased(string? released)
    {
        _ids = released is null ? [] : Comments.NewSince(released);
        List<string> ways = [.. WaysToWrite()];
        if (ways.Count > 0) _names = new Regex(string.Join('|', ways), RegexOptions.CultureInvariant);
    }

    /// <summary>True when a program can use something new.</summary>
    public bool Any => _names is not null;

    /// <summary>True for a new class.</summary>
    public bool Has(LibraryType? type) => type is not null && _ids.Contains(type.Id);

    /// <summary>True for a new option.</summary>
    public bool Has(Option option) => _ids.Contains(option.Id);

    /// <summary>True for an example that needs something new.</summary>
    public bool IsIn(Example example) => IsIn(example.Component, example.Name, example.Code);

    /// <summary>True for a program that needs something new.</summary>
    public bool IsIn(ProgramToCopy program) => IsIn(Programs, program.Name, program.Code.Code);

    /// <summary>True for a task whose line needs something new, in C# or for a shell.</summary>
    public bool IsTask(string task, string code) => IsIn(Tasks, task, code) || CommandsIn(code).Any();

    private bool IsIn(string page, string name, string? code) =>
        IsIn(code) || OldNames.Any(old => old.Page == page && old.Example == name && _ids.Contains(old.With));

    /// <summary>True for code that needs something with a new name.</summary>
    public bool IsIn(string? code) => code is not null && _names?.IsMatch(code) == true;

    /// <summary>What a text uses of the new commands and options of <c>cui</c>: "cui banner --move", when one line has both.</summary>
    public IEnumerable<string> CommandsIn(string text)
    {
        string[] lines = text.Split('\n');
        return Commands
            .Where(one => _ids.Contains(one.With) && lines.Any(line => line.Contains(one.Command, StringComparison.Ordinal) && line.Contains(one.Option, StringComparison.Ordinal)))
            .Select(one => $"{one.Command} {one.Option}".TrimEnd());
    }

    /// <summary>How code looks that uses something new. A name that something else has already is no sign, so only a new name is found.</summary>
    private IEnumerable<string> WaysToWrite()
    {
        if (_ids.Count == 0) yield break;
        ILookup<bool, Option> options = Library.Types.SelectMany(type => type.Make.Concat(type.Options)).ToLookup(Has);
        HashSet<string> known = [.. options[false].Select(BeginningOf)];
        foreach (Option option in options[true])
        {
            string name = BeginningOf(option);
            if (known.Contains(name)) continue;
            string end = option.Text.AsSpan(name.Length) is ['(' or '<', ..] ? "[(<]" : @"\b(?![(<])";
            // ".OnClick(" of an object, "BannerStyles.Thin" of a class, and "ShadowRight =" in a look. A class has its own names, so what
            // stands behind "TimePickerStyles" is not the ".Wheel(" of an object.
            yield return name.StartsWith('.') ? $@"(?<!\b[A-Z]\w*){Regex.Escape(name)}{end}" : name.Contains('.') ? $@"\b{Regex.Escape(name)}{end}" : $@"\b{name} =";
        }

        foreach (LibraryType type in Library.Types.Where(Has)) yield return $@"\b{type.Name}\b";
    }

    /// <summary>".OnClick" for ".OnClick(Action action)".</summary>
    private static string BeginningOf(Option option) => option.Text.Split('(', '<', ' ')[0];
}
