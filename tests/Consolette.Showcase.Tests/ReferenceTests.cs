using System.Xml.Linq;
using Consolette.Showcase.Catalog;
using Consolette.Showcase.Catalog.Reference;
using Consolette.Showcase.Catalog.Site;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>
/// The lists with all options are read from the library, so nothing can be missing in them. These tests watch what a person writes: on
/// which page a class is described, and how the code looks.
/// </summary>
public sealed class ReferenceTests
{
    /// <summary>Something new in the library makes this test fail. Then say in OptionPlaces.cs on which page it is described.</summary>
    [Fact]
    public void Everything_public_is_described_on_exactly_one_page()
    {
        Assert.Empty(OptionPlaces.Unknown);
        Assert.Empty(OptionPlaces.All.Except([.. Catalog.Catalog.Entries.Select(entry => entry.Name), OptionPlaces.EveryQuestion, OptionPlaces.EveryComponent]));

        ILookup<Type, string> pages = OptionPlaces.All.SelectMany(page => OptionPlaces.TypesOf(page).Select(type => (type.Type, page))).ToLookup(pair => pair.Type, pair => pair.page);
        Assert.Empty(Library.Types.Where(type => type.Type != typeof(UI) && !OptionPlaces.IsBase(type.Name) && !pages[type.Type].Any()).Select(type => $"{type.FullName} has no page"));
        Assert.Empty(pages.Where(places => places.Count() > 1).Select(places => $"{places.Key.Name} has several pages: {string.Join(", ", places)}"));

        ILookup<string, string> calls = OptionPlaces.All.SelectMany(page => OptionPlaces.CallsOf(page).Select(call => (call.Id, page))).ToLookup(pair => pair.Id, pair => pair.page);
        Assert.Empty(Library.Find(typeof(UI))!.Options.Where(call => calls[call.Id].Count() != 1).Select(call => $"{call.Text} is on these pages: {string.Join(", ", calls[call.Id])}"));
    }

    /// <summary>The words are the comments of the library, the same that an editor shows.</summary>
    [Fact]
    public void Every_option_says_what_it_does() =>
        Assert.Empty(from page in OptionPlaces.All from list in OptionLists.Of(page) from option in list.Options where option.About.Length == 0 select $"{page}, {list.Title}: {option.Text}");

    [Fact]
    public void A_page_has_all_options_of_its_component() => Assert.Equal("""
        Class Quote: Words of somebody else, with the name of the author: `new Quote("Less is more.", "Mies van der Rohe")`.
          new Quote(UiComponent text, StyledLine? author = null): A component as a quote, with the person who said it.
          .Author(StyledLine author): Sets who said it.
          .Source(StyledLine source): Sets where it is from, for example a book. It stands behind the author.
          .Style(QuoteStyle style): Applies a preset from `QuoteStyles`.
          .Title(StyledLine? title): Sets the title. In `$"…"` tags and formats work.
          .Width(int columns): Sets the largest width. Without it the component uses what it needs, at most the window.
        Look QuoteStyle: The look of a `Quote`. Make your own with a `with` expression.
          Shape = QuoteShape.Bar: How the quote is arranged.
          Bar = "▌ ": The text before every row, for the shape with a bar.
          Dash = "— ": The text before the author.
          Frame = null  // PaneStyle?: The frame, for the shape with a frame.
          Ascii = false: Only ASCII characters.
        Values QuoteShape: How a `Quote` is arranged.
          QuoteShape.Bar: A bar at the left.
          QuoteShape.Marks: Quotation marks around the words.
          QuoteShape.BigMarks: Big quotation marks at the left.
          QuoteShape.Frame: A frame with the author in its lower line.
          QuoteShape.Centered: In the middle of the window.
          QuoteShape.Lines: A line above and below.
        """.ReplaceLineEndings("\n"), Written("Quote"));

