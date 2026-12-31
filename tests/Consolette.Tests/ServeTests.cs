using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.RegularExpressions;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>A program as a page: everybody gets a run of their own, and nobody disturbs the others.</summary>
public sealed class ServeTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    private static void Hello()
    {
        string name = UI.Ask("Name");
        UI.Ok($"Hello {name}");
    }

    /// <summary>Waits until something is true.</summary>
    internal static async Task Until(Func<bool> done, string what)
    {
        for (long end = Environment.TickCount64 + 20_000; !done(); await Task.Delay(5)) Assert.True(Environment.TickCount64 < end, what);
    }

    [Fact]
    public async Task A_program_works_in_a_page_as_in_a_terminal()
    {
        await using PageHost host = await PageHost.Start(Hello);
        using PageClient ann = await host.Open();
        await (await ann.Sees("? Name")).Types("Ann\r");
        Assert.Equal(1000, await ann.Ends());
        Assert.Equal("✓ Name  Ann\n✓ Hello Ann", ann.Text);
    }

    [Fact]
    public async Task Several_people_do_not_disturb_each_other()
    {
        await using PageHost host = await PageHost.Start(Hello);
        using PageClient ann = await host.Open(), evan = await host.Open(columns: 30, rows: 5);
        await (await ann.Sees("? Name")).Types("Ann");
        await (await evan.Sees("? Name")).Types("Evan");
        await ann.Sees("? Name  Ann");
        await evan.Sees("? Name  Evan");
        await evan.Types("\r");
        Assert.Equal(1000, await evan.Ends());
        Assert.Contains("Hello Evan", evan.Text);
        await ann.Types("\r");
        Assert.Equal(1000, await ann.Ends());
        Assert.Contains("Hello Ann", ann.Text);
        Assert.DoesNotContain("Evan", ann.Codes);
    }

    [Fact]
    public async Task Somebody_who_takes_many_threads_does_not_stop_the_others()
    {
        using var ends = new ManualResetEventSlim();
        int people = 0;
        await using PageHost host = await PageHost.Start(() =>
        {
            if (Interlocked.Increment(ref people) == 1) Parallel.For(0, 64, _ => Task.Run(ends.Wait)); // they wait in threads that the server needs too
            Hello();
        });
        using PageClient ann = await host.Open();
        try
        {
            await Evan().WaitAsync(TimeSpan.FromSeconds(8));
        }
        finally
        {
            ends.Set();
        }

        await (await ann.Sees("? Name")).Types("Ann\r");
        await ann.Sees("Hello Ann");

        async Task Evan()
        {
            using PageClient evan = await host.Open();
            await (await evan.Sees("? Name")).Types("Evan\r");
            await evan.Sees("Hello Evan");
        }
    }

    [Fact]
    public async Task A_program_with_await_works_too()
    {
        await using PageHost host = await PageHost.Start((set, stop) => UI.Serve(async () =>
        {
            await Task.Yield();
            string name = UI.Ask("Name");
            await Task.Delay(1);
            UI.Ok($"Hello {name}");
        }, set, stop));
        using PageClient ann = await host.Open();
        await (await ann.Sees("? Name")).Types("Ann\r");
        Assert.Equal(1000, await ann.Ends());
        Assert.Contains("Hello Ann", ann.Text);
    }

    /// <summary>In a shell the data goes into a pipe and everything else to the error stream. A page is both, so nothing may get lost on the way.</summary>
    [Fact]
    public async Task A_command_with_json_shows_everything_in_the_page()
    {
        await using PageHost host = await PageHost.Start(() => UI.App("shop", "Sells things").Json()
            .Command("list", "Shows them", c => c.Do(() =>
            {
                UI.Heading("In the shop");
                Console.WriteLine($"in {UI.Ask("Which town?")}");
                Console.Error.WriteLine("half a sign: é");
                UI.Table(["Item", "In stock"], [["Apple", 3]]);
            }))
            .Command("wrong", "Says something else", c => c.Do(() => UI.WriteTo(UiOutput.Error, () => UI.Error("No connection"))))
            .Shell("shop> ").Run([]));
        using PageClient ann = await host.Open();
        await (await ann.Sees("shop>")).Types("list --json\r");
        await (await ann.Sees("Which town?")).Types("London\r");
        await (await ann.Sees("]\nshop>")).Types("wrong --json\r");
        await (await ann.Sees("No connection\nshop>")).Types("exit\r");
        Assert.Equal(1000, await ann.Ends());
        Assert.EndsWith("""
            in London
            half a sign: é
            [
              {
                "item": "Apple",
                "inStock": 3
              }
            ]
            shop> wrong --json
            ✗ No connection
            shop> exit
            """, ann.Text.TrimEnd());
    }

    [Fact]
    public void In_a_test_the_program_runs_without_a_page()
    {
        Recording log = UI.Test(() => UI.Serve(Hello).GetAwaiter().GetResult(), keys => keys.Type("Ann").Enter());
        Assert.Contains("✓ Hello Ann", log.Text);
    }

    [Fact]
    public async Task Ctrl_C_copies_a_marked_text_and_ends_nothing()
    {
        await using PageHost host = await PageHost.Start(Hello);
        using PageClient ann = await host.Open();
        await (await ann.Sees("? Name")).Types("Ann");
        await (await ann.Sees("? Name  Ann")).Types("\x01\x01\x03"); // to the start of the line, all of it, copy
        await Until(() => ann.Codes.Contains("\e]52;c;QW5u"), "nothing is copied");
        await Task.Delay(1300); // a Ctrl+C that nobody takes would end the program now
        await ann.Types("\r");
        Assert.Equal(1000, await ann.Ends());
        Assert.Contains("✓ Hello Ann", ann.Text);
    }

    [Fact]
    public async Task Clicks_and_the_wheel_reach_a_window()
    {
        await using PageHost host = await PageHost.Start(() =>
        {
            var numbers = new Select<int>("Number").Items(Enumerable.Range(1, 9));
            UI.FullScreen(() => new Stack($"at {numbers.SelectedItem}.", numbers), keys => keys.Mouse());
        });
        using PageClient ann = await host.Open();
        await (await ann.Sees("at 1.")).Types("\e[<0;4;7M"); // the fifth one, below two other lines
        await (await ann.Sees("at 5.")).Types("\e[<65;4;7M");
        await (await ann.Sees("at 8.")).Types("q");
        Assert.Equal(1000, await ann.Ends());
    }

    // ------------------------------------------------------------------ the end

    /// <summary>The page marks every text by itself, but a typed one belongs to the program: only then a key can replace what is marked.</summary>
    [Fact]
    public async Task A_typed_text_is_marked_by_the_program_and_the_page_knows_where_it_is()
    {
        void Program()
        {
            var name = new TextBox("Name").StartWith("Ann, Evan");
            UI.FullScreen(() => new Stack(name, UI.Line($"<link=https://example.com>help</>")), keys => keys.Mouse().On("F5", "close", keys.Close));
            UI.Say($"got <{name.Text}>");
        }

        await using PageHost host = await PageHost.Start(Program);
        using PageClient ann = await host.Open();
        await ann.Sees("help");
        Assert.Equal("Ann, Evan ", LinkedTo("at:t", ann.Codes)); // the place behind the last letter too
        Assert.Equal("help", LinkedTo("https://example.com", ann.Codes));
        string[] rows = ann.Text.Split('\n');
        int row = Array.FindIndex(rows, text => text.Contains("Evan")), first = rows[row].IndexOf("Evan", StringComparison.Ordinal);
        await ann.Types(Mouse(0, 0) + Mouse(32, 2) + Mouse(32, 3) + Mouse(0, 3, 'm'));
        await ann.Types("Joe");
        await (await ann.Sees("Ann, Joe")).Types("\e[15~");
        await ann.Sees("got <Ann, Joe>");

        // Another terminal marks by itself only while the user holds Shift, and it does not know such an address.
        using var ian = new RemotePerson(60, 12);
        Task run = ian.Runs(Program);
        ian.Sees("help").Types("\e[15~").Sees("got <");
        await run.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.DoesNotContain("at:", ian.Codes);

        string Mouse(int code, int letter, char last = 'M') => $"\e[<{code};{first + letter + 1};{row + 1}{last}";
    }

    /// <summary>The page marks a text and opens the menu of the browser by itself. So it has to know where both belong to the program.</summary>
    [Fact]
    public async Task The_page_knows_what_the_mouse_does_in_every_place()
    {
        await using PageHost host = await PageHost.Start(() =>
        {
            var split = Split.Columns("left", "right").Movable();
            split["left"].Show(new Stack(UI.Line("nothing"), new Pane("orders").OnMenu(menu => menu.Add("Export", () => { })), new Select<string>("Town").Items(["Leeds"])));
            split["right"].Show(Split.Rows("above", "below").Movable());
            ((Split)split["right"].Content!)["above"].Show(new Stack(new TextBox("Name").StartWith("Ann"), new Board()));
            ((Split)split["right"].Content!)["below"].Show(new DataGrid<string>("People", ["Evan", "Bob"]).Column("Who", who => who).OnMenu((menu, _, who) => menu.Add($"Call {who}", () => { })));
            UI.FullScreen(split, keys => keys.Mouse());
        });
        using PageClient ann = await host.Open();
        await ann.Sees("Evan");
        Assert.Equal("""
            -m: ╭────────╮ / │ orders │ / ╰────────╯ / ? People / Who / 1 of 2
            c: │ / ┋
            p: own board
            r: ────────────┉┉┉─────────────
            t: Ann
            wm: ❯ Evan / Bob
            """, Places(ann.Codes));

        // In the menu itself the right button is for the program too.
        int before = ann.Codes.Length;
        string[] rows = ann.Text.Split('\n');
        int row = Array.FindIndex(rows, text => text.Contains("Bob"));
        await ann.Types($"\e[<2;{rows[row].IndexOf("Bob", StringComparison.Ordinal) + 1};{row + 1}M");
        await ann.Sees("Call Bob");
        Assert.Contains("Call Bob", Places(ann.Codes[before..]).Split('\n').Single(line => line.StartsWith("-m: ", StringComparison.Ordinal)));
    }

    /// <summary>What the page hears about the places of a picture: the texts for every kind.</summary>
    private static string Places(string codes) => string.Join('\n', Regex.Matches(codes, "8;id=[0-9a-f]+;at:([^\e]+)\e\\\\(.*?)(?=\e\\]8;)", RegexOptions.Singleline)
        .Select(run => (Kind: run.Groups[1].Value, Text: Regex.Replace(run.Groups[2].Value, "\e\\[[0-9;]*[A-Za-z]", "").Trim()))
        .Where(run => run.Text.Length > 0).Distinct().GroupBy(run => run.Kind, run => run.Text)
        .OrderBy(kind => kind.Key, StringComparer.Ordinal).Select(kind => $"{kind.Key}: {string.Join(" / ", kind)}"));

    private sealed class Board : UiPart, IKeyTaker
    {
        public bool HasFocus { get; set; }

        public bool TakeKey(ConsoleKeyInfo key) => false;

        protected override UiComponent Build() => UI.Line("own board");
    }

    /// <summary>The text of the first link to this address.</summary>
    private static string LinkedTo(string address, string codes) =>
        Regex.Replace(Regex.Match(codes, $"8;id=[0-9a-f]+;{address}\e\\\\(.*?)\e\\]8;;", RegexOptions.Singleline).Groups[1].Value, "\e\\[[0-9;]*m", "").TrimEnd('\r', '\n');

    /// <summary>On a Mac they come from the browser and not as keys. The program must not end by them when nothing is marked.</summary>
    [Fact]
    public async Task Copy_and_cut_of_the_browser_are_only_for_a_marked_text()
    {
        const string MarkWord = "\e[1;6D"; // Ctrl+Shift+Left
        await using PageHost host = await PageHost.Start(Hello);
        using PageClient ann = await host.Open();
        await (await ann.Sees("? Name")).Types("Ann Evan");
        await ann.Sees("Ann Evan");
        await ann.Says("copy");
        await ann.Says("cut");
        await ann.Types(MarkWord);
        await Until(() => ann.Text.Contains("copy"), "nothing is marked"); // the keys for a marked text
        await ann.Says("copy");
        await Until(() => ann.Codes.Contains("\e]52;c;RXZhbg=="), "nothing is copied");
        await ann.Types("\e[F" + MarkWord);
        await Until(() => ann.Text.Contains("copy"), "nothing is marked again");
        await ann.Says("cut");
        await Until(() => !ann.Text.Contains("Evan"), "nothing is cut");
        await ann.Types("\r");
        await ann.Sees("✓ Hello Ann");
    }

    /// <summary>What counts is what is marked when the program comes to this key, and not when the key arrives.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Copy_and_cut_of_the_browser_wait_for_the_keys_before_them(bool inWindow)
    {
        const string MarkWord = "\e[1;6D"; // Ctrl+Shift+Left
        await using PageHost host = await PageHost.Start(() =>
        {
            TextBox city = new TextBox("City").StartWith("Ann Evan");
            if (inWindow) UI.FullScreen(() => city, keys => keys.On("F6", "close", keys.Close));
            else city.Ask();
            UI.Say($"got <{city.Text}>");
            UI.Ask("Name");
        });
        using PageClient ann = await host.Open();
        await (await ann.Sees("Ann Evan")).Types(MarkWord);
        await ann.Says("cut"); // the program has not seen the key before it yet, so nothing is marked when it arrives
        await Until(() => !ann.Text.Contains("Evan"), "nothing is cut");
        Assert.Contains("\e]52;c;RXZhbg==", ann.Codes);
        await ann.Types("Joe" + MarkWord);
        await Until(() => ann.Text.Contains("Ctrl+X"), "nothing is marked again");
        await ann.Types("Ian");
        await ann.Says("copy"); // here something is marked when it arrives, but the letters replace it
        await ann.Types(inWindow ? "\e[17~" : "\r");
        await ann.Sees("got <Ann Ian>"); // and it has not cancelled the question
    }

    [Fact]
    public async Task Copy_of_the_browser_is_not_any_key()
    {
        await using PageHost host = await PageHost.Start(() =>
        {
            UI.WaitForKey("Go on?");
            UI.Say("Hello");
            UI.Ask("Name");
        });
        using PageClient ann = await host.Open(), joe = await host.Open(look: "plain");
        await Task.WhenAll(ann.Sees("Go on?"), joe.Sees("Go on?"));
        await Task.WhenAll(ann.Says("copy"), joe.Says("cut"));
        await Task.Delay(100);
        Assert.DoesNotContain("Hello", ann.Text + joe.Text);
        await Task.WhenAll(ann.Types("a"), joe.Types("a"));
        await Task.WhenAll(ann.Sees("Hello"), joe.Sees("Hello"));
    }

    [Fact]
    public async Task The_program_ends_when_the_page_is_closed()
    {
        var ended = new TaskCompletionSource<string>();
        await using PageHost host = await PageHost.Start(() =>
        {
            try
            {
                UI.Ask("Name");
            }
            catch (Exception e)
            {
                ended.SetResult(e.GetType().Name);
                throw;
            }
        });
        using PageClient ann = await host.Open();
        await ann.Sees("? Name");
        await ann.Leaves();
        Assert.Equal(nameof(OperationCanceledException), await ended.Task.WaitAsync(Limit));
        Assert.Equal("", host.Console); // somebody who goes is no error
    }

    [Fact]
    public async Task A_program_that_only_writes_ends_too()
    {
        var ended = new TaskCompletionSource();
        await using PageHost host = await PageHost.Start(() =>
        {
            try
            {
                for (int i = 0; ; i++)
                {
                    UI.Say($"row {i}");
                    Thread.Sleep(10);
                }
            }
            finally
            {
                ended.SetResult();
            }
        });
        using PageClient ann = await host.Open();
        await ann.Sees("row 3");
        await ann.Leaves();
        await ended.Task.WaitAsync(Limit);
    }

    /// <summary>In a terminal every program ends with its window. Here the next text or the next question says it, whatever the program catches.</summary>
    [Theory]
    [InlineData("a text above something that moves"), InlineData("the console above something that moves"), InlineData("a menu that comes again")]
    [InlineData("a window that comes again"), InlineData("a window that is drawn again and again")]
    public async Task A_program_that_goes_round_and_round_hears_that_somebody_has_gone(string way)
    {
        int turns = 0;
        var ended = new TaskCompletionSource();
        void Again(Action turn)
        {
            while (true)
            {
                turn();
                turns++;
                Thread.Sleep(5);
            }
        }

        await using PageHost host = await PageHost.Start(() =>
        {
            try
            {
                switch (way)
                {
                    case "a text above something that moves": UI.Status("Works", () => Again(() => UI.Say("more"))); break;
                    case "the console above something that moves": UI.Status("Works", () => Again(() => Console.WriteLine("more"))); break;
                    case "a window that comes again": Again(() => UI.FullScreen(() => "Menu")); break;
                    case "a window that is drawn again and again": UI.FullScreen(screen => Again(() => screen.Show("Menu"))); break;
                    default:
                        Again(() =>
                        {
                            try
                            {
                                UI.Select("Menu", ["Orders", "Prices"]);
                            }
                            catch (OperationCanceledException)
                            {
                            }
                        });
                        break;
                }
            }
            finally
            {
                ended.SetResult();
            }
        });
        using PageClient ann = await host.Open();
        await ann.Sees(way.Contains("moves") ? "Works" : "Menu");
        await ann.Leaves();
        await ended.Task.WaitAsync(Limit);
        Assert.Equal("", host.Console);
    }

    /// <summary>A program that asks nothing and writes nothing, such as a live chart, would keep its place for ever.</summary>
    [Theory]
    [InlineData("a pause in a loop"), InlineData("a chart"), InlineData("a chart with await"), InlineData("a task"), InlineData("a lock")]
    public async Task A_program_that_only_waits_makes_room_for_the_next_one(string way)
    {
        int people = 0;
        var ended = new TaskCompletionSource();
        var taken = new Lock();
        using ManualResetEventSlim isTaken = new(), goes = new();
        Task busy = Task.Factory.StartNew(() =>
        {
            lock (taken)
            {
                isTaken.Set();
                goes.Wait();
            }
        }, TaskCreationOptions.LongRunning);
        await Until(() => isTaken.IsSet, "nobody holds the lock");

        void Waits()
        {
            switch (way)
            {
                case "a pause in a loop": while (true) Thread.Sleep(5);
                case "a chart": UI.Live(new BarChart().Add("London", 1), () => Thread.Sleep(Timeout.Infinite)); break;
                case "a task": new TaskCompletionSource().Task.Wait(); break;
                default:
                    lock (taken)
                    {
                    }

                    break;
            }
        }

        async Task Run()
        {
            if (Interlocked.Increment(ref people) > 1)
            {
                UI.Say("Hello Evan");
                return;
            }

            try
            {
                UI.Say("Hello Ann");
                if (way == "a chart with await") await UI.Live(new BarChart().Add("London", 1), () => Task.Delay(Timeout.Infinite));
                else Waits();
            }
            finally
            {
                ended.TrySetResult();
            }
        }

        await using PageHost host = await PageHost.Start(way == "a chart with await" ? (set, stop) => UI.Serve(Run, set, stop) : (set, stop) => UI.Serve(() => Run().GetAwaiter().GetResult(), set, stop), server => server.MaxPeople(1));
        using PageClient ann = await host.Open();
        await ann.Sees("Hello Ann");
        using (PageClient lea = await host.Open()) Assert.Equal(4002, await lea.Ends()); // somebody is there
        await ann.Leaves();
        using PageClient evan = await host.Open();
        await evan.Sees("Hello Evan");
        if (way == "a chart with await")
        {
            Assert.Equal("! The program of somebody who has gone still runs. UI.Serve(token => …) tells it\n  when to end.\n", host.Console);
        }
        else
        {
            await ended.Task.WaitAsync(Limit);
            Assert.Equal("", host.Console);
        }

        goes.Set();
        await busy;
    }

    [Fact]
    public async Task A_program_has_half_a_minute_after_its_person_has_gone()
    {
        var ended = new TaskCompletionSource<Exception>();
        PagePerson person = Somebody(() =>
        {
            try
            {
                Thread.Sleep(Timeout.Infinite);
            }
            catch (Exception e)
            {
                ended.SetResult(e);
                throw;
            }
        });
        long now = Environment.TickCount64;
        person.Look(long.MaxValue, now + 60_000);
        Assert.False(person.Wake()); // the person is there
        person.End(PageEnd.Closed);
        person.Look(long.MaxValue, now + 29_000);
        await Task.Delay(100);
        Assert.False(ended.Task.IsCompleted);
        person.Look(long.MaxValue, now + 60_000);
        Assert.IsType<ThreadInterruptedException>(await ended.Task.WaitAsync(Limit));
        await person.Over.WaitAsync(Limit);
        Assert.False(person.Wake());
    }

    [Fact]
    public async Task A_page_that_does_not_come_back_in_ten_minutes_ends_its_program()
    {
        PagePerson person = Somebody(() => UI.Ask("Name")); // no connection was here yet, as after a lost one
        long now = Environment.TickCount64;
        person.Look(long.MaxValue, now + 599_000);
        await Task.Delay(100);
        Assert.False(person.Over.IsCompleted);
        person.Look(long.MaxValue, now + 602_000);
        await person.Over.WaitAsync(Limit);
    }

    private static PagePerson Somebody(Action program)
    {
        var person = new PagePerson(_ =>
        {
            program();
            return null;
        }, error => Assert.Fail($"{error}"), (60, 12), PageText.About(null, isLight: false), null, isPlain: false);
        person.Start(thread => thread.Start());
        return person;
    }

    [Fact]
    public async Task The_end_of_the_server_ends_a_program_that_only_waits()
    {
        var ended = new TaskCompletionSource();
        PageHost host = await PageHost.Start(() =>
        {
            try
            {
                UI.Say("Hello");
                Thread.Sleep(Timeout.Infinite);
            }
            finally
            {
                ended.SetResult();
            }
        });
        using PageClient ann = await host.Open();
        await ann.Sees("Hello");
        await host.DisposeAsync();
        Assert.True(ended.Task.IsCompleted);
        Assert.Equal(4005, await ann.Ends());
        Assert.Equal("", host.Console);
    }

    [Fact]
    public async Task A_program_can_hear_from_a_token_that_somebody_has_gone()
    {
        var ended = new TaskCompletionSource();
        await using PageHost host = await PageHost.Start((set, stop) => UI.Serve(async token =>
        {
            UI.Say("begun");
            await using CancellationTokenRegistration told = token.Register(ended.SetResult);
            await Task.Delay(Timeout.Infinite, token);
        }, set, stop));
        using PageClient ann = await host.Open();
        await ann.Sees("begun");
        await ann.Leaves();
        await ended.Task.WaitAsync(Limit);
    }

    [Fact]
    public async Task Ctrl_C_that_nobody_takes_ends_the_program()
    {
        using var goes = new ManualResetEventSlim();
        await using PageHost host = await PageHost.Start(() =>
        {
            UI.Say("begun");
            goes.Wait();
        });
        using PageClient ann = await host.Open();
        await ann.Sees("begun");
        await ann.Types("\x03");
        Assert.Equal(1000, await ann.Ends()); // the page is free, also when the program has not noticed it yet
        goes.Set();
    }

    [Fact]
    public async Task Ctrl_C_at_the_server_ends_everything()
    {
        PageHost host = await PageHost.Start(Hello);
        using PageClient ann = await host.Open(), evan = await host.Open();
        await Task.WhenAll(ann.Sees("? Name"), evan.Sees("? Name"));
        await host.Ends();
        Assert.Equal((4005, 4005), (await ann.Ends(), await evan.Ends()));
        await Assert.ThrowsAnyAsync<Exception>(() => host.Open());
    }

    [Fact]
    public async Task The_server_does_not_wait_for_a_page_that_goes_at_the_same_moment()
    {
        long shortest = long.MaxValue;
        for (int i = 0; i < 5 && shortest >= 1000; i++) // a computer that has much to do can be slow once, but not always
        {
            PageHost host = await PageHost.Start(Hello);
            using PageClient ann = await host.Open();
            await ann.Sees("? Name");
            ann.IsMute = true;
            long begun = Environment.TickCount64;
            Task ends = host.Ends();
            Assert.Equal(4005, await ann.Ends());
            await ann.Breaks();
            await ends;
            shortest = Math.Min(shortest, Environment.TickCount64 - begun);
        }

        Assert.InRange(shortest, 0, 999); // for a page that is there it is 1500
    }

    [Fact]
    public async Task An_error_is_shown_at_the_server_and_the_others_go_on()
    {
        await using PageHost host = await PageHost.Start(() =>
        {
            string name = UI.Ask("Name");
            if (name == "Evan") throw new InvalidDataException("The list of the shop is empty.");
            UI.Ok($"Hello {name}");
        });
        using PageClient ann = await host.Open(), evan = await host.Open();
        await Task.WhenAll(ann.Sees("? Name"), evan.Sees("? Name"));
        await evan.Types("Evan\r");
        Assert.Equal(4001, await evan.Ends());
        Assert.DoesNotContain("The list of the shop", evan.Codes);
        Assert.Contains("The list of the shop is empty.", host.Console);
        await ann.Types("Ann\r");
        Assert.Equal(1000, await ann.Ends());
        Assert.Contains("Hello Ann", ann.Text);
    }

    [Theory]
    [InlineData("thread"), InlineData("pool"), InlineData("timer"), InlineData("method without a task")]
    public async Task An_error_that_nobody_can_catch_ends_only_the_program_of_this_person(string place)
    {
        Timer? timer = null;
        await using PageHost host = await PageHost.Start(() =>
        {
            string name = UI.Ask("Name");
            if (name == "Evan") Begin();
            UI.Ask("City");
        });
        using PageClient ann = await host.Open(), evan = await host.Open();
        await Task.WhenAll(ann.Sees("? Name"), evan.Sees("? Name"));
        await evan.Types("Evan\r");
        Assert.Equal(4001, await evan.Ends());
        Assert.Contains($"The {place} has failed.", host.Console);
        await ann.Types("Ann\r");
        await ann.Sees("? City");
        timer?.Dispose();

        void Begin()
        {
            if (place == "thread") new Thread(Fail).Start();
            else if (place == "pool") ThreadPool.QueueUserWorkItem(_ => Fail());
            else if (place == "timer") timer = new Timer(_ => Fail(), null, 1, Timeout.Infinite);
            else FailLater();
        }

        void Fail() => throw new InvalidDataException($"The {place} has failed.");

        async void FailLater()
        {
            await Task.Delay(1);
            Fail();
        }
    }

    /// <summary>What everybody needs is often loaded once, and an error of it is the same object for all of them.</summary>
    [Fact]
    public async Task An_error_that_several_people_get_ends_the_program_that_does_not_catch_it()
    {
        Task<string> prices = Task.FromException<string>(new InvalidDataException("There are no prices."));
        await using PageHost host = await PageHost.Start(() =>
        {
            string name = UI.Ask("Name");
            if (name == "Ann")
            {
                try
                {
                    UI.Say(prices.GetAwaiter().GetResult());
                }
                catch (InvalidDataException)
                {
                    UI.Say("No prices today");
                }
            }
            else new Thread(() => prices.GetAwaiter().GetResult()).Start();

            UI.Ask("City");
        });
        using PageClient ann = await host.Open(), evan = await host.Open();
        await Task.WhenAll(ann.Sees("? Name"), evan.Sees("? Name"));
        await ann.Types("Ann\r");
        await ann.Sees("? City");
        await evan.Types("Evan\r");
        Assert.Equal(4001, await evan.Ends());
        await ann.Types("London\r");
        Assert.Equal(1000, await ann.Ends());
    }

    [Fact]
    public async Task An_error_of_another_thread_is_for_the_console_of_the_server_and_not_for_the_page()
    {
        TextWriter before = Console.Out;
        using var console = new StringWriter();
        TextWriter shared = TextWriter.Synchronized(console);
        Console.SetOut(shared);
        try
        {
            await using PageHost host = await PageHost.Start((set, stop) => UI.WriteTo(UiOutput.Console, () => UI.Serve(() =>
            {
                new Thread(() => throw new InvalidDataException("The shop has failed.")).Start();
                UI.Ask("Name");
            }, set, stop)));
            using PageClient ann = await host.Open();
            Assert.Equal(4001, await ann.Ends());
            Assert.DoesNotContain("failed", ann.Text);
        }
        finally
        {
            Console.SetOut(before);
        }

        lock (shared) Assert.Contains("The shop has failed.", console.ToString()); // others can still write to it
    }

    [Fact]
    public async Task A_question_beside_the_program_ends_quietly_with_its_person()
    {
        using var goes = new ManualResetEventSlim();
        await using PageHost host = await PageHost.Start(() =>
        {
            ThreadPool.QueueUserWorkItem(_ => UI.Ask("Name"));
            goes.Wait();
        });
        using PageClient ann = await host.Open();
        await ann.Sees("? Name");
        await ann.Leaves();
        using PageClient evan = await host.Open();
        await evan.Sees("? Name");
        Assert.Equal("", host.Console);
        goes.Set();
    }

    [Fact]
    public async Task What_a_program_leaves_behind_disturbs_nobody()
    {
        Timer? timer = null;
        int gone = 0, ticks = 0;
        await using PageHost host = await PageHost.Start(() =>
        {
            // Both go on when the program is over, and both write to a page that is not there any more.
            timer = new Timer(_ =>
            {
                UI.Say("tick");
                ticks += gone;
            }, null, 0, 20);
            UI.Status("It never ends");
            UI.Ask("Name");
        });
        using PageClient ann = await host.Open();
        await ann.Sees("? Name");
        await ann.Leaves();
        gone = 1;
        await Until(() => ticks >= 3, "the timer does not go on");
        timer!.Dispose(); // DisposeAsync never comes back after a tick that has failed, and one can fail while the program ends
        using PageClient evan = await host.Open();
        await evan.Sees("? Name");
        timer.Dispose();
    }

    // ------------------------------------------------------------------ limits

    [Fact]
    public async Task Only_so_many_people_come_in()
    {
        await using PageHost host = await PageHost.Start(Hello, server => server.MaxPeople(2));
        using PageClient ann = await host.Open(), evan = await host.Open();
        await Task.WhenAll(ann.Sees("? Name"), evan.Sees("? Name"));
        using (PageClient ian = await host.Open()) Assert.Equal(4002, await ian.Ends());
        await ann.Leaves();
        for (long end = Environment.TickCount64 + 20_000; ; await Task.Delay(20)) // the place is free as soon as the program is over
        {
            using PageClient lea = await host.Open();
            if (await Task.WhenAny(lea.Sees("? Name"), lea.Ends()) is Task<PageClient>) break;
            Assert.True(Environment.TickCount64 < end);
        }
    }

    [Fact]
    public async Task Somebody_who_does_nothing_makes_room()
    {
        await using PageHost host = await PageHost.Start(Hello, server => server.MaxPeople(1).MaxIdle(TimeSpan.FromSeconds(1)));
        using PageClient ann = await host.Open();
        Assert.Equal(4003, await ann.Ends());
        Assert.Contains("? Name", ann.Text);
        for (long end = Environment.TickCount64 + 20_000; ; await Task.Delay(20)) // the place is free as soon as the program is over
        {
            using PageClient evan = await host.Open();
            if (await evan.Ends() == 4003) break;
            Assert.True(Environment.TickCount64 < end);
        }
    }

    [Theory]
    [InlineData("a")]
    [InlineData("here")] // the page can be seen
    public async Task Somebody_who_types_or_looks_at_the_page_does_something(string says)
    {
        var knows = new TaskCompletionSource();
        PagePerson person = Somebody(() =>
        {
            while (UI.Terminal.Size.Width != 70) Thread.Sleep(1);
            knows.SetResult();
            Thread.Sleep(Timeout.Infinite);
        });
        using var door = new TcpListener(IPAddress.Loopback, 0);
        door.Start();
        using var browser = new TcpClient();
        await browser.ConnectAsync((IPEndPoint)door.LocalEndpoint);
        using TcpClient server = await door.AcceptTcpClientAsync();
        using var link = new PageLink(WebSocket.CreateFromStream(server.GetStream(), new WebSocketCreationOptions { IsServer = true }));
        using var page = WebSocket.CreateFromStream(browser.GetStream(), new WebSocketCreationOptions());
        Task listens = person.Listen(link, 0);
        await Task.Delay(50);

        // The times are given by hand, so a slow computer changes nothing.
        long now = Environment.TickCount64;
        await page.SendAsync(Encoding.UTF8.GetBytes(says), says == "a" ? WebSocketMessageType.Binary : WebSocketMessageType.Text, true, CancellationToken.None);
        await page.SendAsync("size 70 12"u8.ToArray(), WebSocketMessageType.Text, true, CancellationToken.None); // nobody has to do something for it
        await knows.Task.WaitAsync(Limit);
        person.Look(1000, now + 1000);
        Assert.False(person.Wake()); // it goes on
        person.Look(1000, Environment.TickCount64 + 1001);
        Assert.True(person.Wake());
        browser.Close();
        await listens.WaitAsync(Limit);
        await person.Over.WaitAsync(Limit);
    }

    [Theory]
    [InlineData(0, 0, "1 × 1"), InlineData(100_000, 100_000, "500 × 200"), InlineData(120, 40, "120 × 40")]
    public async Task The_window_has_a_largest_size(int columns, int rows, string seen)
    {
        await using PageHost host = await PageHost.Start(() =>
        {
            UI.Ask("Go");
            (int width, int height) = UI.Terminal.Size;
            Console.Write($"{width} × {height}");
        });
        using PageClient ann = await host.Open();
        await ann.Sees("? Go");
        await ann.Says($"size {columns} {rows}");
        await ann.Types("\r");
        Assert.Equal(1000, await ann.Ends());
        Assert.Contains(seen, ann.Codes);
    }

    [Fact]
    public async Task A_paste_has_a_largest_size()
    {
        await using PageHost host = await PageHost.Start(() => UI.Say($"{new TextArea("Text").Ask().Length} letters"));
        using PageClient ann = await host.Open(), evan = await host.Open();
        await Task.WhenAll(ann.Sees("? Text"), evan.Sees("? Text"));
        await ann.Sends(new byte[PagePerson.MostBytes + 1]);
        Assert.Equal(1009, await ann.Ends());

        await evan.Types("\e[200~" + new string('a', 100_000) + "\e[201~\x04");
        Assert.Equal(1000, await evan.Ends());
        Assert.Contains("100000 letters", evan.Text);
    }

    /// <summary>What nobody reads costs memory. So a page waits when too much is there, with its keys and with its words.</summary>
    [Fact]
    public async Task A_page_does_not_run_away_from_a_program_that_reads_nothing()
    {
        using var reads = new ManualResetEventSlim();
        int width = 0;
        await using PageHost host = await PageHost.Start(() =>
        {
            for (; !reads.IsSet; Thread.Sleep(5)) Volatile.Write(ref width, UI.Output.Width);
        });
        using PageClient ann = await host.Open();
        await ann.Types(new string('x', 999_999));
        await ann.Says("size 40 10");
        await Until(() => Volatile.Read(ref width) == 40, "there is still room");
        await ann.Says("copy");
        await ann.Says("size 45 10");
        await Task.Delay(300);
        Assert.Equal(40, Volatile.Read(ref width));
        reads.Set();
        Assert.Equal(1000, await ann.Ends());
    }

    [Fact]
    public async Task A_program_does_not_run_away_from_a_slow_page()
    {
        int rows = 0;
        await using PageHost host = await PageHost.Start(() =>
        {
            string name = UI.Ask("Name");
            string text = new('x', 999);
            for (; name == "Ann" && rows < 2000; rows++) UI.Say(text);
            Console.WriteLine($"Hello {name}");
            UI.Ask("City");
        });
        using PageClient ann = await host.Open(columns: 500), evan = await host.Open();
        await Task.WhenAll(ann.Sees("? Name"), evan.Sees("? Name"));
        ann.Answers = false;
        await ann.Types("Ann\r");
        await Until(() => rows > 150, "it does not begin");
        for (int before = 0; before != rows; await Task.Delay(300)) before = rows;
        Assert.InRange(rows, 150, 400); // 256 KB are on their way, and the program waits

        await evan.Types("Evan\r"); // the others do not wait with it
        await evan.Sees("Hello Evan");

        ann.Answers = true;
        await ann.Says($"got {ann.Got}");
        await ann.Sees("? City");
        Assert.Equal(2000, rows);
        Assert.Equal(2000 * 999, ann.Codes.Count(c => c == 'x'));
    }

    /// <summary>.NET lets only one thread at a time into the console, for the programs of all people together.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Who_waits_for_a_slow_page_does_not_hold_the_console(bool belowSomethingThatMoves)
    {
        var slow = new PageStream(); // no page reads it
        void Write()
        {
            while (true) Console.WriteLine(new string('x', 999));
        }

        Task ann = Runs(new RemoteTerminal(slow, new StreamKeys(), null, ColorMode.None), () =>
        {
            if (belowSomethingThatMoves) UI.Status("Copying", Write);
            else Write();
        });
        await Until(() => slow.IsFull, "it does not begin");
        using var ian = new RemotePerson();
        await Runs(ian.Terminal, () =>
        {
            for (int i = 0; i < 1000; i++) Console.WriteLine($"Ian {i}");
        }).WaitAsync(Limit);
        ian.Sees("Ian 999");
        slow.Finish(PageEnd.Done, isOver: false);
        await Assert.ThrowsAsync<TerminalGoneException>(() => ann.WaitAsync(Limit));
    }

    [Fact]
    public async Task Nobody_waits_for_a_page_while_somebody_stands_in_the_console()
    {
        var page = new PageStream();
        page.Write(new byte[300_000]);
        Task picture = Task.Run(() => page.Write("a"u8)); // it could hold something that the one in the console needs
        Assert.NotSame(picture, await Task.WhenAny(picture, Task.Delay(100)));
        page.Hurry(true);
        await picture.WaitAsync(Limit);
        page.Hurry(false);
        Task next = Task.Run(() => page.Write("b"u8));
        Assert.NotSame(next, await Task.WhenAny(next, Task.Delay(100)));
        page.Finish(PageEnd.Done, isOver: false);
        await Assert.ThrowsAsync<TerminalGoneException>(() => next.WaitAsync(Limit));
    }

    /// <summary>.NET writes a number and the end of its line one after the other.</summary>
    /// <summary>.NET writes a number and the end of its line one after the other. Whoever waited between them would let others into the line.</summary>
    [Fact]
    public async Task A_line_that_has_begun_waits_for_nothing()
    {
        var slow = new PageStream(); // no page reads it
        slow.Write(new byte[(256 * 1024) - 3]);
        Assert.False(slow.IsFull);
        var first = new TaskCompletionSource();
        Task ann = Runs(new RemoteTerminal(slow, new StreamKeys(), null, ColorMode.None), () =>
        {
            Console.WriteLine(12345);
            first.SetResult();
            Console.WriteLine(6);
        });
        await first.Task.WaitAsync(Limit);
        Assert.True(slow.IsFull);
        Assert.NotSame(ann, await Task.WhenAny(ann, Task.Delay(100)));
        slow.Finish(PageEnd.Done, isOver: false);
        await Assert.ThrowsAsync<TerminalGoneException>(() => ann.WaitAsync(Limit));
    }

    [Fact]
    public async Task Lines_that_several_threads_write_to_the_console_stay_whole_on_a_slow_page_too()
    {
        const int Threads = 4, Lines = 20_000;
        await using PageHost host = await PageHost.Start(() =>
        {
            Parallel.For(0, Threads, new ParallelOptions { MaxDegreeOfParallelism = Threads }, i =>
            {
                for (int k = 0; k < Lines; k++) Console.WriteLine((i + 1) * 1_000_000 + k);
            });
            UI.Ask("Name");
        });
        using PageClient ann = await host.Open(); // it reads slower than the threads write
        await ann.Sees("? Name");
        string[] lines = Regex.Replace(ann.Codes, @"\A(\e\][^\e]*\e\\)+", "").Split("\r\n"); // without the colors of the theme
        Assert.Equal(Enumerable.Range(0, Threads).SelectMany(i => Enumerable.Range(0, Lines).Select(k => $"{(i + 1) * 1_000_000 + k}")), lines.Take(Threads * Lines).Order(StringComparer.Ordinal));
    }

    /// <summary>Runs a program as a page does it.</summary>
    private static Task Runs(UiOutput terminal, Action program) => Task.Run(() => UI.RunIn(terminal, terminal, null, program));

    [Fact]
    public async Task One_slow_page_does_not_stop_the_console_of_the_others()
    {
        await using PageHost host = await PageHost.Start(() =>
        {
            string name = UI.Ask("Name");
            string text = new('x', 9_999);
            for (int i = 0; name == "Ann" && i < 100_000; i++) Console.WriteLine(text);
            for (int i = 0; i < 20; i++) Console.WriteLine($"{name} {i}");
            UI.Ask("City");
        });
        using PageClient ann = await host.Open(), evan = await host.Open();
        await Task.WhenAll(ann.Sees("? Name"), evan.Sees("? Name"));
        ann.Answers = false;
        await ann.Types("Ann\r");
        await Until(() => ann.Got > 200_000, "it does not begin");
        long begun = Environment.TickCount64;
        await evan.Types("Evan\r");
        await evan.Sees("? City");
        Assert.InRange(Environment.TickCount64 - begun, 0, 10_000);
    }

    // ------------------------------------------------------------------ a lost connection

    [Fact]
    public async Task A_page_that_comes_back_finds_its_program_again()
    {
        using var goes = new ManualResetEventSlim();
        await using PageHost host = await PageHost.Start(() =>
        {
            string name = UI.Ask("Name");
            goes.Wait();
            UI.Ok($"Hello {name}");
            UI.Ask("City");
        });
        using PageClient ann = await host.Open();
        await ann.Sees("? Name");
        await ann.Types("Ann\r");
        await ann.Sees("✓ Name  Ann");
        await ann.Breaks();
        goes.Set(); // the program goes on without the page
        using PageClient again = await ann.ComesBack();
        await again.Sees("? City");
        Assert.Equal(ann.Id, again.Id);
        Assert.StartsWith("✓ Hello Ann", again.Text.TrimStart()); // only what was missing
        Assert.DoesNotContain("Name", again.Codes);
        await again.Types("Leeds\r");
        Assert.Equal(1000, await again.Ends());
    }

    [Fact]
    public async Task What_the_page_has_not_got_comes_again()
    {
        await using PageHost host = await PageHost.Start(() =>
        {
            for (int i = 0; i < 100; i++) UI.Say($"row {i} of the list");
            UI.Ask("City");
        });
        using PageClient ann = await host.Open();
        await ann.Sees("? City");
        await ann.Breaks();
        long half = ann.Got / 2;
        using PageClient again = await ann.ComesBack(got: half);
        await again.Sees("? City");
        Assert.Equal(ann.Codes[^(again.Codes.Length / 2)..], again.Codes[^(again.Codes.Length / 2)..]);
        Assert.Equal(ann.Got - half, again.Got);
        using PageClient wrong = await ann.ComesBack(got: 10_000_000);
        Assert.Equal(4006, await wrong.Ends());
    }

    [Fact]
    public async Task The_newest_connection_of_a_page_counts()
    {
        await using PageHost host = await PageHost.Start(Hello);
        using PageClient ann = await host.Open();
        await ann.Sees("? Name");
        using PageClient again = await ann.ComesBack(); // from another network, and nobody has said that the old one is gone
        Assert.Null(await ann.Ends());
        await again.Types("Ann\r");
        Assert.Equal(1000, await again.Ends());
        Assert.Contains("Hello Ann", again.Text);
    }

    /// <summary>A connection that is broken already still takes keys without a word. So the page has to know how many of them have come.</summary>
    [Fact]
    public async Task Keys_that_a_broken_connection_has_swallowed_can_come_again()
    {
        await using PageHost host = await PageHost.Start(() =>
        {
            string note = new TextArea("Note").EnterSends().Ask();
            UI.Say($"got <{note.Replace("\n", "|")}>");
        });
        using PageClient ann = await host.Open();
        await ann.Sees("Note");
        await Until(() => ann.Taken == 0, "the page hears nothing about its keys");
        await ann.Types("5 ");
        await ann.Types("€ ");
        await ann.Sees("5 €");

        // The connection breaks in the middle of a paste. Its rest alone would have no mark at the beginning, and its lines would be answers.
        byte[] paste = Encoding.UTF8.GetBytes("\e[200~one €\rtwo €\rthree\e[201~");
        await ann.Sends(paste[..13], isWhole: false);
        await Task.Delay(50);
        Assert.DoesNotContain("one", ann.Text);
        await ann.Breaks();
        using PageClient again = await ann.ComesBack();
        await Until(() => again.Taken is not null, "the page hears nothing about its keys");
        Assert.Equal(2, again.Taken);
        await again.Sends(paste);
        await again.Sees("three");
        await again.Types("\r");
        await again.Sees("got <5 € one €|two €|three>");
        Assert.Equal(1000, await again.Ends());
    }

    /// <summary>The program does not read, and the connection of the page breaks. It must not wait for the program before it can come back.</summary>
    [Fact]
    public async Task A_page_comes_back_also_when_its_keys_wait()
    {
        using var goes = new ManualResetEventSlim();
        StreamKeys? keys = null;
        await using PageHost host = await PageHost.Start(() =>
        {
            keys = RemoteTerminal.Now!.Keys;
            UI.Say("Hello");
            goes.Wait();
        });
        using PageClient ann = await host.Open();
        await ann.Sees("Hello");
        for (int i = 0; i < 3; i++) await ann.Sends([.. Enumerable.Repeat((byte)'a', 500_000)]);
        await Until(() => keys!.IsFull, "the program has room for all of them");
        using PageClient again = await ann.ComesBack();
        await Until(() => again.Taken is not null, "the page cannot come back");
        Assert.InRange((long)again.Taken!, 2, 3); // the third one can slip in at the moment when the old connection is cut
        goes.Set();
        Assert.Equal(1000, await again.Ends());
    }

    [Fact]
    public async Task The_end_of_a_program_waits_for_a_page_that_comes_back()
    {
        using var goes = new ManualResetEventSlim();
        await using PageHost host = await PageHost.Start(() =>
        {
            UI.Ask("Name");
            goes.Wait();
            UI.Ok("Saved");
        });
        using PageClient ann = await host.Open();
        await ann.Sees("? Name");
        await ann.Types("Ann\r");
        await ann.Sees("✓ Name  Ann");
        await ann.Breaks();
        goes.Set();
        await Task.Delay(200);
        using PageClient again = await ann.ComesBack();
        Assert.Equal(1000, await again.Ends());
        Assert.Contains("✓ Saved", again.Text);
        for (long end = Environment.TickCount64 + 20_000; ; await Task.Delay(5)) // the server hears a moment later that the page has everything
        {
            using PageClient late = await ann.ComesBack();
            if (await late.Ends() == 4006) break;
            Assert.True(Environment.TickCount64 < end);
        }
    }

    /// <summary>The network says for a long time that everything is well, for example when a phone has left it.</summary>
    [Fact]
    public void A_page_that_takes_nothing_any_more_loses_its_connection()
    {
        var output = new PageStream();
        using var socket = WebSocket.CreateFromStream(new MemoryStream(), new WebSocketCreationOptions { IsServer = true });
        using var link = new PageLink(socket);
        Assert.True(output.Attach(link, 0));
        output.Write(new byte[300_000]);
        long now = Environment.TickCount64;
        output.CutWhenStuck(now + 29_000);
        Assert.Equal(WebSocketState.Open, socket.State);
        output.CutWhenStuck(now + 31_000);
        Assert.Equal(WebSocketState.Aborted, socket.State);
    }

    [Fact]
    public void A_page_that_has_not_heard_the_last_word_gets_it_again()
    {
        var output = new PageStream();
        using MemoryStream first = new(), second = new();
        using PageLink lost = Link(first), again = Link(second);
        Assert.True(output.Attach(lost, 0));
        output.Write("Saved"u8);
        output.Finish(PageEnd.Done, isOver: true); // into a connection that is broken, but nobody has noticed it yet
        Assert.True(output.Detach(lost));
        Assert.True(output.Attach(again, 0));
        Assert.Equal([0x82, 5, .. "Saved"u8, 0x88, 2, 1000 >> 8, 1000 & 255], second.ToArray());
        Assert.Equal(first.ToArray(), second.ToArray());

        static PageLink Link(Stream stream) => new(WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true }));
    }

    /// <summary>A browser that hears the last word twice says that the connection is lost, and not that the program has ended.</summary>
    [Fact]
    public async Task The_last_word_comes_once_also_when_the_page_answers_at_once()
    {
        using var page = new QuickPage();
        using var link = new PageLink(WebSocket.CreateFromStream(page, new WebSocketCreationOptions { IsServer = true }));
        Task ends = link.Close(PageEnd.Failed);
        Assert.Equal(WebSocketMessageType.Close, (await link.Receive(new byte[10])).MessageType);
        Task answers = link.Answer();
        page.Went.SetResult();
        await Task.WhenAll(ends, answers).WaitAsync(Limit);
        Assert.Equal([0x88, 2, 4001 >> 8, 4001 & 255], page.Heard);
    }

    /// <summary>A page whose answer is here before the server hears that its own words are out, as it happens on a busy computer.</summary>
    private sealed class QuickPage : Stream
    {
        public TaskCompletionSource Went { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public List<byte> Heard { get; } = [];

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            Heard.AddRange(buffer.Span);
            return new(Went.Task);
        }

        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            byte[] answer = [0x88, 0x82, 0, 0, 0, 0, 4001 >> 8, 4001 & 255];
            answer.CopyTo(buffer);
            return new(answer.Length);
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Flush()
        {
        }
    }
}
