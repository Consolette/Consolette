using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>The whole window with "await", pictures from other threads, and text that is printed meanwhile.</summary>
public sealed class FullScreenAsyncTests
{
    [Fact]
    public async Task Work_that_waits_has_the_window_until_it_ends()
    {
        bool ended = false;
        Recording shown = await UI.Test(async () =>
        {
            ended = await UI.FullScreen(async screen =>
            {
                screen.Show("Loading …");
                await Task.Delay(20, screen.Stopped);
                screen.Show(new Pane("ready"));
                Assert.Equal('x', (await screen.ReadKeyAsync()).KeyChar);
                Assert.Equal(ConsoleKey.Enter, (await screen.ReadKeyAsync(TimeSpan.FromSeconds(1)))?.Key);
            });
            UI.Print("after");
        }, keys => keys.See("│ ready ").Type("x").Enter(), 40, 8);
        Assert.True(ended);
        Assert.Contains("ready", shown.FullScreen!.Text);
        Assert.EndsWith("after", shown.Text);
    }

    [Fact]
    public async Task An_error_gives_the_window_back()
    {
        var memory = new MemoryScreen(40, 8);
        await memory.Run(async () =>
        {
            await Assert.ThrowsAsync<FormatException>(() => UI.FullScreen(async screen =>
            {
                screen.Show("page");
                Assert.False(memory.CursorVisible);
                await Task.Yield();
                throw new FormatException();
            }));
            UI.Print("after");
        });
        Assert.Equal("after", memory.Text.TrimStart());
        Assert.True(memory.CursorVisible);
    }

    [Fact]
    public async Task In_a_pipe_the_last_picture_is_printed()
    {
        var pipe = MemoryScreen.Pipe();
        await pipe.Run(async () => Assert.True(await UI.FullScreen(async screen =>
        {
            screen.Show("loading");
            await Task.Yield();
            screen.Show("ready");
            await screen.ReadKeyAsync(); // nobody can press a key
            screen.Show("never");
        })));
        Assert.Equal("ready", pipe.Text);
    }

    [Fact]
    public void Every_thread_can_ask_for_a_new_picture()
    {
        int count = 0;
        var memory = new MemoryScreen(40, 5);
        memory.Run(() => UI.FullScreen(screen =>
        {
            screen.Show(() => $"count {count}");
            Parallel.For(0, 200, _ =>
            {
                Interlocked.Increment(ref count);
                screen.Refresh();
            });
            screen.Refresh();
            Assert.Equal("count 200", memory.Text);
        }));
    }

