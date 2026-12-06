using Consolette.Cli;

namespace Consolette.Cli.Tests;

/// <summary>Whole commands, from the words to the text on the screen.</summary>
public class CommandTests
{
    private static string Run(params string[] words)
    {
        var writer = new StringWriter();
        TextWriter before = Console.Out;
        UiTheme theme = UI.Theme;
        Console.SetOut(writer);
        try
        {
            Assert.Equal(Exit.Ok, Program.Run([.. words, "--color", "never"]));
        }
        finally
        {
            Console.SetOut(before);
            UI.Theme = theme;
            UI.Output = UiOutput.Console;
        }

        return string.Join("\n", writer.ToString().ReplaceLineEndings("\n").TrimEnd('\n').Split('\n').Select(l => l.TrimEnd()));
    }

    private static string Wrong(params string[] words) => Assert.Throws<UsageException>(() => Program.Run(words)).Message;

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

    [Theory]
    [MemberData(nameof(Names))]
    public void Every_command_has_help_and_examples_that_can_be_read(string name)
    {
        Command command = Program.Commands.Single(c => c.Name == name);
        string help = Run("help", name);
        foreach (Option option in command.AllOptions) Assert.Contains("--" + option.Name, help);
        Assert.NotEmpty(command.Examples);
        Assert.StartsWith("cui " + name, command.Usage);
        Assert.Equal(command.AllOptions.Count(), command.AllOptions.DistinctBy(o => o.Name).Count());
        Assert.Equal(command.AllOptions.Count(o => o.Short != '\0'), command.AllOptions.Where(o => o.Short != '\0').DistinctBy(o => o.Short).Count());
    }

    [Theory]
    [MemberData(nameof(WithLooks))]
    public void Every_look_of_every_command_works(string name) => Assert.NotEmpty(Run("styles", name));

    public static IEnumerable<object[]> Names => Program.Commands.Select(c => new object[] { c.Name });

    public static IEnumerable<object[]> WithLooks => Program.Commands.Where(c => c.Options.Any(o => o.Name == "style")).Select(c => new object[] { c.Name });

    [Fact]
    public void Mistakes_are_explained()
    {
        Assert.Contains("Did you mean cui table?", Wrong("tabel"));
        Assert.Contains("Did you mean --style?", Wrong("table", "--sytle", "Rounded"));
        Assert.Contains("Did you mean Rounded?", Wrong("table", "--style", "Runded"));
        Assert.Contains("needs a value", Wrong("table", "--title"));
        Assert.Contains("needs a whole number", Wrong("table", "a,b", "--limit", "x"));
        Assert.Contains("Did you mean Dracula?", Wrong("table", "a,b", "--theme", "dracla"));
        Assert.Contains("is not a number", Wrong("spark", "1", "x"));
    }

    [Theory]
    [InlineData("zsh", "compdef _cui cui")]
    [InlineData("bash", "complete -o default -F _cui cui")]
    [InlineData("fish", "complete -c cui")]
    [InlineData("powershell", "Register-ArgumentCompleter")]
    public void Init_offers_every_command_and_option(string shell, string register)
    {
        string script = Completion.For(shell);
        Assert.Contains(register, script);
        foreach (Command command in Program.Commands)
        {
            Assert.Contains(command.Name, script);
            foreach (Option option in command.Options) Assert.Contains(option.Name, script);
        }
    }

    [Fact]
    public void Theme_names_work_without_the_right_case() => Assert.Contains("Hello", Run("pane", "Hello", "--theme", "nord"));
}