    /// <summary>The types are no part of the compiled code: question marks, the names in a tuple, and the words of C# for its own types.</summary>
    [Theory]
    [InlineData("Table", ".Border", null)]
    [InlineData("Table", "UI.Table", "UI.Table<T>(IEnumerable<T> items)")]
    [InlineData("Table", "UI.Table", "UI.Table(IEnumerable<string> headers, IEnumerable<object?[]> rows, TableStyle? style = null)")]
    [InlineData("Table", ".Column", ".Column(StyledLine header, Func<T, StyledLine?> text, Action<TableColumn<T>> configure)")]
    [InlineData("Confirm", ".Timeout", null)]
    [InlineData("Slider", "UI.SlideRange", "UI.SlideRange<T>(StyledLine question, T smallest, T largest, T? step = null, StyledLine? unit = null, CancellationToken cancellationToken = default) → (T From, T To)")]
    [InlineData("Slider", ".Zones", ".Zones(params (T From, Tone Tone)[] zones)")]
    [InlineData("Heatmap", "Heatmap.From", "Heatmap.From(double[,] values) → Heatmap")]
    [InlineData("Themes", "UI.Theme", "UI.Theme → UiTheme { get; set; }")]
    [InlineData("Themes", "UiColor.Orange", "UiColor.Orange → UiColor")]
    public void The_code_looks_as_in_an_editor(string page, string name, string? code)
    {
        string[] found = [.. OptionLists.Of(page).Where(list => list.Kind != ListKind.Everywhere).SelectMany(list => list.Options).Select(option => option.Text).Where(text => text.Split('(', '<', ' ')[0] == name)];
        if (code is null) Assert.Empty(found);
        else Assert.Contains(code, found);
    }

    /// <summary>With one question on a page nobody has to know what "TResult" is.</summary>
    [Fact]
    public void What_every_question_has_is_written_with_the_types_of_this_one()
    {
        static IEnumerable<string> Common(string page) => OptionLists.Of(page).Where(list => list.Title == "Every question has these too").SelectMany(list => list.Options).Select(option => option.Text);

        Assert.Contains(".Default(bool value)", Common("Confirm"));
        Assert.Contains(".TryAsk(out bool answer, CancellationToken cancellationToken = default) → bool", Common("Confirm"));
        Assert.Contains(".Default(string value)", Common("PasswordBox"));
        Assert.Contains(".Default(TResult value)", Common("Slider")); // four classes with other answers
        Assert.Empty(Common("Table"));
        Assert.Contains(OptionLists.Of("Table"), list => list.Title == "Everything that can be shown has these too");
    }

    /// <summary>A base is a detail of the library: what it has stands with the classes that people write.</summary>
    [Fact]
    public void Nobody_reads_the_name_of_a_base()
    {
        string[] bases = [.. Library.Types.Where(type => OptionPlaces.IsBase(type.Name)).Select(type => type.Name).Distinct()];
        Assert.Contains("UiBlock", bases);
        foreach (string page in OptionPlaces.All)
            foreach (OptionList list in OptionLists.Of(page))
                foreach (string text in list.Options.Select(option => option.About).Append(list.About).Append(list.Title))
                    Assert.DoesNotContain(bases, name => text.Contains($"`{name}.", StringComparison.Ordinal) || text.Contains($"`{name}`", StringComparison.Ordinal));
        Assert.Contains(OptionLists.Of("Select").First(list => list.Name == "Select").Options, option => option.Text == ".MaxRows(int rows)");
    }

    [Fact]
    public void What_two_classes_have_in_common_stands_there_once()
    {
        OptionList both = Assert.Single(OptionLists.Of("Charts"), list => list.Kind == ListKind.Together);
        Assert.Equal("`BarChart` and `ShareChart`", both.Title);
        Assert.Contains(both.Options, option => option.Name == "Width");
        Assert.DoesNotContain(OptionLists.Of("Charts").Where(list => list.Kind == ListKind.Class).SelectMany(list => list.Options), option => option.Name == "Width");

        // The first one has nothing of its own, so it takes them, and the others say where they are.
        Assert.Contains(OptionLists.Of("DatePicker").First(list => list.Title == "DatePicker").Options, option => option.Name == "Range");
        Assert.EndsWith("Everything of `DatePicker` works here too.", OptionLists.Of("DatePicker").First(list => list.Title == "DateTimePicker").About, StringComparison.Ordinal);

        // The same class with one, two … eight values.
        Assert.Equal(["UiCommand", "UiCommand<T1>"], OptionLists.Of("App").Where(list => list.Kind == ListKind.Class && list.Name == "UiCommand").Select(list => list.Title));
        Assert.Equal("UiCommand<T1>", OptionLists.Describes(typeof(UiCommand<,>))!.FullName);
    }

