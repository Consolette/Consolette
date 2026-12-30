using System.Text;
using Xunit;

namespace Consolette.Tests;

/// <summary>A text that somebody pastes into a full window: it is a text for the field with the focus, and no letter of it is a key.</summary>
public sealed class WindowPasteTests
{
    private static string Pasted(string text) => $"\x1b[200~{text}\x1b[201~";

    /// <summary>Uses a program in the window of somebody at the other end, and waits until it has ended.</summary>
    private static void With(RemotePerson person, Action program, Action<RemotePerson> use)
    {
        using (person)
        {
            Task work = person.Runs(program);
            use(person);
            Assert.True(work.Wait(TimeSpan.FromSeconds(20)), $"The program does not end. The screen shows:\n{person.Text}");
        }
    }

    [Fact]
    public void Lines_stay_together_in_a_long_text()
    {
        var sent = new List<string>();
        TextArea field = new TextArea("You").EnterSends();
        field.OnAnswer(text =>
        {
            sent.Add(text);
            field.Reset();
        });
        With(new RemotePerson(), () => UI.FullScreen(() => new Stack($"sent {sent.Count}", field)), person =>
        {
            person.Sees("You").Types(Pasted("first line\rsecond line")).Sees("second line");
            Assert.Contains("sent 0", person.Text);
            person.Types("\r").Sees("sent 1").Types("\x1b");
        });
        Assert.Equal(["first line\nsecond line"], sent);
    }

    [Fact]
    public void Letters_are_never_keys_of_the_program()
    {
        int deleted = 0;
        var list = new Select<string>("Town").Items("Leeds", "London", "York").Filter(false);
        With(new RemotePerson(), () => UI.FullScreen(() => new Stack($"deleted {deleted}", list), keys => keys.On("d", "delete", () => deleted++).On("F5", "reload", () => deleted += 10)), person =>
            person.Sees("York").Types(Pasted("dd q\r\x1b") + "d").Sees("deleted 1").Types("q"));
        Assert.Equal(1, deleted);
    }

    [Fact]
    public void A_part_that_is_no_field_does_not_see_them()
    {
        var part = new Counter();
        With(new RemotePerson(), () => UI.FullScreen(() => new Stack(part, "end")), person => person.Sees("count 0").Types(Pasted("+++") + "+").Sees("count 1").Types("q"));
        Assert.Equal(1, part.Count);
    }

    [Fact]
    public void A_list_looks_for_the_whole_text()
    {
        string? chosen = null;
        var list = new Select<string>("Town").Items("Leeds", "London", "New York", "York").OnAnswer(town => chosen = town);
        With(new RemotePerson(), () => UI.FullScreen(() => list), person => person.Sees("Leeds").Types(Pasted("new yo") + "\r").Misses("Leeds").Types("\x1b\x1b"));
        Assert.Equal("New York", chosen);
    }

    [Fact]
    public void A_loop_of_its_own_gets_letters_without_a_name()
    {
        var keys = new List<ConsoleKeyInfo>();
        With(new RemotePerson(), () => UI.FullScreen(screen =>
        {
            screen.Show("a loop");
            while (screen.ReadKey() is var key && key.Key != ConsoleKey.Q) keys.Add(key);
        }), person => person.Sees("a loop").Types("a" + Pasted("q\tb\r\nc") + "q"));
        Assert.Equal("aq\tb\nc", string.Concat(keys.Where(key => key.KeyChar != '\0').Select(key => key.KeyChar)));
        Assert.Equal(ConsoleKey.A, keys[0].Key);
        Assert.All(keys.Skip(1), key => Assert.Equal(ConsoleKey.None, key.Key));
    }

    [Fact]
    public async Task It_works_while_the_program_waits_with_await()
    {
        var field = new TextArea("You").EnterSends();
        string? sent = null;
        field.OnAnswer(text => sent = text);
        using var person = new RemotePerson();
        Task work = person.Runs(() => UI.FullScreen(async screen =>
        {
            while (sent is null)
            {
                screen.Show(field);
                ConsoleKeyInfo key = await screen.ReadKeyAsync();
                await Task.Yield();
                screen.Use(key);
            }
        }).GetAwaiter().GetResult());
        person.Sees("You").Types(Pasted("one\rtwo")).Sees("two").Types("\r");
        await work.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal("one\ntwo", sent);
    }

    [Fact]
    public void The_terminal_marks_a_paste_only_as_long_as_the_window_is_open()
    {
        var screen = new MemoryStream();
        var keys = new MemoryStream(Encoding.UTF8.GetBytes("aq"));
        UI.WriteTo(UiOutput.Terminal(screen, keys, () => (50, 10)), () => UI.FullScreen(window =>
        {
            window.Show("a picture");
            window.ReadKey();
            window.ReadKey();
        }));
        string codes = Encoding.UTF8.GetString(screen.ToArray());
        Assert.Equal(1, codes.Split("\x1b[?2004h").Length - 1);
        Assert.Equal(1, codes.Split("\x1b[?2004l").Length - 1);
        Assert.True(codes.IndexOf("\x1b[?2004h", StringComparison.Ordinal) > codes.IndexOf("\x1b[?1049h", StringComparison.Ordinal));
        Assert.True(codes.IndexOf("\x1b[?2004l", StringComparison.Ordinal) < codes.IndexOf("\x1b[?1049l", StringComparison.Ordinal));

        // A window that never asks for a key leaves the terminal as it is.
        var quiet = new MemoryStream();
        UI.WriteTo(UiOutput.Terminal(quiet, new MemoryStream(), () => (50, 10)), () => UI.FullScreen(window => window.Show("a picture")));
        Assert.DoesNotContain("2004", Encoding.UTF8.GetString(quiet.ToArray()));
    }

