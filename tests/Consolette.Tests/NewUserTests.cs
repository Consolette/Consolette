namespace Consolette.Tests;

/// <summary>What people wrote on their first day with the library, and what they expected.</summary>
public class NewUserTests
{
    [Fact]
    public void Nothing_in_a_text_is_nothing()
    {
        string? suffix = null;
        int? count = null;
        bool isDefault = false;
        Assert.Equal("File.txt", UI.Line($"File{suffix}.txt").ToText().TrimEnd());
        Assert.Equal("main", UI.Line($"main{(isDefault ? " (default)" : null)}").ToText().TrimEnd());
        Assert.Equal("[] [] [   ]", UI.Line($"[{count}] [{count:0.00}] [{count,3}]").ToText().TrimEnd());
    }

    [Fact]
    public void In_a_table_a_missing_value_has_a_sign() => Assert.Contains("–", new Table("A").Row((object?)null).ToText(), StringComparison.Ordinal);

    [Fact]
    public void The_title_of_a_rule_goes_where_you_say()
    {
        Assert.Equal("─────── Mid ────────", new Rule("Mid").Center().ToText(20).TrimEnd());
        Assert.Equal("───────────── Mid ──", new Rule("Mid").TitleAt(TextAlignment.Right).ToText(20).TrimEnd());
        Assert.Equal("── Mid ─────────────", new Rule("Mid").ToText(20).TrimEnd());
    }

    [Fact]
    public void A_row_can_come_between_two_others()
    {
        Table table = new Table("Name").Section("All").Row("b").Row("d");
        table.Insert(1, "c").Insert(0, "a").Insert(4, "e");
        Assert.Equal(["a", "b", "c", "d", "e"], table.ToText().Split('\n').Select(row => row.Trim()).Where(row => row.Length == 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => table.Insert(6, "z"));
        Assert.Contains("1.5 kB", new Table("Size").Insert(0, $"{1500:bytes}").ToText(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_test_sees_the_error_stream()
    {
        Recording shown = UI.Test(() =>
        {
            UI.WriteTo(UiOutput.Error, () => UI.Error("No connection"));
            Console.Error.WriteLine("Try again");
            UI.WriteTo(UiOutput.Console, () => UI.Say("Injected"));
        });
        Assert.Equal("✗ No connection\nTry again\nInjected", shown.Text.TrimEnd());
        Assert.Contains("Try again", UI.Record(() => Console.Error.WriteLine("Try again")).Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_test_with_await_sees_the_error_stream()
    {
        Recording shown = await UI.Test(async () =>
        {
            await Task.Yield();
            await UI.WriteTo(UiOutput.Error, async () =>
            {
                await Task.Yield();
                UI.Error("No connection");
            });
            await Console.Error.WriteLineAsync("Try again");
        });
        Assert.Equal("✗ No connection\nTry again", shown.Text.TrimEnd());
    }

    [Fact]
    public void After_a_test_both_streams_are_the_ones_of_before()
    {
        (TextWriter output, TextWriter error) = (Console.Out, Console.Error);
        UI.Test(() => UI.Test(() => Console.Error.WriteLine("inside")));
        Assert.Same(output, Console.Out);
        Assert.Same(error, Console.Error);
    }

    [Fact]
    public void The_result_of_a_command_has_everything_it_wrote()
    {
        UiAppResult result = UI.App("a", "A").Do(() =>
        {
            Console.WriteLine("plain");
            UI.Say("ours");
            Console.Error.WriteLine("warning");
            UI.WriteTo(UiOutput.Error, () => UI.Error("bad"));
        }).Test("");
        Assert.Equal("plain\nours", result.Output);
        Assert.Equal("warning\n✗ bad", result.Errors);
    }
}