    [Fact]
    public void Every_type_leads_to_the_list_that_describes_it()
    {
        Dictionary<string, HashSet<LibraryType?>> lists = OptionPlaces.All.ToDictionary(page => page, page => OptionLists.Of(page).Select(list => list.Type).ToHashSet());
        foreach (LibraryType type in Library.Types.Where(type => type.Type != typeof(UI) && !OptionPlaces.IsBase(type.Name)))
        {
            LibraryType described = OptionLists.Describes(type.Type)!;
            Assert.True(lists[OptionPlaces.PageOf(described.Type)!].Contains(described), $"{type.FullName} is not in a list of its page");
        }

        Assert.Equal("TableStyle", OptionLists.Describes(typeof(TableStyles))!.Name);
    }

    [Fact]
    public void A_look_names_the_ready_made_ones()
    {
        OptionList look = OptionLists.Of("Table").Single(list => list.Kind == ListKind.Look);
        Assert.Equal("TableStyles", look.Names!.Name);
        Assert.Contains("Rounded", look.Names.Options.Select(option => option.Name));
        Assert.All(look.Options, option => Assert.Contains(" = ", option.Text));
    }

    /// <summary>An example is no sentence. It keeps its lines, and what stands behind it is a new paragraph.</summary>
    [Fact]
    public void An_example_in_a_comment_is_a_block_of_code()
    {
        Assert.Equal("""
            Shows how full something is: one value between a lowest and a highest one.

            ```csharp
            new Gauge("Disk", 72).Unit("%").Zones((70, Tone.Warning), (90, Tone.Error)).Style(GaugeStyles.Arc).Print();
            ```
            """.ReplaceLineEndings("\n"), Comments.Of(typeof(Gauge)));
        string skeleton = Comments.Of(typeof(UiPart));
        Assert.Contains("\n{\n    protected override UiComponent Build() => ", skeleton);
        Assert.Contains("\n}\n```\n\nIt can stand everywhere", skeleton);
        Assert.DoesNotContain('\n', Comments.Of(typeof(Quote)));
    }

