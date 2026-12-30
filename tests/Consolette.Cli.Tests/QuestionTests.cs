using System.Diagnostics;

namespace Consolette.Cli.Tests;

/// <summary>Long texts, dialogs, tables and lists with columns.</summary>
public class QuestionTests
{
    private const string Servers = "name,cpu,region,state\napi,41,London,up\ndb,77,Durham,up\nworker,12,London,down\n";

    [Fact]
    public void Write_begins_with_a_file() => Cui.File("first\nsecond", file =>
    {
        Assert.Equal((0, "first\nsecond, and more"), Cui.Ask(k => k.See("first").Type(", and more").Press(ConsoleKey.D, with: ConsoleModifiers.Control), "write", "Message", "--file", file));
        Assert.Equal((130, ""), Cui.Ask(k => k.Type("x").Escape().See("Esc again").Escape(), "write", "Message", "--file", file));
        return 0;
    });

    /// <summary>Windows gives a program that another one starts without a window a console that nobody can see. A question there would wait for ever.</summary>
    [Fact]
    public async Task Without_a_window_nobody_is_asked()
    {
        if (!OperatingSystem.IsWindows()) return; // elsewhere such a program has no terminal at all
        var start = new ProcessStartInfo("dotnet", [typeof(Consolette.Cli.Program).Assembly.Location, "ask", "Name"])
        {
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardErrorEncoding = System.Text.Encoding.UTF8, // cui writes it everywhere, but .NET would read the letters of an old console
        };
        start.Environment.Remove("CI"); // a build server is never asked
        using Process process = Process.Start(start)!;
        process.StandardInput.Close();
        using var limit = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        try
        {
            string message = await process.StandardError.ReadToEndAsync(limit.Token);
            await process.WaitForExitAsync(limit.Token);
            Assert.Equal("Nobody can answer here: there is no terminal.", message.Trim()[2..]);
            Assert.Equal(1, process.ExitCode);
        }
        finally
        {
            process.Kill();
        }
    }

    [Fact]
    public void Dialog_has_a_code_or_the_text_of_its_button()
    {
        Assert.Equal((0, ""), Cui.Ask(k => k.See("All tests are green.").Enter(), "dialog", "Deploy?", "All tests are green."));
        // Something dangerous begins at "No".
        Assert.Equal((1, ""), Cui.Ask(k => k.Enter(), "dialog", "Delete?", "--tone", "error"));
        Assert.Equal((1, ""), Cui.Ask(k => k.Right().Enter(), "dialog", "Delete?"));
        Assert.Equal((0, "Discard"), Cui.Ask(k => k.Right().Enter(), "dialog", "Save?", "-b", "Save", "-b", "Discard", "-b", "Cancel"));
    }

    [Fact]
    public void Confirm_can_want_a_word()
    {
        Assert.Equal(0, Cui.Ask(k => k.Type("web-1").Enter(), "confirm", "Delete the server?", "--type", "web-1").Code);
        Assert.Equal(1, Cui.Ask(k => k.Enter(), "confirm", "Delete the server?", "--type", "web-1").Code);
    }

    [Fact]
    public void Pick_prints_the_row_a_column_or_json() => Cui.File(Servers, file =>
    {
        // On the screen the tabs between the cells are spaces.
        Assert.Equal((0, "db      77      Durham  up"), Cui.Ask(k => k.See("Durham").Down().Enter(), "pick", "--file", file));
        Assert.Equal((0, "worker"), Cui.Ask(k => k.Look(w => Assert.DoesNotContain("region", w.Text)).Type("wor").Enter(), "pick", "--file", file, "--columns", "cpu,name", "--take", "name"));
        Assert.Equal((0, "London\nLondon"), Cui.Ask(k => k.Space().Down(2).Space().Enter(), "pick", "--file", file, "--take", "region", "--many"));
        Assert.Equal((0, """{"name":"api","cpu":41,"region":"London","state":"up"}"""), Cui.Ask(k => k.Enter(), "pick", "--file", file, "--json"));
        Assert.Equal((130, ""), Cui.Ask(k => k.Escape(), "pick", "--file", file));
        Assert.Contains("Did you mean region?", Cui.Wrong("pick", "--file", file, "--take", "regon"));
        return 0;
    });

    [Fact]
    public void A_list_has_a_text_a_value_a_group_and_a_hint() => Cui.File(Servers, file =>
    {
        Assert.Equal((0, "12"), Cui.Ask(k => k.Look(w =>
        {
            string[] rows = [.. w.Text.Split('\n').Select(row => row.Trim())];
            Assert.True(Array.IndexOf(rows, "London") < Array.IndexOf(rows, "Durham"), w.Text);
            Assert.Contains(rows, row => row.StartsWith("worker", StringComparison.Ordinal) && row.EndsWith("down", StringComparison.Ordinal));
            Assert.DoesNotContain("77", w.Text);
        }).Type("work").Enter(), "select", "--file", file, "--columns", "name", "--take", "cpu", "--group", "region", "--hint", "state"));
        return 0;
    });

    [Fact]
    public void Search_can_take_a_new_word()
    {
        Assert.Equal((0, "v3"), Cui.Ask(k => k.Type("v3").Enter(), "search", "v1", "v2", "--new"));
        Assert.Equal((0, "v2"), Cui.Ask(k => k.Type("v2").Enter(), "search", "v1", "v2", "--new"));
    }

    [Fact]
    public void Order_prints_all_items() => Assert.Equal((0, "Looks\nSpeed\nPrice"), Cui.Ask(k => k.Space().Down().Enter(), "order", "Speed", "Looks", "Price"));

    [Fact]
    public void Files_can_be_many_or_found_folder_by_folder()
    {
        string start = Directory.CreateTempSubdirectory("cui-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(start, "docs"));
            File.WriteAllText(Path.Combine(start, "docs", "a.md"), "");
            File.WriteAllText(Path.Combine(start, "docs", "b.md"), "");
            (int code, string text) = Cui.Ask(k => k.Space().Down().Space().Enter(), "file", start, "--many");
            Assert.Equal(0, code);
            Assert.Equal([Path.Combine(start, "docs", "a.md"), Path.Combine(start, "docs", "b.md")], text.Split('\n'));
            Assert.Equal((0, Path.Combine(start, "docs", "b.md")), Cui.Ask(k => k.Type("docs").Enter().See("a.md").Type("b").Enter(), "file", start, "--walk"));
            Assert.Equal((0, Path.Combine(start, "docs")), Cui.Ask(k => k.Type("docs").Enter(), "folder", start, "--walk"));
        }
        finally
        {
            Directory.Delete(start, recursive: true);
        }
    }
}
