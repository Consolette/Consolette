using Xunit;

namespace Consolette.Tests;

public sealed class GuideTests
{
    private static void Project(Guide g)
    {
        string name = g.Ask("Name");
        string kind = g.Select("Kind", ["Web", "Console"]);
        g.Say($"Making <b>{name}</>");
        g.Ok("4 files");
        g.End("Ready", $"cd {name}\ndotnet run {kind}");
    }

    [Fact]
    public void Everything_hangs_on_one_line()
    {
        bool done = false;
        Recording all = UI.Test(() => done = UI.Guide("Create a project", Project), keys => keys
            .Look(x => Assert.Equal("╭ Create a project\n│\n◆ Name", x.Text))
            .Type("shop").Enter()
            .Look(x => Assert.Equal("""
                ╭ Create a project
                │
                ├ ✓ Name          shop
                ◆ Kind
                │ ❯ Web
                │   Console
                │ ↑↓ move   Enter choose   Esc cancel   type to filter
                """, x.Text, ignoreLineEndingDifferences: true))
            .Down().Enter(), 60);
        Assert.True(done);
        Assert.Equal("""
            ╭ Create a project
            │
            ├ ✓ Name          shop
            ├ ✓ Kind          Console
            │ Making shop
            │ ✓ 4 files
            │
            ╰ Ready
              cd shop
              dotnet run Console
            """, all.Text, ignoreLineEndingDifferences: true);
    }

    [Fact]
    public void Esc_ends_it_with_the_words_of_the_program()
    {
        bool done = true;
        Recording all = UI.Test(() =>
        {
            done = new Guide("Delete").OnCancel("Nothing was deleted").Run(g =>
            {
                g.Ask("Name");
                Assert.Fail("the program goes on");
            });
            UI.Say("after");
        }, keys => keys.Type("ab").Escape());
        Assert.False(done);
        Assert.Equal("╭ Delete\n│\n├ ✗ Name          cancelled\n│\n╰ Nothing was deleted\nafter", all.Text);
    }

    [Fact]
    public void An_error_ends_the_line_and_goes_on_to_the_program()
    {
        Recording all = UI.Test(() =>
        {
            // The compiler takes this for work that waits. Nobody awaits it, and the error comes anyway.
            Action copy = () => UI.Guide("Copy", g => throw new IOException("The disk is full"));
            Assert.Throws<IOException>(copy);
            UI.Say("after");
        });
        Assert.Equal("╭ Copy\n│\n╰ The disk is full\nafter", all.Text);
    }

    [Fact]
    public void Other_parts_of_the_library_get_the_line_too()
    {
        Recording all = UI.Test(() => UI.Guide("Move", g =>
        {
            UI.Table(["A", "B"], [[1, 2]]);
            UI.Write("two\nlines");
            Assert.True(UI.Dialog("Sure?", "Text"));
            FormAnswers server = g.Ask(new Form("Server").Text("name", "Name").Confirm("ok", "Good?"));
            g.Part("Second part");
            UI.Ok(server.Text("name"));
        }), keys => keys.Enter().Type("web").Enter().Type("y").Enter().Enter(), 50);
        Assert.All(all.Text.Split('\n')[1..^1], row => Assert.Matches("^[│├]", row));
        Assert.Contains("│ two\n│ lines\n", all.Text);
        Assert.Contains("├ ✓ Sure?         Yes\n", all.Text);
        Assert.Contains("├ ✓ Server        web, Yes\n│\n│ Second part\n", all.Text);
        Assert.EndsWith("│ ✓ web\n│\n╰ Done", all.Text);
    }

