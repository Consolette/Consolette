using System.Text;
using Consolette.Showcase.Catalog.Reference;
using Consolette.Showcase.Catalog.Site;

namespace Consolette.Showcase.Catalog;

// Every page once more as Markdown, for programs that read: an AI that writes code with the library needs no pictures, no menu and no
// script. "llms.txt" is the list of these pages, see https://llmstxt.org, and "llms-full.txt" has all of them in one file.
internal sealed partial class SiteWriter
{
    private const string PlainList = "llms.txt", PlainAll = "llms-full.txt", Start = "Start";

    /// <summary>The columns of a picture that is written with letters.</summary>
    private const int PlainColumns = 64;

    private readonly List<PlainPage> _plain = [];

    /// <summary>A page as Markdown.</summary>
    /// <param name="Group">The part of the list in which it stands.</param>
    /// <param name="Title">Its name.</param>
    /// <param name="File">The file, for example "table.md".</param>
    /// <param name="About">One sentence.</param>
    /// <param name="Text">Everything below the title and the sentence.</param>
    private sealed record PlainPage(string Group, string Title, string File, string About, string Text)
    {
        public string Whole => $"# {Title}\n\n> {About}\n\n{Text.Trim()}\n";
    }

    /// <summary>"table.md" for "table.html".</summary>
    private static string PlainOf(string file) => Path.ChangeExtension(file, ".md");

    private static string PlainLink(string file) => $"<link rel=\"alternate\" type=\"text/markdown\" href=\"{PlainOf(file)}\">\n";

    // ------------------------------------------------------------------ one component

    private void PlainTopic(Topic topic)
    {
        var text = new StringBuilder();
        List<Example> looks = [.. topic.Examples.Where(e => LookOf(e) is not null)], examples = [.. topic.Examples.Except(looks)];
        IReadOnlyList<OptionList> lists = OptionLists.Of(topic.Name);
        if (examples.Count > 0) text.Append("## Examples\n\n");
        foreach (Example example in examples)
        {
            text.Append($"### {example.Name}{SoonText(_new.IsIn(example))}\n\n");
            if (!string.IsNullOrWhiteSpace(example.Description)) text.Append($"{example.Description}\n\n");
            if (!string.IsNullOrWhiteSpace(example.Code)) text.Append($"```csharp\n{example.Code.Trim('\n')}\n```\n\n");
            if (PictureOf(example) is { Length: > 0 } picture) text.Append($"```text\n{picture}\n```\n\n");
        }

        if (looks.Count > 0)
            text.Append($"## Looks\n\nTake one with `.Style(...)`: {string.Join(", ", looks.Select(look => $"`{look.Description}`{SoonText(_new.IsIn(look))}"))}.\n\n");
        if (examples.Any(e => SampleName().IsMatch(e.Code ?? "")))
            text.Append($"## The data of the examples\n\n```csharp\n{SampleCode()}\n```\n\n");
        text.Append(PlainNames(topic.Name)).Append(PlainOptions(lists, looks.Count > 0));
        List<(Topic Topic, string When)> similar = SimilarTo(topic);
        if (similar.Count > 0) text.Append("## Similar components\n\n").AppendJoin("", similar.Select(s => $"- [{s.Topic.Name}]({PlainOf(s.Topic.File)}): {s.When}\n"));
        _plain.Add(new PlainPage(topic.Group, topic.Name, PlainOf(topic.File), topic.Blurb.Length > 0 ? topic.Blurb : $"Examples of {topic.Name}.", text.ToString()));
    }

    /// <summary>What the example shows, with letters. Empty for a photo or a drawing, because its letters are only colored dots.</summary>
    private static string PictureOf(Example example)
    {
        if (example.IsDrawing) return "";
        UiTheme theme = example.Theme ?? ThemeNames.All[0].Theme;
        IReadOnlyList<Step> film = example.Film(theme); // the first picture of a film is often empty, the one in the middle shows more
        using IDisposable scope = ThemeManager.Use(theme);
        return string.Join('\n', film[film.Count / 2].Picture.ToText(PlainColumns).ReplaceLineEndings("\n").Split('\n').Select(line => line.TrimEnd())).Trim('\n');
    }

