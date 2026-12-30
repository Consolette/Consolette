using System.Diagnostics.Contracts;
using System.Globalization;
using System.Reflection;

namespace Consolette.Tests;

/// <summary>
/// Every place that shows a text takes a plain string as it is, and in $"…" the tags and the formats work. A value in {…} is never a tag.
/// </summary>
public sealed class TextPlacesTests
{
    private const string Name = "<i>";
    private const long Size = 1536;
    private const string Expected = "<i> 1.5 kB";

    private static readonly long Now = Size; // a value that the compiler does not know

    private static readonly (string Name, long Size)[] Files = [(Name, Size)];

    [Fact]
    public void A_styled_text_inside_another_one_keeps_its_colors()
    {
        StyledLine name = UI.Line($"<error>red</> and <b>{"<i>"}</>");
        StyledLine both = $"<success>All of {name} is</> there";
        Assert.Equal("All of red and <i> is there", both.PlainText);
        Assert.Equal(UI.Line().Success("All of ").Error("red").Success(" and ").Append(UI.Line().Styled(UI.Line().Bold("<i>"), Tone.Success)).Success(" is").Text(" there").ToAnsi(), both.ToAnsi());

        StyledLine sentence = new string('x', 100) + " " + new string('y', 100);
        Assert.Equal(sentence.PlainText + ".", UI.Line($"{sentence}.").PlainText); // it breaks where it is shown, not before
        Assert.Equal("[red ] [ red]", UI.Line($"[{UI.Line($"<b>red</>"),-4}] [{UI.Line($"<b>red</>"),4}]").PlainText);
        Assert.Equal("[]", UI.Line($"[{UI.Line()}]").PlainText);
    }

