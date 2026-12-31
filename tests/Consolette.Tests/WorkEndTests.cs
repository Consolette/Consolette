using Xunit;

namespace Consolette.Tests;

/// <summary>What stays when the work is over: in a terminal, in a pipe and without colors.</summary>
public sealed class WorkEndTests
{
    private const string Reason = "cannot write /var/lib/shop/images/app.tar.gz: no space left on the device, 48 MB are missing";

    private static MemoryScreen Play(Action<MemoryScreen> work, int width = 60, int height = 12) => Play(work, new MemoryScreen(width, height));

    private static MemoryScreen Play(Action<MemoryScreen> work, MemoryScreen screen)
    {
        screen.Run(() => work(screen));
        return screen;
    }

    // ------------------------------------------------------------------ the lines for a pipe

    [Fact]
    public void Bars_begin_in_the_order_in_which_they_were_added() => Film.Shows("""
        ▸ first
        ▸ second
        ✓ first in 0 ms
        ✓ second in 0 ms
        """, Play(_ => UI.Progress(p =>
    {
        ProgressTask first = p.Add("first", 10), second = p.Add("second", 10);
        first.Advance(10);
        second.Advance(10);
    }), MemoryScreen.Pipe()));

    [Fact]
    public void Slow_bars_begin_in_their_order_too() => Film.Shows("""
        ▸ one
        ▸ two
        ▸ three
        ✓ three in 0.3 s
        ✓ one in 0.3 s
        ✓ two in 0.3 s
        """, Play(pipe => UI.Progress(p =>
    {
        ProgressTask one = p.Add("one", 2), two = p.Add("two", 2), three = p.Add("three", 2);
        one.Advance();
        pipe.Wait(0.3);
        three.Done();
        one.Done();
        two.Done();
    }), MemoryScreen.Pipe()));

    [Fact]
    public void Only_what_did_not_begin_has_no_line_for_the_begin() => Film.Shows("""
        ▸ Copy
        ▸ images
        ▸ Check
        ✗ Check: no answer in 0 ms
        – Sign: skipped, no key
        ✓ images in 0 ms
        ✓ Copy in 0 ms
        – Later: stopped at 0% in 0 ms
        """, Play(_ => UI.Progress(p =>
    {
        ProgressTask copy = p.Add("Copy"), images = copy.Add("images", 4);
        p.Add("Later", 5).Later();
        p.Add("Check", 2).Fail("no answer");
        p.Add("Sign", 1).Skip("no key");
        images.Done();
    }), MemoryScreen.Pipe()));

    [Fact]
    public void Every_task_has_its_own_moment_to_say_that_it_begins_later() => Film.Shows("""
        ▸ Copy
        – Sign: skipped, no key
        ✓ Copy in 0.2 s
        """, Play(pipe => UI.Progress(p =>
    {
        ProgressTask copy = p.Add("Copy");
        pipe.Wait(0.09);
        ProgressTask sign = p.Add("Sign", 1);
        pipe.Wait(0.02); // the moment of "Copy" is over
        OnAnotherThread(() => copy.Note("a.txt").Note("")); // and it has news
        sign.Later();
        pipe.Wait(0.1);
        sign.Skip("no key");
        copy.Done();
    }), MemoryScreen.Pipe()));

    [Theory]
    [InlineData(0.4, "– Sign: skipped, no key")]
    [InlineData(0.5, "▸ Sign\n– Sign: skipped, no key")] // it does not wait forever
    public void A_thread_that_still_works_has_more_time_to_say_that_its_task_begins_later(double seconds, string shown) => Film.Shows(shown, Play(pipe => UI.Progress(p =>
    {
        ProgressTask? sign = null;
        bool goesOn = false;
        var busy = new Thread(() =>
        {
            Volatile.Write(ref sign, p.Add("Sign", 1));
            while (!Volatile.Read(ref goesOn)) Thread.SpinWait(50);
            sign!.Later();
        });
        busy.Start();
        while (Volatile.Read(ref sign) is null) Thread.Sleep(1);
        pipe.Wait(seconds);
        Volatile.Write(ref goesOn, true);
        busy.Join();
        sign!.Skip("no key");
    }), MemoryScreen.Pipe()));

    [Fact]
    public void An_end_on_another_thread_comes_after_everything_that_began_before_it() => Film.Shows("""
        ▸ Copy
        ▸ Check
        ✓ Copy in 0 ms
        ✓ Check in 0 ms
        """, Play(_ => UI.Progress(p =>
    {
        ProgressTask copy = p.Add("Copy"), check = p.Add("Check");
        OnAnotherThread(() => copy.Done());
        check.Done();
    }), MemoryScreen.Pipe()));

