using Xunit;

namespace Consolette.Tests;

public sealed class LiveStatusTests
{
    private static MemoryScreen Play(Action<MemoryScreen> work, int width = 50, int height = 10)
    {
        var screen = new MemoryScreen(width, height);
        screen.Run(() => work(screen));
        return screen;
    }

    [Fact]
    public void It_moves_and_ends_with_one_line()
    {
        MemoryScreen screen = Play(s =>
        {
            using LiveStatus status = UI.Status("Connecting");
            s.Wait(0.5);
            Film.Shows("⠦ Connecting", s);
            status.Text("Loading");
            s.Wait(2.7);
            Film.Shows("⠋ Loading  0:03", s);
            status.Ok("Connected");
        });
        Film.Shows("✓ Connected  3.2 s", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public void A_new_text_begins_the_next_step()
    {
        MemoryScreen screen = Play(s =>
        {
            using LiveStatus status = UI.Status("One");
            status.Ok();
            status.Text("Two");
            s.Wait(1);
            status.Warn("Two is slow");
            status.Text("Three").ShowTime(false);
            status.Error("Three is broken");
        });
        Film.Shows("✓ One  0 ms\n! Two is slow  1.0 s\n✗ Three is broken", screen);
    }

    [Fact]
    public void Work_gives_its_result_back()
    {
        MemoryScreen screen = Play(s => Assert.Equal(12, UI.Status("Reading", () =>
        {
            s.Wait(0.5);
            return 12;
        })));
        Film.Shows("✓ Reading  0.5 s", screen);
    }

    [Fact]
    public void Work_that_says_how_it_went_keeps_the_word()
    {
        MemoryScreen screen = Play(_ => UI.Status("Reading", status => status.Warn("Nothing to read")));
        Film.Shows("! Nothing to read  0 ms", screen);
    }

    [Fact]
    public void An_error_is_shown_and_thrown()
    {
        MemoryScreen screen = Play(_ => Assert.Throws<IOException>(() => UI.Status("Reading", new Action(() => throw new IOException("no such file")))));
        Film.Shows("✗ Reading: no such file  0 ms", screen);
        Film.IsGivenBack(screen);
    }

    [Fact]
    public async Task Async_work_gives_its_result_back()
    {
        var pipe = MemoryScreen.Pipe();
        Task<string>? work = null;
        await pipe.Run(() => work = UI.Status("Reading", async status =>
        {
            await Task.Yield();
            status.Text("Reading more");
            return "text";
        }));
        Assert.Equal("text", await work!);
        Film.Shows("▸ Reading\n▸ Reading more\n✓ Reading more  0 ms", pipe);
        Assert.DoesNotContain('\x1b', pipe.Codes);
    }

    [Fact]
    public void Without_a_word_nothing_stays()
    {
        MemoryScreen screen = Play(s =>
        {
            using (UI.Status("Thinking")) s.Wait(1);
            UI.Say("after");
        });
        Film.Shows("after", screen);
        Film.IsGivenBack(screen);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(12)]
    [InlineData(4)]
    [InlineData(1)]
    public void A_long_text_wraps_and_leaves_nothing_behind(int width)
    {
        MemoryScreen screen = Play(s =>
        {
            using LiveStatus status = UI.Status("Loading the tables of the very large database 語");
            s.Wait(3);
            Assert.All(s.Text.Split('\n'), row => Assert.True(CharacterWidth.Width(row) <= width));
        }, width, height: 60);
        Film.Shows("", screen);
    }

    [Fact]
    public void Lines_go_above_in_their_order()
    {
        MemoryScreen screen = Play(s =>
        {
            using LiveStatus status = UI.Status("Working");
            status.Say($"<b>one</>");
            string name = "<b>";
            status.Say($"two {name}");
            UI.Warn("three");
            s.Wait(0.1);
            Assert.StartsWith("one\ntwo <b>\n", s.Text);
            Assert.EndsWith("⠙ Working", s.Text);
        });
        Assert.DoesNotContain("Working", screen.Text);
    }
}