    [Fact]
    public void Formats_and_tags_work_in_every_component() => All(
        ("Line", () => UI.Line($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Line parts", () => UI.Line().Text($"<b>{Name}</> ").Muted($"{Now:bytes}").ToText()),
        ("Markup", () => UI.Markup($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Pane", () => new Pane($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Pane title", () => new Pane("x").Title($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Pane footer", () => new Pane("a longer text").Footer($"<b>{Name}</> {Now:bytes}").ToText()),
        ("InPane", () => UI.Line("x").InPane($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Stack", () => new Stack("a", $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Columns", () => new Columns("a", $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Grid", () => new Grid().Row("a", $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Table row", () => new Table("A", "B", "C").Row("a", 41.5, $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Table rows", () => new Table("A", "B").Rows([["a", 1], ["b", $"<b>{Name}</> {Now:bytes}"]]).ToText()),
        ("Table in one call", () => UI.Capture(() => UI.Table(["A", "B"], [["a", 1], ["b", $"<b>{Name}</> {Now:bytes}"]]))),
        ("Table header", () => new Table("A", $"<b>{Name}</> {Now:bytes}").Row("a", 1).ToText()),
        ("Table footer", () => new Table("A", "B").Row("a", 1).Footer(2, $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Table title", () => new Table("A long header").Row("a").Title($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Table section", () => new Table("A long header").Section($"<b>{Name}</> {Now:bytes}").Row("a").ToText()),
        ("Table set", () => new Table("A").Row("a").Set(0, 0, $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Table cell", () => new Table("A").Row(new TableCell($"<b>{Name}</> {Now:bytes}").Right()).ToText()),
        ("Table column", () => Table.From(Files).Column("File", f => $"<b>{f.Name}</> {f.Size:bytes}").ToText()),
        ("Grid column", () => new DataGrid<(string Name, long Size)>("Files", Files).Column("File", f => $"<b>{f.Name}</> {f.Size:bytes}").ToText()),
        ("Key and value", () => new KeyValueList().Add("Free", $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Key", () => new KeyValueList().Add($"<b>{Name}</> {Now:bytes}", 1).ToText()),
        ("Bullet list", () => new BulletList("a", $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Bullet list from", () => BulletList.From(Files, f => $"<b>{f.Name}</> {f.Size:bytes}").ToText()),
        ("Tree", () => new Tree("a").Leaf($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Callout", () => Callout.Info($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Callout title", () => Callout.Info("x").Title($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Badge", () => new Badge($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Stat card", () => new StatCard("Free", $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Status bar", () => new StatusBar($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Chips", () => new Chips("a", $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Steps", () => new Steps("a", $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Tabs", () => new TabBar("a", $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Timeline", () => new Timeline().Add("now", $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Timeline time", () => new Timeline().Add($"<b>{Name}</> {Now:bytes}", "x").ToText()),
        ("Section", () => new Section($"<b>{Name}</> {Now:bytes}", "x").ToText()),
        ("Rule", () => new Rule($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Keys", () => new KeyHelp(("F1", $"<b>{Name}</> {Now:bytes}")).ToText()),
        ("Chart", () => new BarChart().Add($"<b>{Name}</> {Now:bytes}", 3).ToText()),
        ("Log", () => new LogView().Add(LogKind.Info, $"<b>{Name}</> {Now:bytes}").ToText()));

    [Fact]
    public void Formats_and_tags_work_in_every_question() => All(
        ("Text", () => new TextBox($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Placeholder", () => new TextBox("Name").Placeholder($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Number", () => new NumberBox($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Confirm", () => new Confirm($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Select", () => new Select<string>($"<b>{Name}</> {Now:bytes}").Items(["a"]).ToText()),
        ("Items", () => new Select<(string Name, long Size)>("File").Items(Files, f => $"<b>{f.Name}</> {f.Size:bytes}").ToText()),
        ("Show", () => new Select<(string Name, long Size)>("File").Items(Files).Show(f => $"<b>{f.Name}</> {f.Size:bytes}").ToText()),
        ("Describe", () => new Select<(string Name, long Size)>("File").Items(Files, f => "x").Describe(f => $"<b>{f.Name}</> {f.Size:bytes}").ToText()),
        ("Disable", () => new Select<(string Name, long Size)>("File").Items([.. Files, ("ok", 1)], f => "x").Disable(f => $"<b>{Name}</> {Now:bytes}").ToText()),
        ("Table", () => new DataGrid<string>($"<b>{Name}</> {Now:bytes}", ["a"]).ToText()),
        ("Help", () => new TextBox("Name").Help($"<b>{Name}</> {Now:bytes}").ToText()));

    [Fact]
    public void Formats_and_tags_work_in_everything_that_writes_at_once() => All(
        ("Say", () => UI.Capture(() => UI.Say($"<b>{Name}</> {Now:bytes}"))),
        ("Say in a style", () => UI.Capture(() => UI.Say($"<b>{Name}</> {Now:bytes}", UiColor.Orange))),
        ("Write", () => UI.Capture(() => UI.Write($"<b>{Name}</> {Now:bytes}"))),
        ("Print", () => UI.Capture(() => UI.Print($"<b>{Name}</> {Now:bytes}"))),
        ("Ok", () => UI.Capture(() => UI.Ok($"<b>{Name}</> {Now:bytes}"))),
        ("Warn", () => UI.Capture(() => UI.Warn($"<b>{Name}</> {Now:bytes}"))),
        ("Error", () => UI.Capture(() => UI.Error($"<b>{Name}</> {Now:bytes}"))),
        ("Info", () => UI.Capture(() => UI.Info($"<b>{Name}</> {Now:bytes}"))),
        ("Muted", () => UI.Capture(() => UI.Muted($"<b>{Name}</> {Now:bytes}"))),
        ("Heading", () => UI.Capture(() => UI.Heading($"<b>{Name}</> {Now:bytes}"))),
        ("Rule", () => UI.Capture(() => UI.Rule($"<b>{Name}</> {Now:bytes}"))),
        ("List", () => UI.Capture(() => UI.List("a", $"<b>{Name}</> {Now:bytes}"))),
        ("List of items", () => UI.Capture(() => UI.List(Files, f => $"<b>{f.Name}</> {f.Size:bytes}"))),
        ("Status", () => UI.Capture(() => UI.Status($"<b>{Name}</> {Now:bytes}", _ => { }))),
        ("Progress", () => UI.Capture(() => UI.Progress(p => p.Add($"<b>{Name}</> {Now:bytes}", 1).Advance()))),
        ("Track", () => UI.Capture(() => { foreach (int _ in UI.Track($"<b>{Name}</> {Now:bytes}", [1, 2])) { } })),
        ("Toast", () => new Toast($"<b>{Name}</> {Now:bytes}").ToText()),
        ("Help of a command", () => UI.App("shop", $"<b>{Name}</> {Now:bytes}").Help().ToText()));

    [Fact]
    public void A_plain_string_is_shown_as_it_is()
    {
        const string text = "<b>x</>";
        foreach ((string place, string shown) in new[]
        {
            ("Say", UI.Capture(() => UI.Say(text))), ("Ok", UI.Capture(() => UI.Ok(text))), ("Write", UI.Capture(() => UI.Write(text))),
            ("List", UI.Capture(() => UI.List(text, text))), ("Pane", new Pane(text).Title(text).ToText()), ("Question", new Confirm(text).ToText()),
            ("Row", new Table(text).Row(text).ToText()), ("Toast", new Toast(text).ToText()), ("Callout", Callout.Tip(text).ToText()),
            ("Part", UI.Line().Muted(text).ToText()), ("Bullets", BulletList.From([text], x => x).ToText()),
        }) Assert.True(shown.Contains(text, StringComparison.Ordinal), $"{place}: {shown}");
    }

    [Fact]
    public void A_text_without_values_has_tags_too()
    {
        Assert.Equal("x\n", UI.Capture(() => UI.Say($"<b>x</>")));
        Assert.Equal("x", new TextBox($"<b>x</>").Name());
        Assert.Contains("x", new Pane($"<b>x</>").Title($"<i>t</>").ToText(), StringComparison.Ordinal);
        Assert.DoesNotContain("<", new Pane($"<b>x</>").Title($"<i>t</>").ToText(), StringComparison.Ordinal);
        Assert.Equal("yes", UI.Markup("<b>yes</>").PlainText);
    }

    [Fact]
    public void Numbers_and_dates_look_the_same_on_every_computer()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        var other = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        (other.NumberFormat.NumberDecimalSeparator, other.DateTimeFormat.ShortDatePattern) = (",", "dd.MM.yyyy");
        try
        {
            CultureInfo.CurrentCulture = other;
            const string expected = "1,234.5 on 2026-03-04";
            foreach (string shown in new[]
            {
                UI.Line($"{1234.5} on {new DateOnly(2026, 3, 4)}").ToText(), new Pane($"{1234.5} on {new DateOnly(2026, 3, 4)}").ToText(),
                new Confirm($"{1234.5} on {new DateOnly(2026, 3, 4)}").ToText(), new Table("A").Row($"{1234.5} on {new DateOnly(2026, 3, 4)}").ToText(),
            }) Assert.Contains(expected, shown, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Colors_of_the_text_arrive_in_the_component()
    {
        string color = UI.Line().Success("ok").ToAnsi().Split('m')[0].Split("38;")[1];
        foreach (UiComponent component in new UiComponent[]
        {
            new Pane($"<success>{Name}</>"), new Pane("x").Title($"<success>{Name}</>"), new Table("A").Row($"<success>{Name}</>"), new Stack($"<success>{Name}</>"),
            new KeyValueList().Add("a", $"<success>{Name}</>"), new BulletList($"<success>{Name}</>"), new Confirm($"<success>{Name}</>"),
            UI.Line().Muted($"a <success>{Name}</> b"),
        }) Assert.Contains(color, component.ToAnsi(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_text_that_is_used_twice_stays_the_same()
    {
        StyledLine name = UI.Markup("<b>api</>");
        UI.Line(name).Text(" is up");
        UI.Line().Text(name).Text(name).Muted(" x");
        Assert.Equal("api", name.PlainText);
        name.Text(name);
        Assert.Equal("apiapi", name.PlainText);
    }

    [Fact]
    public void Write_stays_in_the_line_and_Say_ends_it()
    {
        Assert.Equal("Copying ... done\n", UI.Capture(() =>
        {
            UI.Write("Copying ... ");
            UI.Say("done");
        }));
        Assert.Equal("a\nb", UI.Capture(() => UI.Write("a\nb")));
        Assert.Equal("\n", UI.Capture(() => UI.Say()));
        Assert.Equal(new string('x', 200), UI.Capture(() => UI.Write(new string('x', 200)), width: 20)); // it does not know where the line began
        Assert.Contains("\e[", UI.Capture(() => UI.Write($"<success>ok</>"), colors: ColorMode.TrueColor), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("\e[2J")] // erases the window
    [InlineData("\e]0;title\a")]
    [InlineData("\e]52;c;eA==\e\\")] // the clipboard
    [InlineData("\u009b", "\u009d", "\u0090", "\u009c")] // the same commands as one character
    [InlineData("\a", "\b", "\x7f", "\x0e", "\x0f", "\v")]
    [InlineData("\u202e", "\u2066", "\u200f", "\u200b", "\ufeff")] // turn the text around or hide in it
    public void Nothing_hidden_in_a_text_reaches_the_terminal(params string[] hidden)
    {
        foreach (string code in hidden)
        {
            string text = $"one{code} two{code}";
            foreach (ColorMode colors in new[] { ColorMode.None, ColorMode.TrueColor })
            {
                Assert.Equal(UI.Capture(() => UI.Write("one two"), colors: colors), UI.Capture(() => UI.Write(text), colors: colors));
                Assert.Equal(UI.Capture(() => UI.Write($"<b>one two</>"), colors: colors), UI.Capture(() => UI.Write($"<b>{text}</>"), colors: colors));
            }

            // Also a file can be shown in a terminal later.
            using var file = new StringWriter();
            UI.WriteTo(UiOutput.To(file), () => UI.Print(text));
            Assert.Equal("one two" + Environment.NewLine, file.ToString());
        }
    }

    [Fact]
    public void Write_keeps_lines_tabs_and_joined_signs()
    {
        foreach (string text in new[] { "a\nb\n", "a\tb", "cafe\u0301", "\U0001f468\u200d\U0001f469\u200d\U0001f467 family", "\u4f60\u597d", "\u2764\ufe0f", "\u05e9\u05dc\u05d5\u05dd" })
            Assert.Equal(text, UI.Capture(() => UI.Write(text)));
        Assert.Equal("a\nb\nc d", UI.Capture(() => UI.Write("a\fb\r\nc\0d")));
    }

    [Fact]
    public void A_line_that_is_thrown_away_is_a_message_of_the_compiler()
    {
        // Rule CA1806 looks for this attribute.
        foreach (MethodInfo method in typeof(UI).GetMethods().Where(m => m.Name is nameof(UI.Line) or nameof(UI.Markup)))
            Assert.NotNull(method.GetCustomAttribute<PureAttribute>());
    }

    private static void All(params (string Place, Func<string> Show)[] places)
    {
        foreach ((string place, Func<string> show) in places)
        {
            string shown = show();
            Assert.True(shown.Contains(Expected, StringComparison.Ordinal) && !shown.Contains("<b>", StringComparison.Ordinal) && !shown.Contains("</>", StringComparison.Ordinal), $"{place}:\n{shown}");
        }
    }
}

internal static class QuestionNames
{
    /// <summary>The question as it stands in messages.</summary>
    public static string Name(this TextBox box) => box.ToText().Trim('?', ' ', '\n').Split(' ', '\n')[0];
}