    /// <param name="lists">The options of a page.</param>
    /// <param name="hasLooks">The names of the ready-made looks stand on the page already.</param>
    private string PlainOptions(IReadOnlyList<OptionList> lists, bool hasLooks)
    {
        if (lists.Count == 0) return "";
        var text = new StringBuilder($"## All options\n\nBehind `→` stands what comes back. A value behind `=` counts when you write nothing.{SoonNote(lists)}\n\n");
        foreach (OptionList list in lists)
        {
            if (list.Kind == ListKind.Everywhere)
            {
                text.Append($"### {list.Title}\n\nSee [the reference]({PlainOf(ReferenceFile)}): {string.Join(", ", list.Options.GroupBy(option => option.Name).Select(same => $"`{same.Key}`{SoonText(same.All(_new.Has))}"))}.\n\n");
                continue;
            }

            text.Append($"### {list.Title}{SoonText(_new.Has(list.Type))}\n\n");
            if (list.About.Length > 0) text.Append($"{list.About}\n\n");
            if (list.Names is { } names && !hasLooks) text.Append($"Ready-made: {string.Join(", ", names.Options.Select(option => $"`{names.Name}.{option.Name}`{SoonText(_new.Has(option))}"))}.\n\n");
            foreach (Option option in list.Options) text.Append($"- `{option.Text}`{SoonText(IsNew(list, option))}{(option.About.Length > 0 ? ": " + InItem(option.About) : "")}\n");
            text.Append('\n');
        }

        return text.ToString();
    }

    /// <summary>An example in a list belongs to its item when its lines stand below the text of the item.</summary>
    private static string InItem(string text) => string.Join('\n', text.Split('\n').Select((line, i) => i == 0 || line.Length == 0 ? line : "  " + line));

    // ------------------------------------------------------------------ the list of all pages

    /// <summary>What somebody has to know who writes code with the library and has never seen it.</summary>
    private const string PlainRules = """
        Add it with `dotnet add package Consolette` (.NET 10). A whole program:

        ```csharp
        using Consolette;

        var people = new[] { new { Name = "Ann", City = "London", Score = 95 }, new { Name = "Marty", City = "Durham", Score = 87 } };

        // One line of code for the usual things.
        UI.Table(people);
        UI.Ok("Saved");

        // More control: make the component, set options, end with Print().
        new Table("Name", "Score").Row("Ann", 95).Row("Marty", 87).Title("Results").Style(TableStyles.Rounded).Print();

        // Every component can stand inside every other one, and a text can stand wherever a component is expected.
        new Columns(new Pane("2 people").Title("Summary"), new BarChart().Add("Ann", 95).Add("Marty", 87)).Print();

        // Texts know tags and formats. A value between { } is never read as a tag, and </> closes the last one.
        UI.Say($"<b>{people[0].Name}</b> has <orange>{4_404_019:bytes}</>");
        ```

        Questions:

        ```csharp
        // One line of code again. The answer has the type of what you ask for.
        string name = UI.Ask("Your name?");
        bool isSure = UI.Confirm("Delete the file?");

        // More control: make the question, set options, end with Ask().
        string city = new Select<string>("Which city?").Items("London", "Leeds").Ask();
        ```

        - No width is needed. A component takes the width of the window and becomes simpler in a narrow one.
        - Colors come from the theme: `UI.Theme = UiThemes.Nord;`.
        - When the output goes into a file or a pipe, only the text is written, without colors.
        - Every page below has examples that are compiled and run, and a list with all options that exist. What is not in a list does not exist.
        """;

    /// <summary>The rules, and what the mark means when an option has one.</summary>
    private string Rules => PlainRules + (_new.Any ? $"\n- {SoonMeans}" : "");

    private void PlainPages()
    {
        foreach (PlainPage page in _plain) Save(page.File, page.Whole);
        var list = new StringBuilder($"# {Title}\n\n> {About}\n\n{Rules}\n");
        foreach (var group in _plain.GroupBy(page => page.Group))
            list.Append($"\n## {group.Key}\n\n").AppendJoin("", group.Select(page => $"- [{page.Title}]({Whole(page.File)}): {page.About}\n"));
        list.Append($"\n## Optional\n\n- [Everything in one file]({Whole(PlainAll)}): all pages above, {_plain.Sum(page => page.Whole.Length) / 1000} kB\n- [The source]({Repository})\n");
        Save(PlainList, list.ToString());
        Save(PlainAll, $"# {Title}\n\n> {About}\n\n{Rules}\n\n" + string.Join("\n---\n\n", _plain.Select(page => page.Whole)));

        string Whole(string file) => _baseUrl is null ? file : new Uri(_baseUrl, file).AbsoluteUri;
    }

    /// <summary>What the library is, in one sentence.</summary>
    private const string About = "A .NET library for console programs: tables, charts, progress, questions, full screens and more, without other packages. It works with trimming and Native AOT.";
}