    private static void OnAnotherThread(Action work)
    {
        var other = new Thread(() => work());
        other.Start();
        other.Join();
    }

    [Fact]
    public void A_pipe_says_every_try_and_the_text_of_a_step()
    {
        int tries = 0;
        void Work(MemoryScreen screen) => new TaskList().Add("Migrate", step =>
        {
            step.Text("12 tables");
            if (++tries < 3) throw new IOException($"locked {tries}\nby another program");
        }).Retry(3).Run();
        Film.Shows("""
            ▸ Migrate
            ! Migrate: try 1 of 4: locked 1
            ! Migrate: try 2 of 4: locked 2
            ✓ Migrate: 12 tables, 3rd try in 0 ms
            """, Play(Work, MemoryScreen.Pipe()));
        tries = 0;
        Film.Shows("✓ Migrate  0 ms  12 tables, 3rd try", Play(Work));
    }

    // ------------------------------------------------------------------ why a bar failed

    private static void Upload(MemoryScreen screen) => UI.Progress(p =>
    {
        p.Add("app", 100).Advance(30).Fail(Reason).Log("the last line");
        p.Add("db", 100).Fail("no answer");
        ProgressTask web = p.Add("web", 100);
        screen.Wait(0.1);
        Assert.Equal(4, screen.Text.Split('\n').Length); // one row for every bar, and one for the output
        Assert.StartsWith("✗ app  cannot write", screen.Text);
        web.Advance(100);
    });

    [Fact]
    public void The_whole_reason_stays()
    {
        Film.Shows("""
            ✗ app  ━━━━━━━━━━━━────────────────────────────   30%  0 ms
              cannot write /var/lib/shop/images/app.tar.gz: no space
              left on the device, 48 MB are missing
              the last line
            ✗ db   no answer
            ✓ web  ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━  100%  0.1 s
            """, Play(Upload));
        Assert.StartsWith("✗ app  " + Reason + "\n", Play(Upload, width: 100).Text);
    }

    [Theory]
    [InlineData(40)]
    [InlineData(20)]
    [InlineData(11)]
    public void The_whole_reason_stays_in_a_narrow_window_too(int width)
    {
        var progress = new Progress(new MemoryScreen().Clock);
        progress.Add("app", 100).Fail(Reason);
        string text = progress.ToText(width);
        Assert.All(text.Split('\n'), row => Assert.True(CharacterWidth.Width(row) <= width, row));
        Assert.Contains(Reason.Replace(" ", ""), text.Replace("\n", "").Replace(" ", ""));
    }

    [Fact]
    public void A_picture_that_moves_somewhere_else_keeps_one_row()
    {
        var progress = new Progress(new MemoryScreen().Clock);
        progress.Add("app", 100).Fail(Reason);
        MemoryScreen screen = Play(s => UI.Live(progress, () =>
        {
            s.Wait(0.1);
            Assert.Single(s.Text.Split('\n'));
        }));
        Assert.EndsWith("48 MB are missing", screen.Text);
    }

    // ------------------------------------------------------------------ columns

    [Fact]
    public void Own_columns_say_how_it_ended()
    {
        MemoryScreen screen = Play(s => UI.Progress(p =>
        {
            p.Columns(c => c.Name().Bar().Count());
            ProgressTask app = p.Add("app", 4), web = p.Add("web", 4);
            app.Advance();
            s.Wait(0.3);
            Assert.StartsWith("app  ━", s.Text);
            web.Fail("no answer");
            s.Wait(0.3);
            Assert.StartsWith("  app  ━", s.Text); // the names stay below each other
            Assert.EndsWith("\n✗ web  no answer", s.Text);
            app.Done();
        }), new MemoryScreen(40, 10, ColorMode.None));
        Film.Shows("✓ app  ━━━━━━━━━━━━━━━━━━━━━━━━━  4 of 4\n✗ web  no answer", screen);
    }

    [Fact]
    public void A_sign_of_the_user_stays_the_only_one()
    {
        var progress = new Progress(new MemoryScreen().Clock).Columns(c => c.Name().Spinner());
        progress.Add("app", 1).Done();
        Shown.Is("app  ✓", progress);
    }