    [Fact]
    public void What_is_open_in_the_window_for_a_while_does_not_switch_the_marks_off()
    {
        var screen = new MemoryStream();
        var steps = new List<int>();
        var keys = new MemoryStream(Encoding.UTF8.GetBytes("a" + "Ann\r" + "q" + "q" + "x" + "z"));
        void Step() => steps.Add(Encoding.UTF8.GetString(screen.ToArray()).Split("\x1b[?2004l").Length - 1);
        UI.WriteTo(UiOutput.Terminal(screen, keys, () => (50, 10)), () =>
        {
            UI.FullScreen(window =>
            {
                window.Show("a picture");
                window.ReadKey();
                Assert.Equal("Ann", UI.Ask("Name"));
                Step();
                UI.Browse(new Table("Town").Row("Leeds"));
                Step();
                new Pager(string.Join('\n', Enumerable.Range(1, 50))).Show();
                Step();
                UI.FullScreen(inner =>
                {
                    inner.Show("another picture");
                    Assert.Equal('x', inner.ReadKey().KeyChar);
                });
                Step();
                Assert.Equal('z', window.ReadKey().KeyChar);
            });
            Step();
        });
        Assert.Equal([0, 0, 0, 0, 1], steps);
        Assert.Equal(1, Encoding.UTF8.GetString(screen.ToArray()).Split("\x1b[?2004h").Length - 1);
    }

    [Fact]
    public void A_question_in_the_window_leaves_the_marks_on()
    {
        string? name = null, note = null;
        TextArea field = new TextArea("Note").EnterSends();
        field.OnAnswer(text =>
        {
            note = text;
            field.Reset();
        });
        With(new RemotePerson(), () => UI.FullScreen(() => new Stack($"name {name}, note {note?.Length}", field), keys => keys.On("F2", "ask", () => name = UI.Ask("Name"))), person =>
            person.Sees("Note").Types("\x1bOQ").Sees("? Name").Types(Pasted("Ann\r") + "\r").Sees("name Ann").Types(Pasted("one\rtwo") + "\r").Sees("note 7").Types("\x1b"));
        Assert.Equal("one\ntwo", note);
    }

    [Fact]
    public void A_long_paste_needs_only_a_few_pictures()
    {
        int pictures = 0;
        var field = new TextBox("Name");
        With(new RemotePerson(), () => UI.FullScreen(() =>
        {
            pictures++;
            return field;
        }), person => person.Sees("Name").Types(Pasted(new string('x', 20_000) + "END")).Sees("END").Types("\x1b"));
        Assert.Equal(20_003, field.Text.Length);
        Assert.InRange(pictures, 1, 2_000);
    }

    [Fact]
    public void A_pager_stays_open_and_finds_a_pasted_word()
    {
        string text = string.Join('\n', Enumerable.Range(1, 200).Select(i => $"line {i}"));
        With(new RemotePerson(), () => new Pager(text).Show(), person => person.Sees("line 1").Types(Pasted("quit\rG") + "j").Misses("line 1 ")
            .Types("/" + Pasted("line 150")).Sees("line 151").Types("\r" + Pasted("q") + "g").Sees("line 1 ").Types("q"));
    }

    [Fact]
    public void The_rest_of_a_paste_is_gone_with_the_window()
    {
        string? name = null;
        With(new RemotePerson(), () =>
        {
            UI.FullScreen(screen =>
            {
                screen.Show("press q");
                while (screen.ReadKey().KeyChar != 'q') ;
            });
            name = UI.Ask("Name"); // the shell would run the second line
        }, person => person.Sees("press q").Types(Pasted("echo q\rrm -r files\r")).Sees("? Name").Types("Ann\r"));
        Assert.Equal("Ann", name);
    }

    [Fact]
    public void Commands_in_a_loop_of_its_own_do_not_hear_it()
    {
        int saved = 0;
        var palette = new Palette().Add("Save", "s", () => saved++);
        var tabs = new TabBar().Add("One", "first").Add("Two", "second");
        Tree tree = new Tree("root").Add("branch", branch => branch.Add("leaf"));
        var sure = new Confirm("Sure?");
        var open = new List<string>();
        With(new RemotePerson(), () => UI.FullScreen(screen =>
        {
            ConsoleKeyInfo key;
            do
            {
                screen.Show(new Stack($"saved {saved}", tabs, tree, sure));
                key = screen.ReadKey();
                palette.Run(key);
                tabs.HandleKey(key);
                tree.HandleKey(key);
                sure.HandleKey(key);
                open.Add($"{saved} {tabs.SelectedIndex} {sure.IsAnswered}");
            }
            while (key.Key != ConsoleKey.Q);
        }), person => person.Sees("leaf").Types(Pasted("s2-y")).Types("s").Sees("saved 1").Sees("leaf").Types("2").Sees("second").Types("-").Misses("leaf").Types("q"));
        Assert.All(open.Take(5), seen => Assert.Equal("0 0 False", seen)); // the four letters and the end
    }

    private sealed class Counter : UiPart, IKeyTaker
    {
        public int Count { get; private set; }

        public bool HasFocus { get; set; }

        public bool TakeKey(ConsoleKeyInfo key) => key.KeyChar == '+' && ++Count > 0;

        protected override UiComponent Build() => UI.Line($"count {Count}");
    }
}
