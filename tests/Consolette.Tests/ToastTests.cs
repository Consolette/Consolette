using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

public sealed class ToastTests
{
    private const string Page = "0123456789012345678901234567890123456789";

    private static UiComponent Below => string.Join('\n', Enumerable.Repeat(Page, 8));

    /// <summary>A full screen in a terminal whose clock the test moves.</summary>
    private static MemoryScreen Full(Action<MemoryScreen, UiScreen> work, int width = 40, int height = 8)
    {
        var memory = new MemoryScreen(width, height);
        memory.Run(() => UI.FullScreen(screen =>
        {
            screen.Show(Below);
            work(memory, screen);
        }));
        return memory;
    }

    [Fact]
    public void Without_a_moving_picture_it_is_one_line()
    {
        Assert.Equal("✓ Saved\n✗ No connection\n! Backup: The disk is full\n", UI.Capture(() =>
        {
            UI.Toast("Saved");
            UI.Toast("No connection", Tone.Error);
            new Toast("The disk is full", Tone.Warning).Title("Backup").Show();
        }));
    }

    [Fact]
    public void It_comes_and_goes_by_itself() => Full((memory, screen) =>
    {
        string before = memory.Text;
        screen.Toast("Saved");
        Assert.Equal("""
            0123456789012345678901234567890123456789
            0123456789012345678901234567╭─────────╮9
            0123456789012345678901234567│ ✓ Saved │9
            0123456789012345678901234567╰─────────╯9
            0123456789012345678901234567890123456789
            """.ReplaceLineEndings("\n"), string.Join('\n', memory.Text.Split('\n').Take(5)));
        memory.Wait(3.5);
        Assert.Contains("Saved", memory.Text);
        memory.Wait(1);
        Assert.Equal(before, memory.Text);

        // Nothing moves any more, so nothing is written.
        int codes = memory.Codes.Length;
        memory.Wait(5);
        Assert.Equal(codes, memory.Codes.Length);
    });

    [Fact]
    public void Several_stand_below_each_other_and_move_up() => Full((memory, screen) =>
    {
        screen.Toast("one");
        memory.Wait(1);
        screen.Toast("two", Tone.Info);
        string[] rows = memory.Text.Split('\n');
        Assert.Contains("✓ one", rows[2]);
        Assert.Contains("i two", rows[5]);
        memory.Wait(3.2);
        rows = memory.Text.Split('\n');
        Assert.DoesNotContain("one", memory.Text);
        Assert.Contains("i two", rows[2]);
        memory.Wait(1);
        Assert.DoesNotContain("two", memory.Text);
    });

    [Fact]
    public void Close_and_time_are_in_the_hand_of_the_program() => Full((memory, screen) =>
    {
        Toast stays = new Toast("Copying").UntilClosed().Show();
        new Toast("short").Stays(TimeSpan.FromSeconds(1)).At(Spot.BottomLeft).Show();
        Assert.Contains("short", memory.Text.Split('\n')[^3]);
        memory.Wait(1.2);
        Assert.DoesNotContain("short", memory.Text);
        memory.Wait(60);
        Assert.Contains("Copying", memory.Text);
        stays.Close();
        memory.Wait(0.2);
        Assert.DoesNotContain("Copying", memory.Text);
    });

    [Fact]
    public void A_new_picture_and_a_new_size_keep_it() => Full((memory, screen) =>
    {
        screen.Toast("Saved");
        screen.Show("another picture");
        Assert.StartsWith("another picture", memory.Text);
        Assert.Contains("✓ Saved", memory.Text);
        memory.Resize(24, 5);
        screen.Show("another picture");
        Assert.Contains("✓ Saved", memory.Text);
    });

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 2)]
    [InlineData(12, 3)]
    [InlineData(80, 24)]
    public void Every_look_works_in_every_window(int width, int height)
    {
        foreach (ToastStyle style in ToastStyles.All)
        {
            foreach (Spot spot in Enum.GetValues<Spot>())
            {
                Full((memory, screen) =>
                {
                    for (int i = 0; i < 9; i++) screen.Toast(new Toast($"message {i} 語語語", Tone.Info).Title("Title").At(spot).Style(style));
                    memory.Wait(0.3);
                    Assert.True(memory.Text.Split('\n').Length <= height);
                    memory.Wait(6);
                }, width, height);
            }
        }
    }

    [Fact]
    public void It_stands_over_a_progress_bar_and_stays_as_a_line_at_the_end()
    {
        var memory = new MemoryScreen(50, 10);
        memory.Run(() => UI.Progress("Copy", 10, task =>
        {
            memory.Wait(0.2);
            UI.Toast("Half", Tone.Info);
            memory.Wait(0.2);
            Assert.Contains("Half", memory.Text);
            Assert.Contains("Copy", memory.Text);
            memory.Wait(5);
            Assert.DoesNotContain("Half", memory.Text);
            UI.Toast("Nearly");
            memory.Wait(0.2);
            task.Advance(10);
        }));
        Assert.StartsWith("✓ Nearly\n✓ Copy", memory.Text); // nobody misses it
        Film.IsGivenBack(memory);
    }

    [Fact]
    public void A_window_in_memory_works_inside_of_a_real_one()
    {
        // The showcase shows recordings while it has the whole window itself.
        using TerminalSession.Scope real = TerminalSession.Begin();
        Full((memory, screen) =>
        {
            screen.Toast("Saved");
            Assert.Contains("Saved", memory.Text);
        });
    }

    [Fact]
    public void In_a_test_it_stands_still()
    {
        Recording window = UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Show("page");
            screen.Toast("Saved");
            screen.ReadKey();
        }), keys => keys.See("Saved").Enter(), 30, 5).FullScreen!;
        Assert.Contains("Saved", window.Text);
    }

    [Fact]
    public void Settings_are_for_all_messages()
    {
        (ToastStyle style, Spot spot) = (UI.Toasts.Style, UI.Toasts.Spot);
        try
        {
            (UI.Toasts.Style, UI.Toasts.Spot) = (ToastStyles.Line, Spot.TopLeft);
            Full((memory, screen) =>
            {
                screen.Toast("Saved");
                Assert.Contains("✓ Saved", memory.Text);
                Assert.DoesNotContain("╭", memory.Text);
            });
        }
        finally
        {
            (UI.Toasts.Style, UI.Toasts.Spot) = (style, spot);
        }
    }

    [Fact]
    public void Other_threads_may_send_messages() => Full((memory, screen) =>
    {
        Thread[] threads = [.. Enumerable.Range(0, 8).Select(i => new Thread(() => screen.Toast($"thread {i}")))];
        foreach (Thread thread in threads) thread.Start();
        foreach (Thread thread in threads) thread.Join();
        memory.Wait(0.2);
        Assert.Contains("thread", memory.Text);
        memory.Wait(30);
        Assert.DoesNotContain("thread", memory.Text);
    }, 40, 30);

    [Fact]
    public void Every_look_is_different() => Shown.Presets<ToastStyle>(typeof(ToastStyles), style => new Toast("3 files were saved").Title("Backup").Style(style));
}
