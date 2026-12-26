using System.Reflection;

namespace Consolette.Tests;

/// <summary>How the library is called: the same order everywhere, single values and lists, and functions that only throw.</summary>
public sealed class CallingTests
{
    private static readonly string[] Names = ["api", "web"];

    [Fact]
    public void A_function_that_only_throws_is_a_command_too()
    {
        foreach (UiCommand app in new[]
        {
            UI.App("shop", "Sells").Do(() => throw new UiAppException("closed", 3)),
            UI.App("shop", "Sells").Do(() => { throw new UiAppException("closed", 3); }),
            UI.App("shop", "Sells").Do(stop => throw new UiAppException("closed", 3)),
            UI.App("shop", "Sells").Before(() => throw new UiAppException("closed", 3)).Do(() => 0),
        }) Assert.Equal(3, app.Test("").ExitCode);

        Assert.Equal(3, UI.App("shop", "Sells").Argument<int>("number", "How many").Do(n => throw new UiAppException($"no {n}", 3)).Test("7").ExitCode);
        Assert.Equal(3, UI.App("shop", "Sells").Argument<int>("number", "How many").Do((n, stop) => throw new UiAppException("no", 3)).Test("7").ExitCode);
    }

    [Fact]
    public void Every_other_command_goes_to_the_same_place_as_before()
    {
        int done = 0;
        Assert.Equal(0, UI.App("shop", "Sells").Do(() => { done++; }).Test("").ExitCode);
        Assert.Equal(5, UI.App("shop", "Sells").Do(() => 5).Test("").ExitCode);
        Assert.Equal(0, UI.App("shop", "Sells").Do(async () => { await Task.Yield(); done++; }).Test("").ExitCode);
        Assert.Equal(6, UI.App("shop", "Sells").Do(async () => { await Task.Yield(); return 6; }).Test("").ExitCode);
        Assert.Equal(0, UI.App("shop", "Sells").Do(async stop => { await Task.Delay(1, stop); done++; }).Test("").ExitCode);
        Assert.Equal(7, UI.App("shop", "Sells").Do(async stop => { await Task.Delay(1, stop); return 7; }).Test("").ExitCode);
        Assert.Equal(1, UI.App("shop", "Sells").Do(async () => { await Task.Yield(); throw new UiAppException("closed"); }).Test("").ExitCode);
        Assert.Equal(3, done);
    }

    [Fact]
    public void Work_that_only_throws_can_be_shown_too()
    {
        foreach (Action work in new Action[]
        {
            () => UI.Status("Working", () => throw new TimeoutException()), () => UI.Status("Working", _ => throw new TimeoutException()),
            () => UI.Progress(_ => throw new TimeoutException()), () => UI.Progress("Copy", 3, _ => throw new TimeoutException()),
            () => new Guide("Setup").Run(_ => throw new TimeoutException()),
        }) UI.Capture(() => Assert.Throws<TimeoutException>(work));
    }

    [Fact]
    public void A_list_and_single_values_go_into_every_container()
    {
        IEnumerable<UiComponent> parts = Names.Select(name => new Badge(name));
        foreach (UiComponent component in new UiComponent[]
        {
            new Pane(parts), new Stack(parts), new Columns(parts), new BulletList(parts), new Grid().Row(parts), new Grid().Cells(2, parts), new Section("More", parts).Open(),
            UI.Line("x").Beside(parts), UI.Line("x").Above(parts), new Tree("x").Leaf(parts), new Tree("x").Leaf(Names), new Table(Names), new Steps(Names), new Chips(Names),
            new TabBar(Names), new Stack(Names), new Pane("api", new Badge("web")), new Grid().Row("api", new Badge("web")), new Steps("api", "web"), new Table("api", "web"),
        })
        {
            string text = component.ToText(80);
            Assert.True(text.Contains("api", StringComparison.Ordinal) && text.Contains("web", StringComparison.Ordinal), $"{component.GetType().Name}:\n{text}");
        }
    }

    [Fact]
    public void The_question_stands_before_the_items_everywhere()
    {
        string[] wrong = [.. typeof(UI).Assembly.GetExportedTypes().SelectMany(type => type.GetMethods().Cast<MethodBase>().Concat(type.GetConstructors()))
            .Where(method => ItemsStandFirst(method.GetParameters())).Select(method => $"{method.DeclaringType!.Name}.{method.Name}({string.Join(", ", method.GetParameters().Select(p => p.Name))})").Distinct()];
        Assert.Empty(wrong);
    }

    /// <summary>True when a title or a question comes behind the list or the object that it belongs to.</summary>
    private static bool ItemsStandFirst(ParameterInfo[] parameters)
    {
        int text = Array.FindIndex(parameters, p => p.Name is "question" or "title" or "label" && p.ParameterType == typeof(StyledLine));
        int items = Array.FindIndex(parameters, p => p.Name is "items" or "item" or "content" or "lines" or "rows" || p.Name == "value" && p.ParameterType.IsGenericParameter);
        return text >= 0 && items >= 0 && items < text;
    }

    [Fact]
    public void A_check_works_without_a_default()
    {
        int port = 0;
        UI.Test(() => port = UI.Ask<int>("Port", validate: p => p > 0 ? null : "The port must be more than 0"), keys => keys.Type("0").Enter().See("more than 0").Backspace().Type("8").Enter());
        Assert.Equal(8, port);
        UI.Test(() => port = UI.AskAsync<int>("Port", validate: p => p > 1 ? null : "Too small").GetAwaiter().GetResult(), keys => keys.Type("9").Enter());
        Assert.Equal(9, port);
    }

    [Fact]
    public void A_check_can_be_a_method_or_a_text_with_a_format()
    {
        static string? Check(string name) => name.Length > 2 ? null : "Too short";
        string name = "";
        UI.Test(() => name = new TextBox("Name").Validate(Check).Ask(), keys => keys.Type("ab").Enter().See("Too short").Type("c").Enter());
        Assert.Equal("abc", name);
        long size = 0;
        UI.Test(() => size = new TextBox<long>("Size").Validate(x => x <= 2048 ? null : UI.Line($"At most {2048:bytes}")).Ask(), keys => keys.Type("4096").Enter().See("At most 2 kB").Backspace(4).Type("9").Enter());
        Assert.Equal(9, size);
    }

    [Fact]
    public void A_method_can_give_the_text_of_an_item()
    {
        Assert.Contains("b.txt", new Select<string>("File").Items(["/a/b.txt"], Path.GetFileName).ToText(), StringComparison.Ordinal);
        Assert.Contains("b.txt", new Select<string>("File").Items(["/a/b.txt"]).Show(Path.GetFileName).ToText(), StringComparison.Ordinal);
    }

    [Fact]
    public void Cells_of_every_kind_look_the_same_beside_a_text_with_a_format()
    {
        long size = 1536;
        string plain = new Table("A", "B", "C", "D", "E").Row([(object?)1200, 41.5, null, true, "x"]).ToText();
        string mixed = new Table("A", "B", "C", "D", "E").Row(1200, 41.5, null, true, "x").ToText();
        Assert.Equal(plain, mixed);
        string day = new Table("A", "B").Row([(object?)new DateOnly(2026, 3, 4), (byte)3]).ToText();
        Assert.Equal(day, new Table("A", "B").Row(new DateOnly(2026, 3, 4), (byte)3).ToText());
        Assert.Contains("1.5 kB", new Table("A", "B", "C", "D").Row(DayOfWeek.Friday, (short)2, (ulong)3, $"{size:bytes}").ToText(), StringComparison.Ordinal);
    }
}