    [Theory]
    [InlineData("new TimePicker(\"When?\").Style(TimePickerStyles.Wheel)", false)] // a look with the name of a new method
    [InlineData("keys.Wheel(3, 4)", true)]
    [InlineData("new Pane(\"Reload\").OnClick(Reload).Print()", true)]
    [InlineData("new Item(\"Mouse\", 25)", false)] // no code, only a word
    [InlineData("keys.Mouse()", true)]
    [InlineData("new Banner(\"Ready\").Style(BannerStyles.Thin with { ShadowRight = 2 })", true)]
    [InlineData("void Clicked(UiClick click)", true)]
    [InlineData("UI.Say(\"text\", UI.Theme.AccentStyle)", false)] // a new way to call something old is not found
    [InlineData(null, false)]
    public void Code_that_needs_the_next_version_is_found(string? code, bool isNew)
    {
        string file = Path.Combine(Path.GetTempPath(), $"consolette-older-{Guid.NewGuid():N}.xml");
        WriteOlder(file, "Consolette.UiClick", ".OnClick(", ".Mouse(", ".Wheel(System.Int32", "BannerStyle.ShadowRight", "UI.Say(Consolette.StyledLine,Consolette.UiStyle)");
        try
        {
            Assert.Equal(isNew, new Unreleased(file).IsIn(code));
            Assert.False(new Unreleased(null).IsIn(code));
            Assert.True(new Unreleased(file).Any);
            Assert.False(new Unreleased(null).Any);
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>The code of these examples and programs has only names that are not new. What came in the same version says that they are.</summary>
    [Fact]
    public void An_example_can_be_new_without_a_new_name()
    {
        foreach ((string page, string name, string with) in Unreleased.OldNames.Where(old => old.Page != Unreleased.Tasks))
        {
            ProgramToCopy? program = page == Unreleased.Programs ? ProgramToCopy.All().Single(program => program.Name == name) : null;
            Catalog.Example? example = program is null ? Catalog.Catalog.Entries.Single(entry => entry.Name == page).Examples.Single(example => example.Name == name) : null;
            string file = Path.Combine(Path.GetTempPath(), $"consolette-older-{Guid.NewGuid():N}.xml");
            WriteOlder(file, with);
            try
            {
                var unreleased = new Unreleased(file);
                Assert.True(program is null ? unreleased.IsIn(example!) : unreleased.IsIn(program));
                Assert.False(unreleased.IsIn(program?.Code.Code ?? example!.Code)); // it would not need to be in this table
                Assert.False(program is null ? unreleased.IsIn(example! with { Name = "Another one" }) : unreleased.IsIn(program with { Name = "another" }));
                Assert.False(program is null ? unreleased.IsIn(example! with { Component = "Rule" }) : unreleased.IsIn(program.Code.Code));
                Assert.False(program is null ? new Unreleased(null).IsIn(example!) : new Unreleased(null).IsIn(program));
            }
            finally
            {
                File.Delete(file);
            }
        }
    }

    /// <summary>The same for the page with one line of code for every task. A task with another name in docs/FEATURES.md loses its mark, so this looks for it.</summary>
    [Fact]
    public void A_task_can_be_new_without_a_new_name()
    {
        List<(string Task, string Code)> tasks = [.. SiteWriter.TasksIn(SiteGenerator.ReadEmbedded("page:FEATURES.md"))];
        Assert.True(tasks.Count > 250, $"{tasks.Count} tasks");
        foreach ((string _, string name, string with) in Unreleased.OldNames.Where(old => old.Page == Unreleased.Tasks))
        {
            string code = tasks.Single(row => row.Task == name).Code, file = Path.Combine(Path.GetTempPath(), $"consolette-older-{Guid.NewGuid():N}.xml");
            WriteOlder(file, with);
            try
            {
                var unreleased = new Unreleased(file);
                Assert.True(unreleased.IsTask(name, code), name);
                Assert.False(unreleased.IsIn(code), name); // it would not need to be in this table
                Assert.False(unreleased.IsTask("Another task", code), name);
                Assert.False(new Unreleased(null).IsTask(name, code), name);
            }
            finally
            {
                File.Delete(file);
            }
        }
    }

    [Theory]
    [InlineData("Recipes")]
    [InlineData("Nothing")]
    public void A_page_about_something_else_has_no_options(string page) => Assert.Empty(OptionLists.Of(page));

    private static string Written(string page) => string.Join('\n', OptionLists.Of(page).Where(list => list.Kind != ListKind.Everywhere)
        .SelectMany(list => list.Options.Select(option => $"  {option.Text}: {option.About}").Prepend($"{list.Kind} {list.Title}: {list.About}")));

    /// <summary>The comments of a version that does not have some things yet.</summary>
    internal static void WriteOlder(string file, params string[] missing)
    {
        XDocument comments = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Consolette.xml"));
        List<XElement> gone = [.. comments.Descendants("member").Where(member => missing.Any(name => ((string)member.Attribute("name")!).Contains(name, StringComparison.Ordinal)))];
        Assert.All(missing, name => Assert.Contains(gone, member => ((string)member.Attribute("name")!).Contains(name, StringComparison.Ordinal)));
        gone.ForEach(member => member.Remove());
        comments.Save(file);
    }
}
