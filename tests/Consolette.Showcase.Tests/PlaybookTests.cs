using Consolette.Playground;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>Everything that can be tried out. tests/docs/check_play.py compiles the code of it and compares the pictures.</summary>
public class PlaybookTests
{
    private static readonly int[] Widths = [1, 2, 7, 12, 20, 33, 40, 57, 80, 120, 200];

    public static TheoryData<string> Components => new(Playbook.Components);

    [Fact]
    public void Every_component_of_the_catalog_can_be_tried_out() =>
        Assert.Equal(Catalog.Catalog.Entries.Select(entry => entry.Name), Playbook.Components);

    [Theory]
    [MemberData(nameof(Components))]
    public void It_begins_as_the_component_looks_without_any_call(string component)
    {
        // A knob does nothing at its start. So setting what is there anyway must not change the picture.
        Play play = Playbook.Find(component)!;
        var k = new Knobs(play.Knobs);
        Assert.Equal(play.Build(k, all: false)?.ToHtml(80), play.Build(k, all: true)?.ToHtml(80));
    }

    [Theory]
    [MemberData(nameof(Components))]
    public void Every_choice_and_every_value_draws_at_every_width(string component)
    {
        TextWriter output = Console.Out, errors = Console.Error;
        using var written = new StringWriter();
        Console.SetOut(written);
        Console.SetError(written);
        try
        {
            DrawAll(Playbook.Open(component));
        }
        finally
        {
            Console.SetOut(output);
            Console.SetError(errors);
        }

        Assert.Empty(written.ToString()); // the console belongs to the program around it
    }

    private static void DrawAll(PlaySession play)
    {
        foreach (Knob knob in play.Knobs)
        {
            string[] values = knob.Kind switch
            {
                KnobKind.Toggle => ["on", "off"],
                KnobKind.Number => [Number(knob.Smallest), Number(knob.Largest)],
                KnobKind.Text => ["", "one\ntwo \"three\" [bold]", new string('x', 300)],
                _ => [.. knob.Choices],
            };
            foreach (string value in values)
            {
                play.Set(knob.Name, value);
                foreach (int width in values.Length > 5 ? [12, 80] : Widths) Assert.NotEmpty(play.Html(width, 12));
                Assert.True(play.Problem is null || value.Length == 300 || value.Contains('\n') || value.Length == 0, $"{knob.Name} = {value}: {play.Problem}");
            }

            play.Reset();
        }
    }

    [Theory]
    [MemberData(nameof(Components))]
    public void A_value_of_the_start_does_not_stand_in_the_code(string component)
    {
        PlaySession play = Playbook.Open(component);
        string start = play.Code;
        foreach (Knob knob in play.Knobs)
        {
            play.Move(knob.Name, 1);
            if (knob.Kind == KnobKind.Text) play.Set(knob.Name, "changed");
            if (play[knob.Name] != knob.Start) Assert.NotEqual(start, play.Code);
            play.Set(knob.Name, knob.Start);
            Assert.Equal(start, play.Code);
        }

        Assert.DoesNotContain("k.", start.Replace("Task.", "").Replace("Mark.", ""));
    }

    [Theory]
    [InlineData("Table", "Title")]
    [InlineData("DataGrid", "Question")]
    [InlineData("Progress", "Name")]
    [InlineData("DiffView", "Title")]
    public void A_text_of_the_user_stands_in_the_code_as_it_was_typed(string component, string knob)
    {
        const string Tricky = "Item title k.Items x.Value k.Text() .B(1).C(2) time.Sleep(1) {name}";
        PlaySession play = Playbook.Open(component);
        play.Set(knob, Tricky);
        Assert.Contains($"\"{Tricky}\"", play.Code);
    }

    [Fact]
    public void Every_component_draws_in_every_theme()
    {
        foreach (string component in Playbook.Components)
        {
            var pictures = new HashSet<string>();
            PlaySession play = Playbook.Open(component);
            foreach ((string theme, _) in ThemeNames.All)
            {
                play.Theme = theme;
                pictures.Add(play.Html(60));
                Assert.Null(play.Problem);
            }

            Assert.True(pictures.Count > 1, component); // the theme reaches the picture
        }
    }

    [Fact]
    public void The_names_of_the_knobs_are_short_and_different()
    {
        foreach (string component in Playbook.Components)
        {
            string[] names = [.. Playbook.Open(component).Knobs.Select(knob => knob.Name)];
            Assert.Equal(names.Length, names.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(names, name => Assert.InRange(name.Length, 1, 16));
        }
    }

    [Theory]
    [InlineData("Spinner", "status")]
    [InlineData("Progress", "p")]
    [InlineData("TaskList", "tasks")]
    public void Own_icons_stand_in_the_code_one_after_the_other(string component, string name)
    {
        PlaySession play = Playbook.Open(component);
        play.Set("Icons", "Earth");
        play.Set("At the end", "Emoji");
        Assert.Contains($"{name}.Spinner(\"🌍\", \"🌎\", \"🌏\");", play.Code);
        Assert.Contains($"{name}.Signs(\"🎉\", \"🚧\", \"💥\");", play.Code);

        Assert.Contains("🌍 ", play.ToText());
        play.Pass(0.2);
        Assert.Contains("🌎 ", play.ToText());
        play.Pass(100);
        Assert.Contains("🎉 ", play.ToText());
        Assert.Null(play.Problem);
    }

    [Fact]
    public void Looks_have_the_names_of_the_library()
    {
        PlaySession play = Playbook.Open("Table");
        play.Set("Style", "roundedzebra"); // capital letters do not matter
        Assert.Equal("RoundedZebra", play["Style"]);
        Assert.Contains(".Style(TableStyles.RoundedZebra)", play.Code);
        Assert.Equal(TableStyles.All.Count, play.Knobs.First(knob => knob.Name == "Style").Choices.Count);
    }

    [Fact]
    public void The_code_is_short_and_reads_well()
    {
        PlaySession play = Playbook.Open("Rule");
        Assert.Equal("new Rule(\"Release 2.0\").Print();", play.Code);
        play.Set("Title", "Say \"hello\"");
        play.Set("Style", "Double");
        Assert.Equal("new Rule(\"Say \\\"hello\\\"\").Style(RuleStyles.Double).Print();", play.Code);
        play.Set("Width", "40");
        Assert.Equal("new Rule(\"Say \\\"hello\\\"\")\n    .Style(RuleStyles.Double)\n    .Width(40)\n    .Print();", play.Code);

        play = Playbook.Open("Sparkline");
        play.Set("Data", "Goes up");
        Assert.Equal("double[] values = [3, 4, 4, 6, 9, 8, 13, 17, 22, 21, 30, 38];\n\nnew Sparkline(values).Print();", play.Code);
        Assert.StartsWith("new Sparkline", play.Code[play.CodeStart..]);
    }

    private static string Number(int value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}
