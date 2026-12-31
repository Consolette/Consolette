using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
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

    /// <summary>On a busy computer the program is over long before its lines are read. They are in the pipe, so none of them may be lost.</summary>
    [Fact]
    public async Task No_line_is_lost_when_they_are_read_late()
    {
        var heard = new List<string>();
        ProgramRun run = await ProgramRun.Do(Shell("echo one& echo two& echo three"), line =>
        {
            if (heard.Count == 0) Thread.Sleep(900);
            heard.Add(line.Trim());
        }, CancellationToken.None);
        Assert.Equal(["one", "two", "three"], heard);
        Assert.Equal(["one", "two", "three"], run.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()));
    }

    /// <summary>The same when another program goes on, which keeps the pipe open. Nobody waits for that one.</summary>
    [Fact]
    public async Task What_a_program_left_behind_is_not_waited_for()
    {
        var watch = Stopwatch.StartNew();
        var heard = new List<string>();
        ProcessStartInfo leaves = OperatingSystem.IsWindows() ? Shell("start /b ping -n 21 127.0.0.1 > nul& echo one& echo two& echo three")
            : new ProcessStartInfo("/bin/sh", ["-c", "sleep 20 & echo one; echo two; echo three"]);
        await ProgramRun.Do(leaves, line =>
        {
            if (heard.Count == 0) Thread.Sleep(900);
            heard.Add(line.Trim());
        }, CancellationToken.None);
        Assert.Equal(["one", "three", "two"], heard.Order());
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(15), $"it took {watch.Elapsed}");
    }

    /// <summary>Who cancels it has gone on already, and its last words would come at the wrong place.</summary>
    [Fact]
    public async Task A_cancelled_program_says_nothing_more()
    {
        using var stop = new CancellationTokenSource();
        int lines = 0;
        Task<ProgramRun> run = ProgramRun.Do(Shell(OperatingSystem.IsWindows() ? "for /l %i in (1,1,100000000) do @echo %i" : "while :; do echo line; done"), _ =>
        {
            if (Interlocked.Increment(ref lines) == 100) stop.Cancel();
        }, stop.Token);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run);
        int now = Volatile.Read(ref lines);
        await Task.Delay(300);
        Assert.InRange(Volatile.Read(ref lines), now, now + 1); // one can be on its way
    }

    /// <summary>Some programs begin their output with a mark that says "this is UTF-8". It is no letter.</summary>
    [Fact]
    public void A_mark_at_the_beginning_is_no_letter()
    {
        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "\uFEFFZoë 東京\n\uFEFFAnn\n");
            ProgramRun? run = null;
            Play(() => run = UI.Run("Asking", Shell($"{(OperatingSystem.IsWindows() ? "type" : "cat")} {file}")));
            Assert.Equal(["Zoë 東京", "\uFEFFAnn"], run!.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => l.Trim()));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Theory]
    [InlineData("a\nb\n", "a|b")]
    [InlineData("a\r\nb\r\n", "a|b")]
    [InlineData("a\rb\r", "a|b")]
    [InlineData("a\n\nb", "a||b")]
    [InlineData("a\r\n\r\nb", "a||b")]
    [InlineData("東\n京", "東|京")]
    [InlineData("", "")]
    public void Every_end_of_a_line_is_known(string text, string expected)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        for (int piece = 1; piece <= bytes.Length + 1; piece++) // a pipe can cut everywhere, also in a letter
        {
            var lines = new List<string>();
            var cutter = new LineCutter(Encoding.UTF8, lines.Add);
            for (int i = 0; i < bytes.Length; i += piece) cutter.Add(bytes.AsSpan(i, Math.Min(piece, bytes.Length - i)));
            cutter.End();
            Assert.Equal(expected, string.Join('|', lines));
        }
    }

    /// <summary>On Windows nobody says how the letters are written, and some programs write two bytes for each.</summary>
    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    public void The_first_bytes_can_say_how_the_letters_are_written(string name)
    {
        var letters = Encoding.GetEncoding(name);
        foreach (Encoding? known in new[] { null, Encoding.UTF8 })
        {
            var lines = new List<string>();
            var cutter = new LineCutter(known, lines.Add);
            byte[] bytes = [.. letters.GetPreamble(), .. letters.GetBytes("Zoë 東京\r\n\r\nAnn")];
            cutter.Add(bytes.AsSpan(0, 7)); // in the middle of a letter
            cutter.Add(bytes.AsSpan(7));
            cutter.End();
            Assert.Equal(["Zoë 東京", "", "Ann"], lines);
        }
    }

    /// <summary>
    /// On Windows a read from a pipe keeps its thread until something comes. The pool has one for every processor, so some programs at the same time took
    /// all of them, and everything else waited for seconds.
    /// </summary>
    [Fact]
    public async Task What_is_there_is_read_also_when_the_reader_has_not_begun()
    {
        if (!OperatingSystem.IsWindows()) return; // elsewhere everybody can read, and nobody has to ask a thread
        using var from = new AnonymousPipeServerStream(PipeDirection.In);
        var into = new AnonymousPipeClientStream(PipeDirection.Out, from.ClientSafePipeHandle);
        into.Write("one\ntwo\n"u8);
        var lines = new List<string>();
        var pipe = new ProgramPipe(from, new LineCutter(Encoding.UTF8, lines.Add));
        Task read = pipe.ReadNow();
        Assert.False(read.IsCompleted);
        var reader = new Thread(pipe.Listen);
        reader.Start();
        await read;
        Assert.Equal(["one", "two"], lines);

        // The end belongs to it too, with the last line that nobody has ended.
        into.Write("three"u8);
        into.Dispose();
        reader.Join();
        Assert.Equal(["one", "two", "three"], lines);
        Assert.True(pipe.IsOver);
        await pipe.ReadNow();
    }

    [Fact]
    public async Task On_Windows_reading_takes_no_thread_of_the_pool()
    {
        if (!OperatingSystem.IsWindows()) return; // elsewhere nothing waits there
        bool? ofThePool = null;
        ProgramRun run = await ProgramRun.Do(Shell("echo one"), _ => ofThePool = Thread.CurrentThread.IsThreadPoolThread, CancellationToken.None);
        Assert.Equal("one", run.Output.Trim());
        Assert.False(ofThePool);
    }

    /// <summary>The work of the program can have taken all threads of the pool, and the lines still come at once.</summary>
    [Fact]
    public async Task Lines_come_while_the_pool_is_busy()
    {
        ManualResetEvent heard = new(false), done = new(false); // some of the others still wait for it after this test
        try
        {
            for (int i = 0; i < 400; i++) ThreadPool.UnsafeQueueUserWorkItem(_ => done.WaitOne(), null);
            Task<ProgramRun> run = ProgramRun.Do(Shell("echo one"), _ => heard.Set(), CancellationToken.None);
            Assert.True(heard.WaitOne(TimeSpan.FromSeconds(20)), "the line does not come");
            done.Set();
            Assert.Equal("one", (await run).Output.Trim());
        }
        finally
        {
            done.Set();
        }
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