    [Fact]
    public void One_word_shows_sizes()
    {
        MemoryScreen screen = Play(s => UI.Progress(p =>
        {
            ProgressTask image = p.Bytes().Add("app image", 48_200_000).Note("layer 3");
            for (int i = 0; i < 4; i++)
            {
                s.Wait(1);
                image.Advance(4_820_000);
            }

            s.Wait(0.3);
            Film.Shows("⠸ app image  ━━━━━━━━━━━━━────────────────────   40%  19.3 of 48.2 MB   4.8 MB/s  0:06 left  layer 3", s);
            image.Done();
        }), width: 100);
        Film.Shows("✓ app image  ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━  100%  48.2 MB  11.2 MB/s  4.3 s  layer 3", screen);
    }

    // ------------------------------------------------------------------ a status

    [Fact]
    public void A_status_ends_with_its_first_text_and_the_whole_time()
    {
        static void Work(MemoryScreen screen) => UI.Status("Restoring packages", status =>
        {
            screen.Wait(0.5);
            status.Text("Cleaning up");
            screen.Wait(0.1);
        });
        Film.Shows("✓ Restoring packages  0.6 s", Play(Work));
        Film.Shows("▸ Restoring packages\n▸ Cleaning up\n✓ Restoring packages  0.6 s", Play(Work, MemoryScreen.Pipe()));
    }

    [Fact]
    public void An_error_names_the_text_of_its_moment() => Film.Shows("✗ Cleaning up: locked  0 ms", Play(_ =>
        Assert.Throws<IOException>(() => UI.Status("Restoring packages", new Action<LiveStatus>(status =>
        {
            status.Text("Cleaning up");
            throw new IOException("locked");
        })))));

    [Fact]
    public void Every_step_of_a_status_has_its_own_first_text() => Film.Shows("✓ One  0 ms\n✓ Two  0 ms", Play(_ => UI.Status("One", status =>
    {
        status.Ok();
        status.Text("Two").Text("Two is nearly done");
    })));

    [Fact]
    public void A_status_can_leave_nothing()
    {
        static void Work(MemoryScreen screen)
        {
            UI.Status("Loading", status =>
            {
                status.LeaveNothing();
                screen.Wait(0.1);
            });
            Assert.Throws<IOException>(() => UI.Status("Loading", new Action<LiveStatus>(status =>
            {
                status.LeaveNothing();
                throw new IOException("locked");
            })));
            UI.Status("Loading", status => status.LeaveNothing().Warn("2 files are old"));
            UI.Say("after");
        }

        MemoryScreen screen = Play(Work);
        Film.Shows("! 2 files are old  0 ms\nafter", screen);
        Film.IsGivenBack(screen);
        Assert.StartsWith("▸ Loading\n✓ Loading  0.1 s\n", Play(Work, MemoryScreen.Pipe()).Text); // there every line stays, as of a progress
    }

    // ------------------------------------------------------------------ a list that is cancelled

    [Fact]
    public async Task A_cancelled_step_does_not_try_again()
    {
        using var stop = new CancellationTokenSource();
        int tries = 0;
        var pipe = MemoryScreen.Pipe();
        Task<bool>? run = null;
        TaskList list = new TaskList().Add("Upload", () =>
        {
            tries++;
            throw new IOException("no answer");
        }).Retry(3, wait: TimeSpan.FromSeconds(5));
        pipe.Run(() => { run = list.RunAsync(stop.Token); });
        for (int i = 0; i < 10_000 && !pipe.Text.Contains("try 1 of 4"); i++) await Task.Delay(1);
        await stop.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run!).WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(1, tries);
        Film.Shows("▸ Upload\n! Upload: try 1 of 4: no answer\n– Upload: stopped in 0 ms", pipe);
    }

    [Fact]
    public void A_step_that_is_asked_to_stop_says_so()
    {
        using var stop = new CancellationTokenSource();
        var undone = new List<string>();
        MemoryScreen screen = Play(s =>
        {
            var error = Assert.ThrowsAny<OperationCanceledException>(() => new TaskList()
                .Add("Copy", () => { }).Undo(() => undone.Add("copy"))
                .Add("Publish", step =>
                {
                    step.Text("12 of 40");
                    stop.Cancel();
                    s.Wait(0.1);
                    Assert.EndsWith("Publish         stopping", s.Text);
                }).Undo(() => undone.Add("publish"))
                .Run(stop.Token));
            Assert.Equal(stop.Token, error.CancellationToken);
        });
        Assert.Equal(["publish", "copy"], undone);
        Film.Shows("– Copy     taken back\n– Publish  taken back", screen);
    }
}
