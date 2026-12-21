using System.IO.Pipes;
using System.Text;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>UiOutput.Terminal: a whole program in a terminal at the other end of a connection.</summary>
public sealed class RemoteTerminalTests
{
    /// <summary>Somebody at the other end: sees the screen, and presses keys when it shows something.</summary>
    private sealed class Person : IDisposable
    {
        private readonly AnonymousPipeServerStream _type = new(PipeDirection.Out), _see = new(PipeDirection.In);
        private readonly TestTerminal _screen = new(50, 10); // knows the cursor
        private readonly MemoryOutput _window = new(50, 10, interactive: true); // knows the full screen
        private readonly Thread _reads;

        public Person()
        {
            Keys = new AnonymousPipeClientStream(PipeDirection.In, _type.ClientSafePipeHandle);
            Screen = new AnonymousPipeClientStream(PipeDirection.Out, _see.ClientSafePipeHandle);
            _reads = new Thread(Read) { IsBackground = true };
            _reads.Start();
        }

        public Stream Keys { get; }

        public Stream Screen { get; }

        public string Text => _window.Window().Text;

        public bool CursorVisible => _screen.CursorVisible;

        private void Read()
        {
            var buffer = new byte[4096];
            while (_see.Read(buffer) is > 0 and var count)
            {
                _screen.Write(Encoding.Latin1.GetString(buffer, 0, count));
                _window.WriteRaw(buffer.AsSpan(0, count));
            }
        }

        /// <summary>Waits until the screen shows this.</summary>
        public Person Sees(string text)
        {
            for (long end = Environment.TickCount64 + 20_000; !Text.Contains(text); Thread.Sleep(5))
                Assert.True(Environment.TickCount64 < end, $"\"{text}\" does not come. The screen shows:\n{Text}");
            return this;
        }

        public Person Types(string keys)
        {
            _type.Write(Encoding.UTF8.GetBytes(keys));
            return this;
        }

        public void HangsUp() => _type.Dispose();

        /// <summary>Waits until everything has arrived.</summary>
        public string End()
        {
            Screen.Dispose();
            Assert.True(_reads.Join(20_000));
            return Text;
        }

        public void Dispose()
        {
            Screen.Dispose();
            _type.Dispose();
            _reads.Join(20_000);
            _see.Dispose();
            Keys.Dispose();
        }
    }

    private static Task Session(Person person, Action program) =>
        Task.Run(() => UI.WriteTo(UiOutput.Terminal(person.Screen, person.Keys, () => (50, 10)), program));

    [Fact]
    public async Task Questions_work_and_two_connections_do_not_mix()
    {
        using Person ann = new(), ian = new();
        void Program()
        {
            string name = UI.Ask("Name");
            string city = UI.Select("City", ["London", "Leeds"]);
            UI.Ok($"{name} in {city}");
        }

        Task[] sessions = [Session(ann, Program), Session(ian, Program)];
        ann.Sees("? Name").Types("Ann\r").Sees("Leeds");
        ian.Sees("? Name").Types("Ian\r").Sees("Leeds").Types("\r");
        ann.Types("\x1b[B\r");
        await Task.WhenAll(sessions);
        Assert.Equal("✓ Name  Ann\n✓ City  Leeds\n✓ Ann in Leeds", ann.End());
        Assert.Equal("✓ Name  Ian\n✓ City  London\n✓ Ian in London", ian.End());
        Assert.True(ann.CursorVisible);
    }

    [Fact]
    public async Task What_moves_moves_there_and_text_goes_above_it()
    {
        using var person = new Person();
        using var go = new ManualResetEventSlim();
        Task session = Session(person, () => UI.Progress("Copying", 2, task =>
        {
            UI.Ok("a line");
            task.Advance();
            go.Wait();
            task.Advance();
        }));
        person.Sees("50%").Sees("a line");
        Assert.True(person.Text.IndexOf("a line", StringComparison.Ordinal) < person.Text.IndexOf("Copying", StringComparison.Ordinal));
        go.Set();
        await session;
        Assert.StartsWith("✓ a line\n✓ Copying", person.End());
        Assert.True(person.CursorVisible);
    }

    [Fact]
    public async Task A_full_screen_gets_the_keys_and_gives_the_window_back()
    {
        using var person = new Person();
        Task session = Session(person, () =>
        {
            UI.Ok("before");
            UI.FullScreen(screen =>
            {
                screen.Show("press a key");
                ConsoleKeyInfo key = screen.ReadKey();
                screen.Show($"it was {key.KeyChar}");
                screen.ReadKey();
                screen.Show("not reached");
            });
            UI.Ok("after");
        });
        person.Sees("press a key").Types("x").Sees("it was x").Types("\x03"); // Ctrl+C ends the screen
        await session;
        Assert.Equal("✓ before\n✓ after", person.End());
        Assert.True(person.CursorVisible);
    }

    [Fact]
    public async Task A_connection_that_ends_ends_the_question()
    {
        using var person = new Person();
        Task session = Session(person, () => UI.Ask("Name"));
        person.Sees("? Name").HangsUp();
        await Assert.ThrowsAnyAsync<Exception>(() => session.WaitAsync(TimeSpan.FromSeconds(20)));
        Assert.True(session.IsFaulted || session.IsCanceled);
    }
}
