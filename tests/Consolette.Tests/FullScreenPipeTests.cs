using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>A window that goes into a pipe: what is in it, without anything that is only for somebody with a keyboard.</summary>
public sealed class FullScreenPipeTests
{
    private static readonly (int Id, string City)[] Orders = [.. Enumerable.Range(1, 30).Select(i => (i, i % 2 == 0 ? "Leeds" : "Bury"))];

    private static DataGrid<(int Id, string City)> Grid(int rows = 30) => new DataGrid<(int Id, string City)>("Orders", Orders.Take(rows)).Column("Id", x => x.Id).Column("City", x => x.City);

    private static string Piped(UiComponent content, Action<ScreenKeys>? keys = null) => UI.Capture(() => { UI.FullScreen(content, keys); });

    [Fact]
    public void A_table_is_printed_as_browse_prints_it()
    {
        string table = UI.Capture(() => Grid().Browse());
        Assert.Contains("30  Leeds", table);
        Assert.Equal(table, Piped(Grid()));
        Assert.Equal(table, Piped(Grid(), keys => keys.On("r", "reload", () => { })));
        Assert.Equal(table + new string('─', 80) + "\nbelow\n", Piped(new Split("grid", "foot").Show("grid", Grid()).Area("foot", a => a.Size(1).Show("below"))));
        Assert.Equal("""
            ╭───────────╮
            │ Orders    │
            │           │
            │ Id  City  │
            │ ───────── │
            │  1  Bury  │
            │  2  Leeds │
            ╰───────────╯

            """, Piped(new Pane(Grid(2))));
    }

    [Fact]
    public void A_table_with_several_choices_and_a_filter_is_a_table_too() =>
        Assert.Equal(UI.Capture(() => Grid().Filter("lee").Browse()), Piped(new MultiDataGrid<(int Id, string City)>("Orders", Orders).Column("Id", x => x.Id).Column("City", x => x.City).Filter("lee")));

    [Fact]
    public void In_an_area_with_a_size_the_table_says_what_is_missing()
    {
        string text = Piped(new Split("grid", "foot").Area("grid", a => a.Size(7).Show(Grid())).Area("foot", a => a.Size(1).Show("below")));
        Assert.Contains("… 28 more rows", text);
        Assert.DoesNotContain("Enter", text);
    }

    [Fact]
    public void A_long_text_is_whole()
    {
        string[] lines = [.. Enumerable.Range(1, 30).Select(i => $"line {i}")];
        Assert.Equal(lines, Piped(UI.Line(string.Join('\n', lines)).Scroll()).TrimEnd().Split('\n'));
        Assert.Equal(["head", new string('─', 80), .. lines], Piped(new Split("head", "text").Area("head", a => a.Size(1).Show("head")).Show("text", UI.Line(string.Join('\n', lines)).Scroll())).TrimEnd().Split('\n'));
    }

    [Fact]
    public void In_a_window_whose_letters_are_keys_a_slash_filters_every_list()
    {
        Recording? seen = null;
        var list = new Select<string>("City").Items(["Bury", "Leeds"]).ShowKeys(false);
        UI.Test(() => UI.FullScreen(list, keys => keys.On("r", "reload", () => { })), keys => keys.Look(picture => seen = picture).Type("q"), 60, 12);
        Assert.DoesNotContain("type to filter", seen!.ToString());
        Assert.Contains("/ to filter", seen.ToString());
    }

    [Fact]
    public void A_list_is_its_question_and_all_items()
    {
        Assert.Equal("""
            Pages
              Start   the first one
              Prices

            """, Piped(new Select<string>("Pages").Items(["Start", "Prices"]).Describe(page => page == "Start" ? "the first one" : "")));
        string[] rows = Piped(new Select<int>("Numbers").Items(Enumerable.Range(1, 30))).TrimEnd().Split('\n');
        Assert.Equal(["Numbers", .. Enumerable.Range(1, 30).Select(i => $"  {i}")], rows);
        Assert.Equal("Several\n  □ a\n  □ b\n", Piped(new MultiSelect<string>("Several").Items(["a", "b"])));
    }

    public static TheoryData<string> Kinds => FullScreenPartsTests.Kinds;

    [Theory]
    [MemberData(nameof(Kinds))]
    public void No_question_names_keys(string kind)
    {
        string text = Piped(FullScreenPartsTests.QuestionOf(kind));
        Assert.DoesNotMatch("Enter|Esc|Space|↑↓|←→|type to", text);
        if (kind != "file") Assert.DoesNotMatch("❯|┃", text); // a folder shows its first page
        Assert.NotEqual(string.Empty, text.Trim());
    }

    [Fact]
    public void Plain_mode_prints_the_same_as_browse()
    {
        bool before = UI.Plain;
        UI.Plain = true;
        try
        {
            Assert.Equal(UI.Capture(() => Grid().Browse()), Piped(Grid()));
        }
        finally
        {
            UI.Plain = before;
        }
    }

    [Fact]
    public void Printed_without_a_window_a_question_is_still_a_picture_with_its_keys()
    {
        Assert.Contains("Enter choose", UI.Capture(() => new Select<string>("Pages").Items(["a", "b"]).Print()));
        Assert.Contains("Enter take", UI.Capture(() => Grid().Print()));
    }
}
