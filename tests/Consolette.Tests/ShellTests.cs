using Xunit;

namespace Consolette.Tests;

/// <summary>The own shell of a program: <c>UI.App(…).Shell("shop> ")</c>.</summary>
public sealed class ShellTests
{
    private static UiCommandBase Shop(List<string>? log = null, Func<IEnumerable<string>>? colors = null) => UI.App("shop", "Manages a small shop")
        .Command("add", "Adds an item", c => c.Argument<string>("name", "Its name").Option("color", "Its color", "red").OneOf(colors ?? (() => ["red", "dark blue"]))
            .Do((name, color) =>
            {
                log?.Add($"{color} {name}");
                UI.Say($"{name} added");
            }))
        .Command("list", "Shows all items", c => c.Do(() => UI.Say("nothing")))
        .Command("fail", "Always fails", c => c.Do(new Func<int>(() => throw new InvalidOperationException("no server"))))
        .Command("load", "Reads a file", c => c.Argument<string>("path", "The file").File().Do(path => UI.Say(path)))
        .Command("login", "Signs in", c => c.Option<string>("token", "The token").AskSecret().Do(_ => { }))
        .Shell("shop> ");

    private static string Run(UiCommandBase app, Action<UiKeys> keys)
    {
        int code = -1;
        string text = UI.Test(() => code = app.Run([]), keys).Text;
        Assert.Equal(0, code);
        return text;
    }

    [Fact]
    public void Without_arguments_the_program_asks_for_commands()
    {
        var log = new List<string>();
        Assert.Equal("""
            shop  Manages a small shop
            Type help to see the commands, and exit to leave.
            shop> add pear
            pear added
            shop> shop add "red apple" --color "dark blue"
            red apple added
            shop>
            shop> exit
            """.ReplaceLineEndings("\n"), Run(Shop(log), keys => keys.Type("add pear").Enter().Type("shop add \"red apple\" --color \"dark blue\"").Enter().Enter().Type("exit").Enter()));
        Assert.Equal(["red pear", "dark blue red apple"], log);
    }

    [Fact]
    public void An_error_does_not_end_it()
    {
        string text = Run(Shop(), keys => keys.Type("lst").Enter().Type("fail").Enter().Type("add").Enter().Type("list").Enter().Type("quit").Enter());
        Assert.Contains("Did you mean shop list?", text);
        Assert.Contains("no server", text);
        Assert.Contains("<name> is missing", text);
        Assert.Contains("shop> list\nnothing\nshop> quit", text);
    }

    [Fact]
    public void Ctrl_C_and_Esc_take_the_line_away_and_Ctrl_D_ends()
    {
        string text = Run(Shop(), keys => keys.Type("add pe").Press(ConsoleKey.C, with: ConsoleModifiers.Control).Type("add x").Escape()
            .Type("list").Enter().Press(ConsoleKey.D, with: ConsoleModifiers.Control));
        Assert.EndsWith("leave.\nshop> list\nnothing\nshop> exit", text);
    }

    [Fact]
    public void Older_lines_come_back() =>
        Assert.EndsWith("shop> list\nnothing\nshop> list\nnothing\nshop> exit", Run(Shop(), keys => keys.Type("list").Enter().Up().Enter().Type("exit").Enter()));

    [Fact]
    public void Help_shows_the_page_of_the_program_and_of_a_command()
    {
        string text = Run(Shop(), keys => keys.Type("help").Enter().Type("help add").Enter().Type("exit").Enter());
        Assert.Contains("Many commands in a row: shop", text);
        Assert.Contains("shop add <name> [options]", text);
    }

    [Fact]
    public void Without_a_shell_and_in_a_test_of_one_line_nothing_is_asked()
    {
        Assert.StartsWith("shop  Manages a small shop\n\nUsage", Shop().Test("").Output);
        Assert.Equal("nothing", Shop().Test("list").Output);
        Assert.DoesNotContain("in a row", UI.App("a", "A").Command("b", "B", c => c.Do(() => { })).Test("").Output);
    }

    // ---------- suggestions ----------

    /// <summary>The rows below the prompt after these letters and Tab.</summary>
    private static string[] Tab(UiCommandBase app, string typed)
    {
        string shown = string.Empty;
        Run(app, keys => keys.Type(typed).Tab().Look(window => shown = window.Text).Press(ConsoleKey.C, with: ConsoleModifiers.Control).Type("exit").Enter());
        return shown.Split('\n')[2..];
    }

    [Fact]
    public void Tab_finishes_commands_options_and_values()
    {
        Assert.Equal("shop> add", Tab(Shop(), "a")[0]);
        Assert.Equal(["shop> list", "❯ list   Shows all items", "  load   Reads a file", "  login  Signs in"], Tab(Shop(), "l"));
        Assert.Equal("shop> shop list", Tab(Shop(), "shop l")[0]);
        Assert.Equal("shop> help add", Tab(Shop(), "help a")[0]);
        Assert.Equal("shop> add x --color", Tab(Shop(), "add x --c")[0]);
        Assert.Equal("shop> add x --color \"dark blue\"", Tab(Shop(), "add x --color d")[0]);
        Assert.Equal("shop> add x \"--color=dark blue\"", Tab(Shop(), "add x --color=d")[0]);
        Assert.Contains("  help   Shows the commands", Tab(Shop(), "").Select(row => row.TrimEnd('┃', '│', ' ')));
    }

    [Fact]
    public void Slow_words_are_looked_up_once_for_a_place()
    {
        int asked = 0;
        Tab(Shop(colors: () =>
        {
            asked++;
            return ["red", "rose", "dark blue"];
        }), "add x --color ros");
        Assert.InRange(asked, 1, 2);
    }

    [Fact]
    public void Files_and_folders_are_suggested()
    {
        string folder = Directory.CreateTempSubdirectory("consolette-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "my notes.txt"), "");
            File.WriteAllText(Path.Combine(folder, ".hidden"), "");
            Directory.CreateDirectory(Path.Combine(folder, "pictures"));
            string start = folder.Replace('\\', '/') + "/";
            var list = new SuggestList();
            var words = new CommandSuggestions(Shop().Definition);
            string line = "load " + start;
            words.Fill(list, line, line.Length, all: false);
            Assert.Equal($"load \"{start}my notes.txt\"", list.Move(1).Line);
            Assert.Equal($"load {start}pictures/", list.Move(1).Line);
            Assert.Equal(line, list.Move(1).Line);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // ---------- the history ----------

    [Theory]
    [InlineData("login --token abc", true)]
    [InlineData("shop login --token=abc", true)]
    [InlineData("lgin --token abc", true)]
    [InlineData("login", false)]
    [InlineData("add pear", false)]
    public void A_line_with_a_secret_is_not_kept(string line, bool secret) => Assert.Equal(secret, new CommandSuggestions(Shop().Definition).HasSecret(line));

    [Theory]
    [InlineData("", "", 0)]
    [InlineData("add ", "", 4)]
    [InlineData("add pe", "pe", 4)]
    [InlineData("add \"red ap", "red ap", 4)]
    [InlineData("add  a\\ b", "a b", 5)]
    public void The_word_at_the_end_of_a_line_is_known(string line, string word, int start)
    {
        Assert.Equal(word, CommandLine.Split(line, out int place)[^1]);
        Assert.Equal(start, place);
    }
}
