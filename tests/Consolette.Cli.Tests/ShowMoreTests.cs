using Consolette.Cli;

namespace Consolette.Cli.Tests;

/// <summary>Charts, labels, lines of a script, logs, bytes and long texts.</summary>
public class ShowMoreTests
{
    [Fact]
    public void Histogram_counts_words_and_columns()
    {
        string words = Cui.Run("histogram", "12", "14", "15", "15", "16", "25", "--unit", "ms", "--middle", "--title", "Times");
        Assert.StartsWith("Times\n", words);
        Assert.Contains("middle 15ms", words);
        Assert.Equal(Cui.Run("histogram", "12", "14", "15", "15"), Cui.File("name,ms\na,12\nb,14\nc,\nd,15\ne,15\n", file => Cui.Run("histogram", "--file", file)));
        Assert.Contains("There is no column with numbers", Cui.File("name,city\na,b\nb,c\n", file => Cui.Wrong("histogram", "--file", file)));
    }

    [Fact]
    public void Flowchart_reads_links_and_mermaid()
    {
        string links = Cui.Run("flowchart", "Build -> Test -> Deploy", "Test -> Repair: failed");
        foreach (string box in new[] { "│ Build ", "│ Test ", "│ Deploy │", "│ Repair │", " failed ─▶" }) Assert.Contains(box, links);
        Assert.Contains("▼", Cui.Run("flowchart", "Build -> Test", "--down"));
        Assert.Contains("│ Test │", Cui.File("graph LR\n  A[Build] --> B[Test]\n", file => Cui.Run("flowchart", "--file", file)));
        Assert.Contains("is no link", Cui.Wrong("flowchart", "Build ->"));
    }

    [Fact]
    public void Chips_wrap_and_stand_out()
    {
        Assert.Contains("✓ Food", Cui.Run("chips", "Travel", "Food", "--chosen", "Food"));
        Assert.Contains("+", Cui.Run("chips", "Travel", "Food", "Music", "Books", "--rows", "1", "--width", "24"));
    }

    [Fact]
    public void The_lines_of_a_guide_fit_together_although_every_one_is_another_program() => Assert.Equal("""
        ╭ New project
        │
        │ Files
        │ ✓ 12 files
        │ ! No tests yet
        │ ✗ No name
        │ Good
        │
        ╰ Ready
        """.ReplaceLineEndings("\n"), string.Join('\n', Cui.Run("guide", "start", "New project"), Cui.Run("guide", "part", "Files"), Cui.Run("guide", "ok", "12 files"),
        Cui.Run("guide", "warn", "No tests yet"), Cui.Run("guide", "error", "No name"), Cui.Run("guide", "say", "<bold>Good</>"), Cui.Run("guide", "end", "Ready")));

    [Fact]
    public void Log_lines_have_a_time_a_kind_and_values()
    {
        string line = Cui.Run("log", "Server started", "port=5000", "user=Ann M", "--category", "web");
        Assert.Matches("^\\d\\d:\\d\\d:\\d\\d  info   web +Server started  port=5000  user=\"Ann M\"$", line);
        Assert.Contains("warn", Cui.Run("log", "Slow", "--kind", "warning"));
        Assert.Contains("warn", Cui.Run("log", "Slow", "--level", "warn"));
        Assert.Contains("error", Cui.Run("log", "Slow", "--level", "Error"));
        Assert.Contains("needs a name and a value", Cui.Wrong("log", "Server", "started"));
    }

    [Fact]
    public void Highlight_changes_only_colors()
    {
        const string Log = "08:30 GET /api took 23 ms\n08:31 timeout " + "and a line that is longer than the window, so that it would wrap if it were not for a file or a pipe behind it\n";
        Cui.File(Log, file =>
        {
            Assert.Equal(Log.TrimEnd(), Cui.Run("highlight", file));
            Assert.Equal(Log.TrimEnd(), Cui.Run("highlight", file, "--word", "timeout=error"));
            Assert.Contains("nocolor", Cui.Wrong("highlight", file, "--word", "a=nocolor"));
            string colors = Capture("highlight", file, "--word", "timeout=#112233", "--color", "always");
            Assert.Contains("38;2;17;34;51mtimeout", colors);
            Assert.True(colors.Split("\u001b[").Length > 6, colors);
            return 0;
        });
    }

