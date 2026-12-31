using System.Diagnostics;
using Xunit;

namespace Consolette.Tests;

/// <summary>Other programs. They are lines for the shell of the system, so that they are there on every computer.</summary>
public sealed class ProgramRunTests
{
    private static ProcessStartInfo Shell(string line) => OperatingSystem.IsWindows()
        ? new ProcessStartInfo("cmd.exe", ["/d", "/c", line])
        : new ProcessStartInfo("/bin/sh", ["-c", line.Replace("& ", "; ", StringComparison.Ordinal)]);

    private static MemoryScreen Play(Action work)
    {
        var screen = new MemoryScreen(50, 12);
        screen.Run(work);
        Film.IsGivenBack(screen);
        return screen;
    }

    [Fact]
    public void After_success_one_line_stays()
    {
        ProgramRun? run = null;
        MemoryScreen screen = Play(() => run = UI.Run("Installing", Shell("echo one& echo two")));
        Assert.True(run!.Ok);
        Assert.Equal(0, run.Code);
        Assert.Equal(["one", "two"], run.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()));
        Film.Shows("✓ Installing  0 ms", screen);
    }

    [Fact]
    public void After_an_error_the_whole_output_is_shown()
    {
        ProgramRun? run = null;
        MemoryScreen screen = Play(() => run = UI.Run("Installing", Shell("echo one& echo two& exit 3")));
        Assert.False(run!.Ok);
        Assert.Equal(3, run.Code);
        Film.Shows("✗ Installing  code 3  0 ms\n  one\n  two", screen);
    }

    [Fact]
    public void Errors_have_a_text_of_their_own()
    {
        ProgramRun? run = null;
        Play(() => run = UI.Run("Installing", Shell("echo bad 1>&2& exit 1")));
        Assert.Equal("bad", run!.Errors.Trim());
        Assert.Equal("", run.Output);
    }

    /// <summary>On Windows one program writes UTF-8, the next one the letters of an old console, and they can come through the same pipe.</summary>
    [Fact]
    public void Letters_of_every_program_arrive()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "Zoë 東京\n");
            ProgramRun? run = null;
            Play(() => run = UI.Run("Asking", Shell($"{(OperatingSystem.IsWindows() ? "type" : "cat")} {file}& echo Zoë")));
            Assert.Equal(["Zoë 東京", "Zoë"], run!.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void A_program_that_does_not_exist_is_no_exception()
    {
        ProgramRun? run = null;
        MemoryScreen screen = Play(() => run = UI.Run("Installing", "there-is-no-such-program", "x"));
        Assert.Equal(127, run!.Code);
        Film.Shows("✗ Installing  0 ms\n  There is no program \"there-is-no-such-program\"", screen);
    }

    [Fact]
    public void A_step_fails_with_the_program()
    {
        var list = new TaskList().Add("Build", step => step.Run(Shell("echo a.cs& exit 2"))).Add("Pack", () => { });
        MemoryScreen screen = Play(() => Assert.False(list.Run()));
        Assert.Contains("ended with code 2", list.Error!.Message);
        Assert.Contains("ended with code 2\n  a.cs\n– Pack", screen.Text);
    }

    [Fact]
    public async Task A_cancelled_program_is_ended()
    {
        using var stop = new CancellationTokenSource();
        var watch = Stopwatch.StartNew();
        var screen = new MemoryScreen();
        Task work = screen.Run(async () => await UI.RunAsync("Waiting", Shell("ping -n 30 127.0.0.1 >nul 2>&1 || sleep 30"), stop.Token));
        stop.CancelAfter(200);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => work);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(20), $"it took {watch.Elapsed}");
        Film.IsGivenBack(screen);
    }

    /// <summary>
    /// On Windows a read from a pipe keeps its thread until something comes. The pool has one for every processor, so some programs at the same time took
    /// all of them, and everything else waited for seconds.
    /// </summary>
    [Fact]
    public async Task On_Windows_reading_takes_no_thread_of_the_pool()
    {
        if (!OperatingSystem.IsWindows()) return; // elsewhere nothing waits there
        bool? ofThePool = null;
        ProgramRun run = await ProgramRun.Do(Shell("echo one"), _ => ofThePool = Thread.CurrentThread.IsThreadPoolThread, CancellationToken.None);
        Assert.Equal("one", run.Output.Trim());
        Assert.False(ofThePool);
    }

    [Fact]
    public void Lines_of_the_work_stand_below_a_status()
    {
        MemoryScreen? shown = null;
        MemoryScreen screen = Play(() =>
        {
            shown = (MemoryScreen)UI.Output;
            using LiveStatus status = UI.Status("Building");
            for (int i = 1; i <= 7; i++) status.Log($"\x1b[32mfile {i}\x1b[0m");
            shown.Wait(0.1);
            Assert.EndsWith("Building\n  file 3\n  file 4\n  file 5\n  file 6\n  file 7", shown.Text);
            status.Ok("Built");
        });
        Film.Shows("✓ Built  0.1 s", screen);
    }

    [Fact]
    public void A_pipe_gets_the_output_only_after_an_error()
    {
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() =>
        {
            UI.Run("Good", Shell("echo one"));
            UI.Run("Bad", Shell("echo two& exit 1"));
        });
        Film.Shows("▸ Good\n✓ Good  0 ms\n▸ Bad\n✗ Bad  code 1  0 ms\n  two", pipe);
    }

    [Fact]
    public void A_program_that_writes_over_its_line_shows_the_last_text()
    {
        var log = new OutputLog();
        log.Add("10%\r20%\r30%\r\nnext\n");
        Assert.Equal(["30%", "next"], log.Tail(5, 40, UiThemes.Classic).ConvertAll(row => string.Concat(row.Select(piece => piece.Text))));
    }
}
