using System.Diagnostics;
using System.Net;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>How things that move end: with nothing to do, without a word, with something left behind, and what a pipe gets.</summary>
public sealed class MotionEndTests
{
    private static MemoryScreen Play(Action<MemoryScreen> work, MemoryScreen? screen = null)
    {
        screen ??= new MemoryScreen(60, 12);
        screen.Run(() => work(screen));
        return screen;
    }

    // ------------------------------------------------------------------ nothing to do

    [Fact]
    public void A_progress_over_an_empty_list_is_done()
    {
        string[] files = [];
        void Work(MemoryScreen screen) => UI.Progress("Copying", files.Length, task =>
        {
            foreach (string file in files) task.Note(file).Advance();
        });
        MemoryScreen terminal = Play(Work);
        Assert.Matches("^✓ Copying  ━+  100%  0 ms$", terminal.Text);
        Film.IsGivenBack(terminal);
        Film.Shows("▸ Copying\n✓ Copying in 0 ms", Play(Work, MemoryScreen.Pipe()));
    }

    [Fact]
    public async Task Work_that_waits_can_have_nothing_to_do_too()
    {
        var screen = MemoryScreen.Pipe();
        await screen.Run(() => UI.Progress("Copying", 0, async task => await Task.Yield()));
        Film.Shows("▸ Copying\n✓ Copying in 0 ms", screen);
    }

    [Fact]
    public void A_total_that_comes_later_counts() => Assert.Matches("^✓ Copying  ━+  100%", Play(screen => UI.Progress("Copying", 0, task =>
    {
        task.Max(2).Advance();
        screen.Wait(0.1);
        Assert.Contains("50%", screen.Text);
        task.Advance();
    })).Text);

