using System.Text;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>The title of the window. How it comes back at the end of a real program is in tests/terminal/state_check.py.</summary>
public sealed class WindowTitleTests
{
    private const string Keep = "\e[22;0t", GiveBack = "\e]0;\a\e[23;0t";

    private static string Title(string text) => $"\e]0;{text}\a";

    /// <summary>Everything that this writes into a window.</summary>
    private static string Codes(Action<MemoryScreen> work, MemoryScreen? screen = null)
    {
        screen ??= new MemoryScreen(50, 8);
        screen.Run(() => work(screen));
        return screen.Codes;
    }

    [Fact]
    public void The_old_title_is_kept_first_and_comes_back()
    {
        var screen = new MemoryScreen(50, 8);
        screen.Run(() =>
        {
            Assert.Null(UI.WindowTitle);
            int percent = 40;
            UI.WindowTitle = $"Backup <b>{percent}%</>";
            Assert.Equal("Backup 40%", UI.WindowTitle!.PlainText);
            Assert.Equal("Backup 40%", screen.WindowTitle);
            screen.Wait(1);
            UI.WindowTitle = "Backup 50%";
            UI.WindowTitle = null;
            Assert.Null(UI.WindowTitle);
            Assert.Null(screen.WindowTitle);
            UI.WindowTitle = null; // it is back already
        });
        Assert.Equal(Keep + Title("Backup 40%") + Title("Backup 50%") + GiveBack, screen.Codes);
        Assert.Equal("", screen.Text);
    }

    [Fact]
    public void After_that_a_new_one_keeps_the_old_one_again() => Assert.Equal(Keep + Title("One") + GiveBack + Keep + Title("Two"), Codes(screen =>
    {
        UI.WindowTitle = "One";
        UI.WindowTitle = null;
        screen.Wait(1);
        UI.WindowTitle = "Two";
    }));

    [Fact]
    public void Only_what_is_new_is_written() => Assert.Equal(Keep + Title("Backup"), Codes(screen =>
    {
        for (int i = 0; i < 5; i++)
        {
            UI.WindowTitle = "Backup";
            screen.Wait(1);
        }
    }));

    [Fact]
    public void Many_titles_in_a_short_time_are_the_first_and_the_last_one()
    {
        var screen = new MemoryScreen(50, 8);
        Assert.Equal(Keep + Title("File 1") + Title("File 1000"), Codes(_ =>
        {
            for (int i = 1; i <= 1000; i++) UI.WindowTitle = $"File {i}";
            Assert.Equal("File 1", screen.WindowTitle);
            screen.Wait(0.1); // nobody has to set it again
        }, screen));
    }

    /// <summary>On a busy computer a timer rings late, and the program can be over before that.</summary>
    [Fact]
    public void A_title_after_the_pause_waits_for_no_timer()
    {
        var screen = new MemoryScreen(50, 8);
        Assert.Equal(Keep + Title("Shop 40%") + Title("Shop 100%"), Codes(_ =>
        {
            UI.WindowTitle = "Shop 40%";
            ((HandClock)screen.Clock).Move(TimeSpan.FromMilliseconds(100).Ticks); // the time passes, and nothing rings
            UI.WindowTitle = "Shop 100%";
            Assert.Equal("Shop 100%", screen.WindowTitle);
        }, screen));
    }

    [Theory]
    [InlineData("one\ntwo\tthree", "one two three")]
    [InlineData("\e[31mred\e[0m \e]0;other\a text", "red  text")]
    [InlineData("東京 👩‍💻", "東京 👩‍💻")]
    [InlineData("a;b", "a;b")]
    public void A_text_cannot_break_the_code(string text, string expected) => Assert.Equal(Keep + Title(expected), Codes(_ => UI.WindowTitle = text));

    [Theory]
    [InlineData("")]
    [InlineData(" \n")]
    public void An_empty_title_is_none(string text) => Assert.Equal(Keep + Title("Backup") + GiveBack, Codes(_ =>
    {
        UI.WindowTitle = "Backup";
        UI.WindowTitle = text;
        Assert.Null(UI.WindowTitle);
    }));

    [Fact]
    public void A_long_title_ends_with_a_whole_sign()
    {
        string text = string.Concat(Enumerable.Repeat("👩‍💻", 200)), codes = Codes(_ => UI.WindowTitle = text);
        string title = codes[(Keep.Length + 4)..^1];
        Assert.InRange(Encoding.UTF8.GetByteCount(title), 900, 1000);
        Assert.StartsWith(title, text);
        Assert.EndsWith("👩‍💻", title);
    }