    [Fact]
    public void Hex_shows_bytes_and_marks()
    {
        string bytes = Cui.File("PNG and more, a second row", file => Cui.Run("hex", file, "--rows", "1", "--find", "PNG"));
        Assert.Contains("50 4E 47", bytes, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("PNG and more", bytes);
        Assert.DoesNotContain("second row", bytes);
    }

    [Fact]
    public void Pager_prints_what_fits_and_moves_through_the_rest()
    {
        Assert.Equal("one\ntwo", Cui.File("one\ntwo\n", file => Cui.Run("pager", file)));
        string all = string.Join('\n', Enumerable.Range(1, 200).Select(i => $"line {i}"));
        Cui.File(all, file =>
        {
            Assert.Equal(0, Cui.Ask(k => k.See("line 1 ").See("data.txt").Press(ConsoleKey.End).See("line 200").Type("q"), "pager", file).Code);
            Assert.Equal(0, Cui.Ask(k => k.See("line 200").Type("q"), "pager", file, "--end", "--title", "Log").Code);
            Assert.Equal(0, Cui.Ask(k => k.See("line 77").Type("q"), "pager", file, "--search", "line 77").Code);
            return 0;
        });
        Assert.Contains("There is no file", Cui.Wrong("pager", "nothing.log"));
    }

    [Fact]
    public void Terminal_says_one_fact_for_a_script()
    {
        Assert.Contains("Colors", Cui.Run("terminal"));
        Assert.Matches("^\\d+$", Cui.Run("terminal", "width"));
        Assert.Contains("Did you mean background?", Cui.Wrong("terminal", "backgrund"));
    }

    [Fact]
    public void Notify_and_copy_need_a_text()
    {
        Assert.Contains("<text>", Cui.Wrong("notify"));
        Cui.File("\n", file =>
        {
            UiAppResult result = Program.App().Test(["copy", "--file", file]);
            Assert.Equal((1, "✗ There is nothing to copy."), (result.ExitCode, result.Errors));
            return 0;
        });
    }

    [Fact]
    public void Every_command_has_a_sample_and_every_sample_draws_something()
    {
        string[] commands = [.. Cui.Run("[complete]", "fish", "cui", "").Split('\n').Select(line => line.Split('\t')[0])];
        Assert.Empty(commands.Except(Samples.All.Select(s => s.Command)).Except(["styles", "examples", "init"]));
        string all = Cui.Run("examples");
        foreach (Sample sample in Samples.All)
        {
            Assert.Contains("# " + sample.What + "\n" + sample.Line + "\n\n", all);
            Assert.True(sample.What.Length <= 50, sample.What);
        }

        Assert.DoesNotContain("\n\n\n", all);
        Assert.Contains("╭─ New project", Cui.Run("examples", "form"));
    }

    [Fact]
    public void Only_the_wanted_command_is_built_and_the_help_knows_all()
    {
        string help = Cui.Run("--help");
        foreach (string name in new[] { "table", "form", "pager", "together", "examples" }) Assert.Contains("\n  " + name + " ", help);
        Assert.Equal(Program.App().Test(["form", "--help"]).Output, Program.App(["form", "--help"]).Test(["form", "--help"]).Output);
        Assert.Contains("--group", Cui.Run("SELECT", "--help"));
        Assert.Contains("Did you mean cui table?", Cui.Wrong("tabel"));
    }

    private static string Capture(params string[] words) => UI.Capture(() => Assert.Equal(0, Program.App(words).Run(words)), 200, ColorMode.TrueColor);
}
