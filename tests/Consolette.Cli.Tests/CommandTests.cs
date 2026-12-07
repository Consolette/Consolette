using Consolette.Cli;

namespace Consolette.Cli.Tests;

/// <summary>Whole commands, from the words to the text on the screen.</summary>
public class CommandTests
{
    private static UiAppResult Try(params string[] words)
    {
        UiTheme theme = UI.Theme;
        try
        {
            return Program.App().Test(words);
        }
        finally
        {
            UI.Theme = theme;
        }
    }

    private static string Run(params string[] words)
    {
        UiAppResult result = Try(words);
        Assert.Equal("", result.Errors);
        Assert.Equal(0, result.ExitCode);
        return result.Output;
    }

    private static string Wrong(params string[] words)
    {
        UiAppResult result = Try(words);
        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        return result.Errors;
    }

    [Fact]
    public void Table_from_words() => Assert.Equal("""
        Name    Load
        ────────────
        worker    12
        api       41
        ────────────
        Total     53
        """.ReplaceLineEndings("\n"), Run("table", "Name,Load", "api,41", "worker,12", "--sort", "Load", "--total"));

    [Fact]
    public void Chart_from_words() => Assert.Contains("api ", Run("chart", "api=41", "db=77", "--width", "30"));

    [Fact]
    public void Texts_and_frames()
    {
        Assert.Equal("Deploy finished", Run("say", "<bold>Deploy</> <green>finished</>"));
        Assert.Equal("╭─ Hi ─╮\n│ one  │\n│ two  │\n╰──────╯", Run("pane", "one\\ntwo", "--title", "Hi"));
        Assert.Equal("src\n├─ a.cs\n╰─ b.cs", Run("tree", "src/a.cs", "src/b.cs"));
    }

    // What Tab offers in fish: one line for each word, with its help behind a tab.
    private static string[] Tab(params string[] words) => [.. Run(["[complete]", "fish", "cui", .. words]).Split('\n').Select(l => l.Split('\t')[0])];

    public static TheoryData<string> Names => [.. Tab("")];

    public static TheoryData<string> WithLooks => [.. Tab("styles", "")];

    [Theory]
    [MemberData(nameof(Names))]
    public void Every_command_has_help_and_an_example_that_can_be_read(string name)
    {
        string help = Run(name, "--help");
        Assert.StartsWith("cui " + name + "  ", help);
        Assert.Contains("\nExamples\n", help);
        foreach (string option in Tab(name, "--").Except(["--help"])) Assert.Contains(option, help);
    }

    [Theory]
    [MemberData(nameof(WithLooks))]
    public void Every_look_of_every_command_works(string name)
    {
        string all = Run("styles", name);
        foreach (string look in Tab(name, "--style", "")) Assert.Contains(look + "\n", all);
    }

    [Fact]
    public void Every_command_with_looks_shows_them()
    {
        foreach (string name in Tab("")) Assert.Equal(Tab(name, "--").Contains("--style"), Tab("styles", "").Contains(name));
    }

    [Fact]
    public void Mistakes_are_explained()
    {
        Assert.Contains("Did you mean cui table?", Wrong("tabel"));
        Assert.Contains("Did you mean --style?", Wrong("table", "--sytle", "Rounded"));
        Assert.Contains("Did you mean Rounded?", Wrong("table", "--style", "Runded"));
        Assert.Contains("needs a value", Wrong("table", "--title"));
        Assert.Contains("needs a whole number", Wrong("table", "a,b", "--limit", "x"));
        Assert.Contains("There is no column \"nme\". Did you mean name?", Wrong("table", "name,size", "a,1", "--sort", "nme"));
        Assert.Contains("Did you mean Dracula?", Wrong("table", "a,b", "--theme", "dracla"));
        Assert.Contains("is not a number", Wrong("spark", "1", "x"));
    }

    [Theory]
    [InlineData("zsh", "compdef _cui_complete cui")]
    [InlineData("bash", "complete -o default -F _cui_complete cui")]
    [InlineData("fish", "complete -c cui -f")]
    [InlineData("powershell", "Register-ArgumentCompleter -Native -CommandName 'cui'")]
    public void Init_has_completion_functions_and_keys(string shell, string register)
    {
        string script = Run("init", shell), keys = Run("init", shell, "--keys");
        Assert.Contains(register, script);
        Assert.Contains("ui_run", script);
        Assert.StartsWith(script, keys);
        Assert.True(keys.Length > script.Length);
    }

    [Fact]
    public void Theme_names_work_without_the_right_case() => Assert.Contains("Hello", Run("pane", "Hello", "--theme", "nord"));
}
