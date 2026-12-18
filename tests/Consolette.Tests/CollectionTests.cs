using Xunit;

namespace Consolette.Tests;

/// <summary>Components that are made from a list, and small things about their layout.</summary>
public class CollectionTests
{
    private sealed record Folder(string Name, List<Folder> Below)
    {
        public override string ToString() => Name;
    }

    private static readonly List<string> Names = ["alpha", "beta", "gamma-long", "delta", "epsilon", "zeta", "eta"];

    [Fact]
    public void As_many_even_columns_as_fit()
    {
        Shown.Is("""
            alpha  gamma-long  epsilon  eta
            beta   delta       zeta
            """, new Columns(Names).Auto(), 40);
        Shown.Is("""
            alpha       epsilon
            beta        zeta
            gamma-long  eta
            delta
            """, new Columns(Names).Auto(), 20);
        Assert.Equal(string.Join('\n', Names), new Columns(Names).Auto().ToText(10));
        Assert.Equal(string.Empty, new Columns(new List<string>()).Auto().ToText());
    }

    [Fact]
    public void Even_columns_do_not_break_words() =>
        Assert.Equal(["Kubernetes", "Continuous", "Integration", "Deploy"], new Columns("Kubernetes", "Continuous", "Integration", "Deploy")
            .Style(ColumnsStyles.Equal).ToText(20).Split((char[])[' ', '\n'], StringSplitOptions.RemoveEmptyEntries));

    [Fact]
    public void Lists_are_taken_as_they_are()
    {
        Assert.Equal("alpha\nbeta", new Stack(Names.Take(2)).ToText());
        Assert.Equal(new Steps("a", "b").ToText(), new Steps(new List<string> { "a", "b" }).ToText());
        Assert.Equal("t\n├─ alpha\n╰─ beta", new Tree("t").Leaf(Names.Take(2)).ToText());
        Assert.Equal("1\n2", new Stack(Enumerable.Range(1, 2).Select(i => UI.Line().Accent(UI.Text(i)))).ToText());
    }

    [Fact]
    public void Charts_of_a_dictionary()
    {
        var people = new Dictionary<string, int> { ["UK"] = 3, ["DE"] = 12 };
        Shown.Is("""
            DE ██████████████ 12
            UK ███▌ 3
            """, BarChart.From(people).Sorted(), 20);
        Assert.Contains("DE", ColumnChart.From(people).ToText(), StringComparison.Ordinal);
        ShareChart shares = ShareChart.From(people).Set("UK", 36).Sorted().Unit(" GB");
        Assert.StartsWith("UK ", shares.ToText(), StringComparison.Ordinal);
        Assert.Contains("36 GB (75.0%)", shares.ToText(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_column_chart_of_zeros_shows_the_names() =>
        Shown.Is("""
             0   0
            ───────
             a   b
            """, new ColumnChart().Add("a", 0).Add("b", 0));

    [Fact]
    public void A_tree_that_goes_in_a_circle_ends()
    {
        var a = new Folder("a", []);
        a.Below.Add(new Folder("b", [a]));
        a.Below.Add(new Folder("c", []));
        Shown.Is("""
            a
            ├─ b
            │  ╰─ ↺ a
            ╰─ c
            """, Tree.From(a, f => f.Name, f => f.Below));
        int number = 0;
        Assert.EndsWith("… more levels", Tree.From(0, _ => "level", _ => [++number]).ToText(900), StringComparison.Ordinal);
    }

    [Fact]
    public void A_value_of_a_list_can_be_any_component()
    {
        KeyValueList list = new KeyValueList().Add("State", new Badge("ok", Tone.Success)).Add("Load", new ProgressBar("", 40)).Add("Text", UI.Markup("runs in <b>London</>"));
        Shown.Is("""
            State ···  ok
            Load ···· ██████░░░░░░░░░░░  40%
            Text ···· runs in London
            """, list, 32);
        Shown.Is("""
            State
               ok
            Load
              █░░░  40%
            Text
              runs in
              London
            """, list, 11);
    }

    [Fact]
    public void In_the_middle_of_a_pane()
    {
        Shown.Is("""
            ╭────────────────╮
            │ first row long │
            │     short      │
            ╰────────────────╯
            """, new Pane(UI.Line("first row long\nshort").Center()), 18);
        Shown.Is("""
            Title
            x
            """, new Pane("x").Title("Title").Border(false));
    }

    [Fact]
    public void This_month_with_today()
    {
        DateTime before = DateTime.Now;
        string text = new Calendar().ToText();
        Assert.True(text == new Calendar(before).ToText() || text == new Calendar(DateTime.Now).ToText());
    }

    [Fact]
    public void A_long_name_never_touches_its_value()
    {
        string text = UI.Capture(() => UI.Dump(new { TheLongestNameThatSomebodyEverGave = 1, a = 2 }));
        Assert.Contains("EverGave  1", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_component_in_a_text_is_its_text() => Assert.Equal("Now: 1  2", $"Now: {new Table().Row(1, 2)}");
}