    [Fact]
    public async Task An_empty_file_has_no_bytes()
    {
        string folder = Directory.CreateTempSubdirectory("consolette").FullName;
        try
        {
            using var client = new HttpClient(new Answer(() => new ByteArrayContent([])));
            var pipe = MemoryScreen.Pipe();
            string path = Path.Combine(folder, "empty.bin");
            await pipe.Run(() => UI.Download("https://example.com/empty.bin", path, client));
            Assert.Empty(await File.ReadAllBytesAsync(path));
            Film.Shows("▸ empty.bin\n✓ empty.bin: 0 B in 0 ms", pipe);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Theory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void An_end_that_is_no_number_is_not_known(double max)
    {
        var progress = new Progress();
        ProgressTask made = progress.Add("a", max), set = progress.Add("b", 5).Max(max);
        Assert.Null(made.Total);
        Assert.Null(set.Total);
        Assert.Equal(1, progress.Add("c", 5).Advance(double.NaN, Tone.Error).Advance(1, Tone.Error).Progress);
        Film.Shows("▸ Copying\n✓ Copying in 0.2 s", Play(screen => UI.Progress("Copying", 100, task =>
        {
            task.Max(max);
            screen.Wait(0.2);
        }), MemoryScreen.Pipe()));
    }

    // ------------------------------------------------------------------ a bar without an end

    [Fact]
    public void A_bar_that_is_full_becomes_a_line_before_the_next_text()
    {
        MemoryScreen screen = Play(screen =>
        {
            ProgressTask copy = UI.Progress("Copying", 3);
            for (int i = 0; i < 3; i++) copy.Advance();
            screen.Wait(0.1);
            UI.Ok("All files are copied");
            Film.IsGivenBack(screen); // nothing moves any more
            ProgressTask pack = UI.Progress("Packing", 3);
            screen.Wait(0.1);
            Assert.False(screen.CursorVisible);
            pack.Value(3);
            UI.Ok("All files are packed");
        });
        Assert.Matches("^✓ Copying  ━+  100%  0.1 s\n✓ All files are copied\n✓ Packing  ━+  100%  0.1 s\n✓ All files are packed$".Replace("0.1 s\n✓ All files are copied", "(0.1 s|0 ms)\n✓ All files are copied"), screen.Text);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void A_full_bar_can_still_say_something()
    {
        MemoryScreen screen = Play(screen =>
        {
            using ProgressTask copy = UI.Progress("Copying", 3);
            copy.Advance(3);
            screen.Wait(0.2);
            copy.Done("3 files");
        });
        Assert.Matches("^✓ Copying  ━+  100%  0 ms  3 files$", screen.Text);
    }

    [Fact]
    public void A_full_bar_that_gets_more_to_do_goes_on()
    {
        MemoryScreen screen = Play(screen =>
        {
            using ProgressTask copy = UI.Progress("Copying", 3);
            copy.Advance(3);
            copy.Max(4);
            UI.Say("a line");
            screen.Wait(0.1);
            Assert.Contains("75%", screen.Text);
            Assert.StartsWith("a line\n", screen.Text);
            copy.Advance();
        });
        Assert.Matches("^a line\n✓ Copying  ━+  100%", screen.Text);
    }

    [Fact]
    public void The_next_picture_and_a_question_stand_below_a_full_bar()
    {
        MemoryScreen screen = Play(screen =>
        {
            UI.Progress("Copying", 1).Advance();
            UI.Status("Packing", () => screen.Wait(0.1));
            UI.Progress("Sending", 1).Fail("no answer");
            var keys = new TestInputReader();
            keys.SendText("Ann");
            keys.SendEnter();
            new TextBox(keys).Label("Name").Ask();
        });
        Assert.Matches("^✓ Copying  .*\n✓ Packing  .*\n✗ Sending  no answer\n✓ Name  Ann$", screen.Text);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void A_full_bar_between_others_leaves_them_alone()
    {
        MemoryScreen screen = Play(screen => UI.Status("Working", () =>
        {
            ProgressTask copy = UI.Progress("Copying", 1);
            screen.Wait(0.1);
            copy.Advance();
            UI.Say("a line");
            screen.Wait(0.1);
            Assert.Matches("^✓ Copying  .*\na line\n. Working$", screen.Text);
        }));
        Assert.Matches("^✓ Copying  .*\na line\n✓ Working", screen.Text);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void A_task_that_is_used_after_its_end_changes_nothing()
    {
        MemoryScreen screen = Play(screen => UI.Status("Working", () =>
        {
            ProgressTask copy = UI.Progress("Copying", 1);
            copy.Advance();
            UI.Say("a line");
            copy.Advance().Note("again").Done("late");
            copy.Dispose();
            UI.Say("the next line");
            screen.Wait(0.1);
            Assert.Matches("^✓ Copying  .*\na line\nthe next line\n. Working$", screen.Text);
        }));
        Assert.Matches("^✓ Copying  .*\na line\nthe next line\n✓ Working", screen.Text);
        Film.IsGivenBack(screen);
    }

    // ------------------------------------------------------------------ the end of the program

    [Fact]
    public void Text_after_Ctrl_C_is_written_at_once()
    {
        var screen = new MemoryScreen(40, 10);
        screen.Run(() =>
        {
            using LiveStatus status = UI.Status("Working");
            screen.Wait(0.1);
            screen.Stage!.Rescue();
            UI.Say("The files are safe"); // from the handler of the program; no next picture comes
            Assert.Matches("^The files are safe\n. Working$", screen.Text);
            Assert.True(screen.CursorVisible);
            screen.Wait(1);
            Assert.False(screen.CursorVisible); // it went on
            UI.Say("next");
            screen.Wait(0.1);
            Assert.Matches("^The files are safe\nnext\n. Working$", screen.Text);
        });
    }

    [Fact]
    public void After_Ctrl_Z_nothing_is_drawn_until_the_shell_lets_it_go_on()
    {
        var screen = new MemoryScreen(40, 10);
        screen.Run(() =>
        {
            using LiveStatus status = UI.Status("Working");
            screen.Wait(0.1);
            screen.Stage!.Stop();
            Assert.True(screen.CursorVisible);
            string codes = screen.Codes;
            screen.Wait(3); // "fg" comes much later, and the text of the shell stands below the picture now
            UI.Say("next");
            Assert.Equal(codes, screen.Codes);
            screen.Stage.Continue(stopped: true);
            screen.Wait(0.1);
            Assert.False(screen.CursorVisible);
            Assert.Matches("\nnext\n. Working  0:03$", screen.Text);
        });
    }

    [Fact]
    public void Text_after_the_last_picture_stands_below_it()
    {
        var screen = new MemoryScreen(40, 10);
        screen.Run(() =>
        {
            LiveStatus status = UI.Status("Working");
            UI.Say("above");
            screen.Stage!.Rescue(ends: true);
            UI.Say("below");
            screen.Wait(2);
            Assert.Matches("^above\n. Working\nbelow$", screen.Text);
            Assert.True(screen.CursorVisible);
        });
    }

    [Fact]
    public void A_component_that_hangs_does_not_keep_the_program()
    {
        var screen = new MemoryScreen(40, 10);
        using var forever = new ManualResetEventSlim();
        bool hangs = false;
        var picture = new Hanging(() =>
        {
            if (hangs) forever.Wait();
            return "a picture";
        });
        screen.Run(() =>
        {
            using LiveArea live = UI.Live(picture);
            screen.Wait(0.1);
            hangs = true;
            var watch = Stopwatch.StartNew();
            screen.Stage!.Rescue(ends: true);
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(10), $"{watch.Elapsed}");
            Assert.True(screen.CursorVisible);
            Film.Shows("a picture", screen);
            hangs = false;
            forever.Set();
        });
    }

    private sealed class Hanging(Func<string> text) : UiPart
    {
        protected override UiComponent Build() => text();
    }

    // ------------------------------------------------------------------ a pipe

    [Fact]
    public void The_title_of_the_steps_is_the_first_line_in_a_pipe()
    {
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() => new TaskList().Title("Deploy 2.1.0").Add("Build", () => { }).Run());
        Film.Shows("Deploy 2.1.0\n▸ Build\n✓ Build in 0 ms", pipe);
    }

    [Fact]
    public void The_title_of_a_progress_is_the_first_line_in_a_pipe()
    {
        var pipe = MemoryScreen.Pipe();
        pipe.Run(() => UI.Progress(p =>
        {
            p.Title("Backup");
            p.Add("Copy", 1).Advance();
            p.Add("Pack", 1).Advance();
        }));
        Film.Shows("Backup\n▸ Copy\n✓ Copy in 0 ms\n▸ Pack\n✓ Pack in 0 ms", pipe);
    }

    // ------------------------------------------------------------------ other programs

    [Fact]
    public void A_program_that_leaves_another_one_behind_ends_when_it_ends_itself()
    {
        if (OperatingSystem.IsWindows()) return; // its shell cannot leave a program behind in one line
        var watch = Stopwatch.StartNew();
        ProgramRun? run = null;
        Play(_ => run = UI.Run("Start", "sh", "-c", "sleep 40 & echo started; echo $!"));
        TimeSpan took = watch.Elapsed;
        string[] lines = run!.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        using Process left = Process.GetProcessById(int.Parse(lines[1]));
        Assert.False(left.HasExited); // it goes on
        left.Kill();
        Assert.True(took < TimeSpan.FromSeconds(30), $"{took}");
        Assert.True(run.Ok);
        Assert.Equal("started", lines[0]);
    }

    [Fact]
    public void The_whole_output_of_a_program_is_there()
    {
        if (OperatingSystem.IsWindows()) return;
        ProgramRun? run = null;
        Play(_ => run = UI.Run("Many", "sh", "-c", "i=0; while [ $i -lt 5000 ]; do echo line $i; i=$((i+1)); done; echo last 1>&2"));
        Assert.Equal(5000, run!.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.Equal("last", run.Errors.Trim());
    }

    [Fact]
    public void A_folder_that_does_not_exist_is_named()
    {
        ProgramRun? run = null;
        string folder = Path.Combine(Path.GetTempPath(), "there-is-no-such-folder");
        MemoryScreen screen = Play(_ => run = UI.Run("Listing", new ProcessStartInfo("dotnet", "--version") { WorkingDirectory = folder }), new MemoryScreen(200, 8));
        Assert.Equal(126, run!.Code);
        Film.Shows($"✗ Listing  0 ms\n  There is no folder \"{folder}\"", screen);
        var list = new TaskList().Add("Build", step => step.Run(new ProcessStartInfo("dotnet") { WorkingDirectory = folder }));
        Play(_ => list.Run());
        Assert.Equal($"There is no folder \"{folder}\"", list.Error!.Message);
    }

    // ------------------------------------------------------------------ a download

    [Fact]
    public async Task A_download_whose_file_went_away_at_Ctrl_C_goes_on_when_the_program_does()
    {
        if (OperatingSystem.IsWindows()) return; // an open file cannot go away there
        string folder = Directory.CreateTempSubdirectory("consolette").FullName;
        try
        {
            string path = Path.Combine(folder, "tool.zip");
            byte[] bytes = [.. Enumerable.Range(0, 200_000).Select(i => (byte)(i % 251))];
            using var client = new HttpClient(new Answer(() => new StreamContent(new Interrupted(bytes, () => File.Delete(path + ".part")))));
            var screen = new MemoryScreen(70, 5);
            await screen.Run(() => UI.Download("https://example.com/tool.zip", path, client));
            Assert.Equal(bytes, await File.ReadAllBytesAsync(path));
            Assert.Equal([path], Directory.GetFiles(folder));
            Assert.StartsWith("✓ tool.zip", screen.Text);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class Answer(Func<HttpContent> content) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = content() });
    }

    /// <summary>Something happens after the first half.</summary>
    private sealed class Interrupted(byte[] bytes, Action happens) : MemoryStream(bytes)
    {
        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (Position > 0) happens();
            return await base.ReadAsync(buffer, cancellationToken);
        }
    }

    // ------------------------------------------------------------------ keys of a full screen

    [Fact]
    public async Task A_key_can_be_waited_for_without_an_end()
    {
        using var keys = new SlowKeys();
        ConsoleKeyInfo? got = null;
        await Task.Run(() => UI.WriteTo(UiOutput.Terminal(Stream.Null, keys), () => UI.FullScreen(screen =>
        {
            screen.Show("page");
            got = screen.ReadKey(Timeout.InfiniteTimeSpan);
        }))).WaitAsync(TimeSpan.FromSeconds(30));
        Assert.Equal('x', got?.KeyChar);
    }

    [Fact]
    public void A_question_and_a_message_can_wait_without_an_end_too()
    {
        var keys = new TestInputReader();
        keys.SendText("Ann");
        keys.SendEnter();
        Assert.Equal("Ann", new TextBox("Name", keys).Default("nobody").Timeout(Timeout.InfiniteTimeSpan).Ask());
        Play(screen => UI.Status("Working", () =>
        {
            UI.Toast(new Toast("offline").Stays(Timeout.InfiniteTimeSpan));
            screen.Wait(30);
            Assert.Contains("offline", screen.Text);
        }));
    }

    /// <summary>A key that comes after a moment.</summary>
    private sealed class SlowKeys : MemoryStream
    {
        private bool _pressed;

        public override int Read(Span<byte> buffer)
        {
            Thread.Sleep(_pressed ? 5000 : 200);
            if (_pressed) return 0;
            _pressed = true;
            buffer[0] = (byte)'x';
            return 1;
        }

        public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            await Task.Yield();
            return Read(buffer.Span);
        }
    }
}
