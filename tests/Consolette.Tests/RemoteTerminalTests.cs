using System.Text;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>UiOutput.Terminal: a whole program in a terminal at the other end of a connection.</summary>
public sealed class RemoteTerminalTests
{
    private static Task Session(RemotePerson person, Action program) =>
        Task.Run(() => UI.WriteTo(UiOutput.Terminal(person.Screen, person.Keys, () => (50, 10)), program));

    [Fact]
    public async Task Questions_work_and_two_connections_do_not_mix()
    {
        using RemotePerson ann = new(), ian = new();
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
        using var person = new RemotePerson();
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
        using var person = new RemotePerson();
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
        using var person = new RemotePerson();
        Task session = Session(person, () => UI.Ask("Name"));
        person.Sees("? Name").HangsUp();
        await Assert.ThrowsAnyAsync<Exception>(() => session.WaitAsync(TimeSpan.FromSeconds(20)));
        Assert.True(session.IsFaulted || session.IsCanceled);
    }
}