    [Fact]
    public async Task A_picture_that_needs_a_lock_of_the_program_does_not_hang()
    {
        var gate = new Lock();
        int count = 0;
        var memory = new MemoryScreen(40, 5);
        Task work = Task.Run(() => memory.Run(() => UI.FullScreen(screen =>
        {
            screen.Show(() =>
            {
                lock (gate) return $"count {count}";
            });
            Parallel.For(0, 200, _ =>
            {
                lock (gate)
                {
                    count++;
                    screen.Refresh();
                }
            });
            Assert.Equal("count 200", memory.Text);
        })));
        await work.WaitAsync(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void The_function_for_the_picture_can_ask_for_a_new_one_itself()
    {
        int pictures = 0;
        new MemoryScreen(40, 5).Run(() => UI.FullScreen(screen => screen.Show(() =>
        {
            screen.Refresh();
            return $"{++pictures}";
        })));
        Assert.Equal(1, pictures);
    }

    [Fact]
    public async Task Other_threads_draw_while_the_user_types()
    {
        var list = new Select<int>("Numbers").Items(Enumerable.Range(1, 300));
        using var stop = new CancellationTokenSource();
        Task drawing = Task.CompletedTask;
        UI.Test(() =>
        {
            UI.FullScreen(screen =>
            {
                drawing = Task.Run(() =>
                {
                    while (!stop.IsCancellationRequested) screen.Refresh();
                });
                screen.Run(() => list);
            });
        }, keys =>
        {
            for (int i = 0; i < 100; i++) keys.Down(3).Type("12").Backspace(2);
            keys.Type("q");
        }, 40, 12);
        await stop.CancelAsync();
        await drawing.WaitAsync(TimeSpan.FromSeconds(20));
    }

    /// <summary>The keys of a console, all of them typed at once. A code that is no key, for example a late answer of the terminal, comes as nothing: '\0'.</summary>
    private sealed class Typed(string keys) : IKeySource
    {
        private int _next;

        public bool PeekKey() => _next < keys.Length;

        public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
        {
            char letter = keys[_next++];
            key = letter == '\0' ? default : new ConsoleKeyInfo(letter, ConsoleKey.None, false, false, false);
            return true;
        }

        public void GiveBack(IReadOnlyList<ConsoleKeyInfo> early) => throw new InvalidOperationException();
    }

    /// <summary>Such a code ended "press any key", so the window closed by itself.</summary>
    [Fact]
    public async Task Who_waits_for_a_key_goes_on_waiting_when_a_code_is_none()
    {
        var got = new List<ConsoleKeyInfo?>();
        Task<ConsoleKeyInfo> last = Task.FromResult<ConsoleKeyInfo>(default);
        var screen = new MemoryScreen(40, 5);
        screen.Run(() =>
        {
            using var window = new UiScreen(screen, new Typed("\0x\0\0"));
            window.Show("press a key");
            got.Add(window.ReadKey());
            got.Add(window.ReadKey(TimeSpan.FromMilliseconds(50)));
        });
        screen.Run(() =>
        {
            using var window = new UiScreen(screen, new Typed("\0y"));
            last = window.ReadKeyAsync();
        });
        got.Add(await last);
        Assert.Equal(['x', null, 'y'], got.Select(key => key?.KeyChar));
    }

    [Fact]
    public async Task After_an_await_messages_still_go_to_the_window()
    {
        await UI.Test(() => UI.FullScreen(async screen =>
        {
            screen.Show("page");
            await Task.Delay(10);
            UI.Toast("Saved");
            await screen.ReadKeyAsync();
        }), keys => keys.See("page").See("✓ Saved").Type("x"), 40, 8);
    }

    // ------------------------------------------------------------------ text that is printed meanwhile

    [Fact]
    public void Text_that_is_printed_comes_after_the_window()
    {
        var memory = new MemoryScreen(40, 8);
        memory.Run(() =>
        {
            UI.FullScreen(screen =>
            {
                screen.Show("page");
                UI.Ok("saved");
                UI.Print(new Pane("a pane"));
                Assert.Equal("page", memory.Text);
            });
            UI.Print("after");
        });
        Assert.Equal("✓ saved\n╭────────╮\n│ a pane │\n╰────────╯\nafter", memory.Text.TrimStart());
    }

    [Fact]
    public void Very_much_text_keeps_its_end()
    {
        var memory = new MemoryScreen(60, 2000);
        memory.Run(() => UI.FullScreen(screen =>
        {
            screen.Show("page");
            for (int i = 1; i <= 1500; i++) UI.Print($"text {i}");
        }));
        string[] rows = memory.Text.TrimStart().Split('\n');
        Assert.Contains("500 earlier texts are left out", rows[0]);
        Assert.Equal("text 501", rows[1]);
        Assert.Equal("text 1500", rows[^1]);
    }

    [Fact]
    public void The_wheel_scrolls_while_the_window_is_open()
    {
        var memory = new MemoryScreen(40, 5);
        memory.Run(() => UI.FullScreen(screen => screen.Show("page")));
        Assert.Contains("\x1b[?1049h\x1b[?25l\x1b[?1007s\x1b[?1007h", memory.Codes);
        Assert.Contains("\x1b[?1007r\x1b[0m\x1b[?1049l", memory.Codes);
    }
}
