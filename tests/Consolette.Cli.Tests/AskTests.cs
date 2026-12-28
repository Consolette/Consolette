using Consolette.Cli;

namespace Consolette.Cli.Tests;

/// <summary>The commands that ask, with the keys of a user.</summary>
public class AskTests
{
    private static (int Code, string Text) Run(Action<UiKeys> keys, params string[] words)
    {
        int code = -1;
        Recording screen = UI.Test(() => code = Program.App().Run(words), keys, width: 300); // a path of a temporary folder is long
        return (code, screen.Text.ReplaceLineEndings("\n").Replace("\r", "").TrimEnd());
    }

    [Fact]
    public void Ask_prints_only_the_answer()
    {
        Assert.Equal((0, "Ann"), Run(k => k.See("? Name").Type("Ann").Enter(), "ask", "Name"));
        Assert.Equal((0, "main"), Run(k => k.Enter(), "ask", "Branch", "--default", "main"));
        Assert.Equal((0, "v1.1"), Run(k => k.Backspace().Type("1").Enter(), "ask", "Version", "--value", "v1.0"));
        Assert.Equal((0, "feature/login"), Run(k => k.Type("fea").Tab().Enter(), "ask", "Branch", "--suggest", "main,feature/login"));
        Assert.Equal((0, "abc"), Run(k => k.Type("abc").Look(w => Assert.DoesNotContain("abc", w.Text)).Enter(), "ask", "Token", "--password"));
        Assert.Equal((0, "x"), Run(k => k.Enter().Type("x").Enter(), "ask", "Name", "--required"));
    }

    [Fact]
    public void Ask_can_want_a_pattern()
    {
        Assert.Equal((0, "1.2"), Run(k => k.Type("abc").Enter().See("Write it like 1.2").Backspace(3).Type("1.2").Enter(), "ask", "Version", "--match", "^[0-9.]+$", "--hint", "Write it like 1.2"));
        Assert.Equal((0, "12"), Run(k => k.Type("x").Enter().See("The answer has to fit ^[0-9]+$").Backspace().Type("12").Enter(), "ask", "Pin", "--password", "--match", "^[0-9]+$"));
        Assert.Contains("is no correct pattern", Cui.Wrong("ask", "Version", "--match", "["));
        Assert.Contains("--hint needs --match", Cui.Wrong("ask", "Version", "--hint", "x"));
    }

    [Fact]
    public void Confirm_leaves_its_line_because_it_prints_nothing()
    {
        Assert.Equal((0, "✓ Deploy?  Yes"), Run(k => k.Type("y"), "confirm", "Deploy?"));
        Assert.Equal((1, "✓ Deploy?  No"), Run(k => k.Type("n"), "confirm", "Deploy?"));
        Assert.Equal((130, "✗ Deploy?  cancelled"), Run(k => k.Escape(), "confirm", "Deploy?"));
    }

    [Fact]
    public void Every_question_takes_only_its_line()
    {
        using var input = new MemoryStream("\ufeffAnn É\r\n\nLeeds\nthe rest\nof it"u8.ToArray());
        Assert.Equal("Ann É", new OwnLine(input).ReadLine());
        Assert.Equal("", new OwnLine(input).ReadLine());
        Assert.Equal("Leeds", new OwnLine(input).ReadLine());
        Assert.Equal("the rest\nof it", new OwnLine(input).ReadToEnd());
        Assert.Null(new OwnLine(input).ReadLine());
    }

    [Fact]
    public void Confirm_speaks_with_its_exit_code()
    {
        Assert.Equal(0, Run(k => k.Type("y"), "confirm", "Sure?").Code);
        Assert.Equal(1, Run(k => k.Type("n"), "confirm", "Sure?").Code);
        Assert.Equal(0, Run(k => k.Enter(), "confirm", "Sure?", "--default", "yes").Code);
        Assert.Equal(1, Run(k => k.Enter(), "confirm", "Sure?", "--default", "no").Code);
        Assert.Equal(1, Run(k => k.See("Keep").Type("d"), "confirm", "Old file?", "--yes", "Keep", "--no", "Delete", "--style", "Buttons").Code);
        Assert.Equal(130, Run(k => k.Escape(), "confirm", "Sure?").Code);
    }

    [Fact]
    public void Select_prints_the_items_or_their_numbers()
    {
        Assert.Equal((0, "staging"), Run(k => k.See("Where to?").Down().Enter(), "select", "dev", "staging", "production", "--title", "Where to?"));
        Assert.Equal((0, "3"), Run(k => k.Type("prod").Enter(), "select", "dev", "staging", "production", "--index"));
        Assert.Equal((0, "b"), Run(k => k.Enter(), "select", "a", "b", "--chosen", "b"));
        Assert.Equal((0, "a\nc"), Run(k => k.Space().Down(2).Space().Enter(), "select", "a", "b", "c", "--many"));
        Assert.Equal((0, "a"), Run(k => k.See("❯ a").Look(w => Assert.Equal(1, w.Text.Split("a").Length - 1)).Enter(), "select", "a", "a", "--unique"));
        Assert.Equal((130, ""), Run(k => k.Escape(), "select", "a", "b"));
    }

    [Fact]
    public void Rows_with_columns_can_be_chosen()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "[{\"Name\":\"api\",\"Id\":7,\"Load\":41},{\"Name\":\"worker\",\"Id\":12,\"Load\":9}]");
            Assert.Equal((0, "12"), Run(k => k.See("❯ api").See("worker").Down().Enter(), "select", "--file", file, "--from", "json", "--take", "Id"));
            Assert.Equal((0, "worker"), Run(k => k.See("worker   9").Down().Enter(), "select", "--file", file, "--from", "json", "--columns", "Name,Load"));
            Assert.Equal((0, "2"), Run(k => k.Type("work").Enter(), "search", "--file", file, "--from", "json", "--index"));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Search_begins_with_a_text_and_folders_are_found()
    {
        Assert.Equal((0, "git push"), Run(k => k.See("git push").Enter(), "search", "ls", "git push", "make", "--query", "push"));
        string start = Directory.CreateTempSubdirectory("cui-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(start, "projects", "beta"));
            Directory.CreateDirectory(Path.Combine(start, ".git", "beta"));
            File.WriteAllText(Path.Combine(start, "projects", "notes.md"), "");
            File.WriteAllText(Path.Combine(start, "projects", "app.cs"), "");
            Assert.Equal((0, Path.Combine(start, "projects", "beta")), Run(k => k.Type("beta").Enter(), "folder", start));
            Assert.Equal((0, Path.Combine(start, "projects", "notes.md")), Run(k => k.Look(w => Assert.DoesNotContain("app.cs", w.Text)).Enter(), "file", start, "--only", "*.md"));
            Assert.Equal(2, Program.App().Test(["folder", Path.Combine(start, "no")]).ExitCode);
        }
        finally
        {
            Directory.Delete(start, recursive: true);
        }
    }
}