    [Fact]
    public void Work_moves_on_the_line()
    {
        var screen = new MemoryScreen(50, 12);
        screen.Run(() => UI.Guide("Install", g =>
        {
            int files = g.Status("Loading", status =>
            {
                screen.Wait(0.3);
                Assert.Matches("│ . Loading", screen.Text);
                UI.Say("one line");
                screen.Wait(0.1);
                Assert.Matches("│ one line\n│ . Loading", screen.Text);
                screen.Resize(30, 12);
                screen.Wait(0.2);
                Assert.Matches("│ one line\n│ . Loading", screen.Text);
                return 4;
            });
            Assert.Equal(4, files);
            UI.Progress("Copy", 2, task =>
            {
                task.Advance();
                screen.Wait(0.3);
                Assert.Matches("│ . Copy", screen.Text);
                task.Advance();
            });
        }));
        Assert.Matches("""^╭ Install\n│\n│ one line\n│ ✓ Loading  .*\n│ ✓ Copy .*\n│\n╰ Done$""", screen.Text);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public async Task Work_that_waits_is_awaited()
    {
        var output = UiOutput.Record();
        UiOutput before = UI.Output;
        UI.Output = output;
        try
        {
            Assert.True(await UI.Guide("Load", async g =>
            {
                await Task.Delay(5);
                await g.Status("Reading", async _ => await Task.Delay(5));
                g.End("Ready");
            }));
            await Assert.ThrowsAsync<IOException>(() => UI.Guide("Load", async g =>
            {
                await Task.Yield();
                throw new IOException("gone");
            }));
        }
        finally
        {
            UI.Output = before;
        }

        Assert.Contains("│ ✓ Reading", output.Text);
        Assert.EndsWith("╭ Load\n│\n╰ gone\n", output.Text);
    }

    [Fact]
    public void A_pipe_gets_lines_that_are_easy_to_read()
    {
        string log = PipeTests.With("shop\nweb\n", () => Assert.True(UI.Guide("Create a project", Project)));
        Assert.Equal("""
            ╭ Create a project
            │
            ├ ✓ Name          shop
            ├ ✓ Kind          Web
            │ Making shop
            │ ✓ 4 files
            │
            ╰ Ready
              cd shop
              dotnet run Web

            """, log, ignoreLineEndingDifferences: true);
    }

    [Theory]
    [InlineData(1, 4)]
    [InlineData(8, 6)]
    [InlineData(14, 3)]
    [InlineData(30, 12)]
    [InlineData(200, 60)]
    public void Every_look_works_in_every_window(int width, int height)
    {
        foreach (GuideStyle style in GuideStyles.All)
        {
            UI.Test(() => Assert.True(UI.Guide("Create a project", Project, style)), keys => keys
                .Type("a long name with many words").Look(Fits).Enter().Down().Look(Fits).Enter(), width, height);
        }

        void Fits(Recording window) => Assert.True(window.Height <= height, $"{window.Height} rows of {height}");
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<GuideStyle>(typeof(GuideStyles), style =>
        UI.Test(() => UI.Guide("Create a project", Project, style), keys => keys.Type("shop").Enter().Enter(), 60));

    [Fact]
    public void A_full_screen_in_a_guide_has_the_whole_window()
    {
        Recording all = UI.Test(() => UI.Guide("One", g =>
        {
            UI.FullScreen(screen =>
            {
                screen.Show(new Pane("x").Expand());
                Assert.True(UI.Dialog("Sure?"));
                screen.ReadKey();
            });
            g.End("Ready");
        }), keys => keys.See("Sure?").Enter().Look(x => Assert.StartsWith("╭" + new string('─', 28) + "╮", x.Text)).Enter(), 30, 8);
        Assert.Equal("╭ One\n│\n╰ Ready", all.Text);
    }

    [Fact]
    public void Outside_of_a_guide_nothing_changes()
    {
        Recording all = UI.Test(() =>
        {
            UI.Guide("One", g => g.End("Ready"));
            UI.Ask("Name");
        }, keys => keys.Type("Ann").Enter());
        Assert.EndsWith("╰ Ready\n✓ Name  Ann", all.Text);
        Assert.Throws<InvalidOperationException>(() => new Guide("a").Say("b"));
    }

    // HttpClient throws this when a server does not answer in time.
    private static TaskCanceledException NoAnswer() => new("The server did not answer in 100 seconds");

    [Fact]
    public void Work_that_is_cancelled_is_an_error_and_not_Esc()
    {
        Recording all = UI.Test(() =>
        {
            Action<Guide> work = g =>
            {
                g.Say("Starting");
                throw NoAnswer();
            };
            Assert.Throws<TaskCanceledException>(() => UI.Guide("Download", work));
            UI.Say("after");
        });
        Assert.Equal("╭ Download\n│\n│ Starting\n│\n╰ The server did not answer in 100 seconds\nafter", all.Text);
    }

    [Fact]
    public void Work_that_waits_and_is_cancelled_is_an_error_too()
    {
        Recording all = UI.Test(() => Assert.Throws<TaskCanceledException>(() => UI.Guide("Download", async g =>
        {
            await Task.Yield();
            throw NoAnswer();
        }).GetAwaiter().GetResult()));
        Assert.Equal("╭ Download\n│\n╰ The server did not answer in 100 seconds", all.Text);
    }

    [Fact]
    public void A_question_whose_time_is_over_is_not_Esc()
    {
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        UI.Test(() =>
        {
            Action<Guide> work = g => new TextBox("Name").Ask(stop.Token);
            Assert.Throws<OperationCanceledException>(() => UI.Guide("Setup", work));
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Esc_and_Ctrl_C_end_work_that_waits(bool ctrlC)
    {
        Recording all = UI.Test(() => Assert.False(UI.Guide("Setup", async g =>
        {
            await Task.Yield();
            await new TextBox("Name").AskAsync();
            Assert.Fail("the program goes on");
        }).GetAwaiter().GetResult()), keys =>
        {
            if (ctrlC) keys.Press(ConsoleKey.C, with: ConsoleModifiers.Control);
            else keys.Escape();
        });
        Assert.EndsWith("╰ Cancelled", all.Text);
    }

    [Fact]
    public void Ctrl_C_in_a_pager_ends_the_guide()
    {
        string text = string.Join('\n', Enumerable.Range(1, 60));
        Recording all = UI.Test(() =>
        {
            Action<Guide> work = _ => new Pager(text).Show();
            Assert.False(UI.Guide("Read", work));
        }, keys => keys.Press(ConsoleKey.C, with: ConsoleModifiers.Control));
        Assert.EndsWith("╰ Cancelled", all.Text);
    }
}