    [Fact]
    public void Without_a_window_there_is_no_title()
    {
        Assert.Equal("", Codes(Try, MemoryScreen.Pipe()));
        Assert.Equal("", UI.Capture(() => Try(null)));
        UI.Plain = true;
        try
        {
            Assert.Equal("", Codes(Try));
        }
        finally
        {
            UI.Plain = false;
        }

        static void Try(MemoryScreen? screen)
        {
            UI.WindowTitle = "Backup";
            Assert.Null(UI.WindowTitle);
        }
    }

    [Fact]
    public void It_is_the_same_window_for_everything_that_lies_on_it()
    {
        var screen = new MemoryScreen(50, 8);
        var keys = new UiKeys(new MemoryOutput(50, 8, interactive: true), null).Type("Ann").Enter();
        UI.RunIn(screen, screen, keys, () =>
        {
            UI.WindowTitle = "Setup";
            UI.Guide("Setup", g =>
            {
                Assert.Equal("Setup", UI.WindowTitle!.PlainText);
                UI.WindowTitle = $"Setup for {g.Ask("Name")}";
            });
            Assert.Equal("Setup for Ann", UI.WindowTitle!.PlainText);
            UI.WriteTo(UI.Output.WithColors(ColorMode.None), () => UI.WindowTitle = "Without colors");
            Assert.Equal("Without colors", UI.WindowTitle!.PlainText);
        });
        screen.Wait(1);
        Assert.Equal("Without colors", screen.WindowTitle);
    }

    [Fact]
    public void A_picture_that_moves_does_not_mind_it()
    {
        var screen = new MemoryScreen(40, 8);
        screen.Run(() => UI.Progress("Copy", 10, task =>
        {
            for (int i = 1; i <= 10; i++)
            {
                task.Advance();
                UI.WindowTitle = $"Copy {i * 10}%";
                screen.Wait(0.5);
                Assert.Equal($"Copy {i * 10}%", screen.WindowTitle);
                Assert.Single(screen.Text.Split('\n'));
            }
        }));
    }

    [Fact]
    public void Another_program_may_change_it_in_a_pause() => Assert.EndsWith(Title("vi") + Title("Backup"), Codes(screen =>
    {
        UI.WindowTitle = "Backup";
        using (UI.Pause()) screen.WriteCodes(Title("vi"));
    }));

    [Fact]
    public void Everybody_at_a_connection_has_an_own_title()
    {
        MemoryStream ann = new(), evan = new();
        UiOutput first = UiOutput.Terminal(ann, Stream.Null), second = UiOutput.Terminal(evan, Stream.Null);
        UI.WriteTo(first, () => UI.WindowTitle = "Ann's shop");
        UI.WriteTo(second, () =>
        {
            Assert.Null(UI.WindowTitle);
            UI.WindowTitle = "Evan's shop";
        });
        UI.WriteTo(first, () => Assert.Equal("Ann's shop", UI.WindowTitle!.PlainText));
        Assert.Equal(Keep + Title("Ann's shop"), Encoding.UTF8.GetString(ann.ToArray()));
        Assert.Equal(Keep + Title("Evan's shop"), Encoding.UTF8.GetString(evan.ToArray()));
    }

    /// <summary>"kill" comes a moment after a new title, and the computer has no time for the thread that has just written it.</summary>
    [Fact]
    public async Task The_old_title_comes_back_when_the_end_comes_while_a_new_one_is_written()
    {
        using var window = new SlowStream();
        var output = UiOutput.Terminal(window, Stream.Null);
        var title = new WindowTitle(() => output);
        Task writes = Task.Run(() => title.Text = "Backup");
        await window.Begun.Task;
        title.End(isOver: true);
        await writes;
        Assert.Equal(Keep + Title("Backup") + GiveBack, Encoding.UTF8.GetString(window.ToArray()));
    }

    /// <summary>The first text is there at once, but it takes a while until the writer can go on.</summary>
    private sealed class SlowStream : MemoryStream
    {
        public TaskCompletionSource Begun { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public override void Write(ReadOnlySpan<byte> buffer) => Write(buffer.ToArray(), 0, buffer.Length);

        public override void Write(byte[] buffer, int offset, int count)
        {
            base.Write(buffer, offset, count);
            if (Begun.TrySetResult()) Thread.Sleep(400);
        }
    }
}
