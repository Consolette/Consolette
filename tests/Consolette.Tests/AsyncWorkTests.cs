using Xunit;

namespace Consolette.Tests;

/// <summary>Work with "await" in everything that takes work.</summary>
public sealed class AsyncWorkTests
{
    [Fact]
    public async Task Capture_waits_for_the_work()
    {
        string text = await UI.Capture(async () =>
        {
            UI.Say("one");
            await Task.Delay(20);
            UI.Say("two");
        });
        Assert.Equal("one\ntwo\n", text.ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task Record_waits_for_the_work_and_the_console_is_free_again()
    {
        TextWriter before = Console.Out;
        Recording picture = await UI.Record(async () =>
        {
            await Task.Yield();
            UI.Say("from the library");
            Console.WriteLine("from the program");
        }, 40);
        Assert.Contains("from the library", picture.ToText(40));
        Assert.Contains("from the program", picture.ToText(40));
        Assert.Same(before, Console.Out);
    }

    [Fact]
    public async Task Test_plays_the_keys_for_work_with_await()
    {
        Recording shown = await UI.Test(async () =>
        {
            await Task.Yield();
            string name = UI.Ask("Name");
            await Task.Delay(10);
            UI.Say($"Hello {name}");
        }, keys => keys.Type("Ann").Enter());
        Assert.True(shown.Contains("Hello Ann"));
    }

    [Fact]
    public async Task WriteTo_and_a_screen_wait_too_and_the_caller_keeps_its_output()
    {
        var screen = new MemoryScreen(40, 5);
        UiOutput before = UI.Output;
        Task work = screen.Run(async () =>
        {
            await Task.Delay(20);
            UI.Say("later");
        });
        Assert.Same(before, UI.Output);
        await work;
        Assert.Equal("later", screen.Text);
    }

    [Fact]
    public async Task Errors_come_out()
    {
        await Assert.ThrowsAsync<IOException>(() => UI.Capture(async () =>
        {
            await Task.Yield();
            throw new IOException("later");
        }));
        // Before the first await they are thrown at once: nobody awaits work like this by accident.
        UiOutput before = UI.Output;
        Assert.IsType<IOException>(Caught(() => _ = UI.Capture(() => throw new IOException("at once"))));
        Assert.IsType<IOException>(Caught(() => _ = UI.Record(() => throw new IOException("at once"))));
        Assert.Same(before, UI.Output);
    }

    private static Exception? Caught(Action work)
    {
        try
        {
            work();
            return null;
        }
        catch (IOException error)
        {
            return error;
        }
    }

    [Fact]
    public async Task Several_recordings_at_the_same_time_stay_apart()
    {
        string[] texts = await Task.WhenAll(Enumerable.Range(0, 8).Select(async i => (await UI.Record(async () =>
        {
            for (int k = 0; k < 3; k++)
            {
                Console.WriteLine($"work {i}");
                await Task.Delay(5);
            }
        })).ToText(20)));
        for (int i = 0; i < 8; i++) Assert.Equal($"work {i}\nwork {i}\nwork {i}", texts[i].ReplaceLineEndings("\n").TrimEnd());
    }
}
