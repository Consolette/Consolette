using System.Globalization;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>Everything that a program sets for somebody at the other end of a connection is for this person alone.</summary>
public sealed class VisitorTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    /// <summary>What a modern terminal at the other end can do.</summary>
    private static TerminalInfo Page(bool light = false) => new()
    {
        Name = "Browser",
        IsLight = light,
        HasLinks = true,
        CanCopy = true,
        CanNotify = true,
        HasTabProgress = true,
        TellsShiftEnter = true,
    };

    /// <summary>Runs a program and gives back what it says.</summary>
    private static T In<T>(RemotePerson person, Func<T> program)
    {
        T answer = default!;
        person.Runs(() => answer = program()).WaitAsync(Limit).GetAwaiter().GetResult();
        return answer;
    }

    // ------------------------------------------------------------------ settings

    [Fact]
    public async Task What_a_program_sets_is_for_this_person_alone()
    {
        using RemotePerson ann = new(), ian = new();
        using var together = new Barrier(2);
        _ = Move(TestLanguage.Small); // so that there is such a language
        var comma = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        (comma.NumberFormat.NumberDecimalSeparator, comma.NumberFormat.NumberGroupSeparator) = (",", ".");
        (UiTheme theme, CultureInfo culture, string language) = (UI.Theme, UI.Culture, UI.Language);
        string Settings() => $"{UI.Theme.Name} {UI.Culture.NumberFormat.NumberDecimalSeparator} {UI.Language} {UI.Emoji} {UI.Plain} {UI.TabProgress} {UI.Pictures} {UI.Prompts.ShowKeys} {UI.Prompts.Input}";
        string before = Settings();

        string seen = "", other = "";
        Task first = ann.Runs(() =>
        {
            (UI.Theme, UI.Culture, UI.Language, UI.Emoji) = (UiThemes.Ember, comma, TestLanguage.Small, false);
            (UI.TabProgress, UI.Pictures, UI.Prompts.ShowKeys, UI.Prompts.Input) = (true, PictureMode.Blocks, false, PromptInput.Terminal);
            together.SignalAndWait(Limit);
            // It is the same in the work that this program starts.
            seen = Task.Run(async () =>
            {
                await Task.Yield();
                return Settings();
            }).GetAwaiter().GetResult();
            UI.Say($"{1234.5:N1}");
            together.SignalAndWait(Limit);
        });
        Task second = ian.Runs(() =>
        {
            UI.Plain = true;
            together.SignalAndWait(Limit);
            other = Settings();
            UI.Say($"{1234.5:N1}");
            together.SignalAndWait(Limit);
        });
        await await Task.WhenAny(first, second).WaitAsync(Limit); // an error of one of them says more than the wait of the other
        await Task.WhenAll(first, second).WaitAsync(Limit);

        Assert.Equal($"{UiThemes.Ember.Name} , {TestLanguage.Small} False False True Blocks False Terminal", seen);
        Assert.Equal(before.Replace(" False " + UI.TabProgress, " True False"), other);
        Assert.Equal((theme, culture, language, before), (UI.Theme, UI.Culture, UI.Language, Settings()));
        Assert.Equal(("1.234,5", "1,234.5"), (ann.End(), ian.End()));
    }

    /// <summary>The terminal of the server is told what the server does, and what somebody sets at the other end changes nothing there.</summary>
    [Fact]
    public void The_terminal_of_the_server_hears_nothing_about_the_work_of_a_person()
    {
        using var person = new RemotePerson(info: Page());
        TimeSpan? before = UI.NotifyAfter;
        try
        {
            UI.NotifyAfter = TimeSpan.FromSeconds(30);
            StateTeller? server = StateTeller.OfConsole;
            Assert.NotNull(server);
            (TimeSpan? asSet, TimeSpan? own, TimeSpan? never) = In(person, () =>
            {
                Assert.NotSame(server, UI.Output.Teller);
                Assert.NotSame(server, UI.Output.OwnStage!.Teller);
                TimeSpan? first = UI.NotifyAfter, second = UI.NotifyAfter = TimeSpan.FromSeconds(5);
                Assert.Equal(second, UI.NotifyAfter);
                UI.NotifyAfter = null;
                return (first, second, UI.NotifyAfter);
            });
            Assert.Equal((TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(5), null), (asSet, own, never));
            Assert.Equal(TimeSpan.FromSeconds(30), UI.NotifyAfter);
        }
        finally
        {
            UI.NotifyAfter = before;
        }
    }

    /// <summary>Its keys belong to the one who sits there, and what it can do says nothing about the terminal of the person.</summary>
    [Fact]
    public async Task The_terminal_of_the_server_is_not_asked_for_the_work_of_a_person()
    {
        using var person = new RemotePerson(info: Page());
        var asked = new List<string>();
        (bool? wants, bool tab) = (TerminalQuestion.WantsState, UI.TabProgress);
        try
        {
            (TerminalQuestion.WantsState, UI.TabProgress) = (null, true);
            TerminalQuestion.Test = question =>
            {
                lock (asked) asked.Add(question);
                return null;
            };
            Task program = person.Runs(() =>
            {
                UI.Status("Load", _ => Thread.Sleep(50));
                Assert.Equal("Browser", UI.Terminal.Name);
                UI.Say(UI.Ask("Name?"));
                UI.Notify("Shop", "It is done");
            });
            person.Sees("Name?").Types("Ann\r");
            await program.WaitAsync(Limit);
        }
        finally
        {
            (TerminalQuestion.WantsState, TerminalQuestion.Test, UI.TabProgress) = (wants, null, tab);
        }

        Assert.Empty(asked);
    }

    /// <summary>The title of the window is the one of the person too, whichever output leads to it.</summary>
    [Fact]
    public async Task A_title_is_for_the_window_of_the_person()
    {
        using var person = new RemotePerson(info: Page());
        await Task.Run(() => UI.RunIn(person.Terminal, person.Terminal, null, () => // the whole program runs for them
        {
            UI.WindowTitle = "Shop";
            Assert.Equal("Shop", UI.WindowTitle!.PlainText);
            Assert.Equal("Shop", UiOutput.Console.Title!.Text);
        })).WaitAsync(Limit);
        Assert.Null(UI.WindowTitle);
        person.End();
        Assert.Contains("\e]0;Shop\a", person.Codes);
    }

    [Fact]
    public void What_nobody_sets_is_as_in_the_whole_program()
    {
        using RemotePerson ann = new(), ian = new();
        UiTheme before = UI.Theme;
        try
        {
            UI.Theme = UiThemes.Ember;
            Assert.Equal(UiThemes.Ember, In(ann, () => UI.Theme));
            Assert.Equal(UiThemes.Mono, In(ann, () => UI.Theme = UiThemes.Mono));
            Assert.Equal(UiThemes.Mono, In(ann, () => UI.Theme)); // the next program for the same person
            Assert.Equal((UiThemes.Ember, UiThemes.Ember), (In(ian, () => UI.Theme), UI.Theme));
        }
        finally
        {
            UI.Theme = before;
        }
    }

    [Fact]
    public void A_theme_of_a_person_is_nearer_than_one_around_the_whole_server()
    {
        using var person = new RemotePerson();
        using (ThemeManager.Use(UiThemes.Ember))
        {
            Assert.Equal((UiThemes.Ember, UiThemes.Mono, UiThemes.Lagoon, UiThemes.Mono), In(person, () =>
            {
                UiTheme first = UI.Theme;
                UI.Theme = UiThemes.Mono;
                UiTheme own = UI.Theme, inside;
                using (ThemeManager.Use(UiThemes.Lagoon)) inside = UI.Theme;
                return (first, own, inside, UI.Theme);
            }));
            Assert.Equal(UiThemes.Ember, UI.Theme);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public void The_theme_fits_to_the_background_of_the_person(bool? light)
    {
        using var person = new RemotePerson(info: light is { } known ? Page(known) : null);
        UiTheme expected = UiThemes.Auto.For(light == true);
        Assert.Equal((expected, light), In(person, () =>
        {
            UI.Theme = UiThemes.Auto;
            return (UI.Theme, UI.Terminal.IsLight);
        }));
    }

    [Fact]
    public void Two_people_have_light_and_dark_at_the_same_time_with_the_theme_of_the_program()
    {
        using RemotePerson day = new(info: Page(light: true)), night = new(info: Page(light: false));
        UiTheme before = UI.Theme;
        try
        {
            UI.Theme = UiThemes.Auto;
            Assert.Equal(UiThemes.Auto.For(light: true), In(day, () => UI.Theme));
            Assert.Equal(UiThemes.Auto.For(light: false), In(night, () => UI.Theme));
            Assert.Equal(UiThemes.Auto.For(light: true), In(day, () => UI.Theme));
            Assert.Equal(ThemeGlyphs.Ascii, In(day, () => { UI.Plain = true; return UI.Theme.Glyphs; }));
            Assert.NotEqual(ThemeGlyphs.Ascii, In(night, () => UI.Theme.Glyphs));
        }
        finally
        {
            UI.Theme = before;
        }
    }

    /// <summary>A word of the library in this language.</summary>
    private static string Move(string language)
    {
        TestLanguage.Use(language);
        string move = UI.Words["move"]!;
        UI.Language = "en";
        return move;
    }

    [Fact]
    public async Task Everybody_reads_the_texts_of_the_library_in_their_language()
    {
        (string small, string big) = (Move(TestLanguage.Small), Move(TestLanguage.Long));
        using RemotePerson ann = new(speaks: TestLanguage.Small), ian = new(speaks: TestLanguage.Long), evan = new();
        void Program()
        {
            UI.Language = "auto";
            UI.Select("City", ["London", "Leeds"]);
        }

        Task[] all = [ann.Runs(Program), ian.Runs(Program), evan.Runs(Program)];
        ann.Sees(small).Types("\r");
        ian.Sees(big).Types("\r");
        evan.Sees(" move").Types("\r");
        await Task.WhenAll(all).WaitAsync(Limit);
        Assert.Equal("en", UI.Language);
    }

    [Fact]
    public void A_word_of_the_program_is_there_for_everybody()
    {
        string small = Move(TestLanguage.Small);
        using var ann = new RemotePerson(speaks: TestLanguage.Small);
        Assert.Equal(small, In(ann, () => { UI.Language = "auto"; return UI.Words["move"]; }));
        try
        {
            UI.Words["move"] = "sure";
            Assert.Equal("sure", In(ann, () => UI.Words["move"])); // the words that were made before are made again
        }
        finally
        {
            UI.Words["move"] = null;
        }

        Assert.Equal(small, In(ann, () => UI.Words["move"]));
    }

    [Fact]
    public void A_word_that_the_program_sets_for_a_person_is_for_this_person_alone()
    {
        string small = Move(TestLanguage.Small);
        using RemotePerson ann = new(speaks: TestLanguage.Small), ian = new(speaks: TestLanguage.Small);
        string[] Words() => [In(ann, () => UI.Words["move"]!), In(ian, () => UI.Words["move"]!), UI.Words["move"]!];
        In(ann, () => UI.Words["move"] = "go");
        Assert.Equal(["go", "move", "move"], Words());
        foreach (RemotePerson person in new[] { ann, ian }) In(person, () => UI.Language = "auto");
        Assert.Equal(["go", small, "move"], Words()); // it stands in every language
        try
        {
            UI.Words["move"] = "sure";
            Assert.Equal(["go", "sure", "sure"], Words());
            In(ann, () => UI.Words["move"] = null);
            Assert.Equal(["sure", "sure", "sure"], Words());
            In(ann, () => UI.Words["choose"] = "take it");
            UI.Words["move"] = "yes";
            Assert.Equal(["yes", "yes", "yes"], Words());
        }
        finally
        {
            UI.Words["move"] = null;
        }

        Assert.Equal([small, small, "move"], Words());
        Assert.Equal(("take it", UI.Words["choose"]), (In(ann, () => UI.Words["choose"]), "choose"));
    }

    [Fact]
    public void A_language_that_nobody_has_added_leaves_with_the_person()
    {
        string small = Move(TestLanguage.Small);
        string? Hears(string speaks)
        {
            using var person = new RemotePerson(speaks: speaks);
            return In(person, () => { UI.Language = "auto"; return UI.Words["move"]; });
        }

        try
        {
            UI.Words["choose"] = "take it"; // so every language has words
            Assert.Equal(small, Hears(TestLanguage.Small));
            int before = UI.Words.Kept;
            for (int i = 0; i < 40; i++) Assert.Equal("move", Hears($"xx-{i}"));
            for (int i = 0; i < 40; i++) Assert.Equal(small, Hears($"{TestLanguage.Small}-{i}")); // it has the words of the wide one
            Assert.Equal(before, UI.Words.Kept);
        }
        finally
        {
            UI.Words["choose"] = null;
        }
    }

    [Fact]
    public async Task A_word_can_change_while_others_read_it()
    {
        using var end = new CancellationTokenSource();
        Task[] readers = [.. Enumerable.Range(0, 3).Select(_ => Task.Run(() => { while (!end.IsCancellationRequested) Assert.Contains(UI.Words["move"], new[] { "move", "go" }); }))];
        try
        {
            for (int i = 0; i < 3000; i++)
            {
                UI.Words[$"word {i % 50}"] = i % 100 < 50 ? "another one" : null;
                UI.Words["move"] = i % 2 == 0 ? "go" : null;
            }
        }
        finally
        {
            end.Cancel();
            for (int i = 0; i < 50; i++) UI.Words[$"word {i}"] = null;
            UI.Words["move"] = null;
        }

        await Task.WhenAll(readers).WaitAsync(Limit);
    }

    // ------------------------------------------------------------------ the terminal

    [Fact]
    public void The_terminal_is_the_one_of_the_person_and_not_the_one_of_the_server()
    {
        using RemotePerson page = new(70, 20, Page(light: true)), unknown = new();
        TerminalInfo known = In(page, () => UI.Terminal), other = In(unknown, () => UI.Terminal);
        Assert.Equal(("Browser", (70, 20), true, true, null), (known.Name, known.Size, known.IsInteractive, known.IsLight, known.BuildServer));
        Assert.True(known is { HasLinks: true, CanCopy: true, CanNotify: true, HasTabProgress: true, CanMove: true, Colors: ColorMode.TrueColor });
        Assert.Equal(("Unknown", (50, 10), null), (other.Name, other.Size, other.IsLight));
        Assert.True(other is { HasLinks: false, CanCopy: true, CanNotify: false, HasTabProgress: false, CanMove: true });
    }

    [Fact]
    public void A_copy_and_a_message_go_to_the_person()
    {
        using RemotePerson page = new(info: Page()), unknown = new();
        Assert.Equal((true, true), In(page, () => (UI.Copy("Leeds"), UI.Notify("Backup", "Done"))));
        Assert.Equal((true, false), In(unknown, () => (UI.Copy("Leeds"), UI.Notify("Backup", "Done"))));
        page.End();
        unknown.End();
        Assert.Contains("\e]52;c;TGVlZHM=\e\\", page.Codes);
        Assert.Contains("\e]777;notify;Backup;Done\e\\", page.Codes);
        Assert.DoesNotContain("notify", unknown.Codes);
    }

    [Fact]
    public async Task A_text_that_somebody_has_cut_is_not_put_in_by_anybody_else()
    {
        using RemotePerson ann = new(), evan = new();
        string first = "", second = "", console = "";
        Task one = ann.Runs(() => first = UI.Ask("Word")), other = Task.Run(() => UI.RunIn(evan.Terminal, evan.Terminal, null, () =>
        {
            second = UI.Ask("Word");
            UiOutput.Console.Copied = "of Evan"; // the console of the program is their terminal here
            console = $"{UI.Output.Copied}, {UiOutput.Console.Copied}";
        }));
        ann.Sees("Word").Types("plan").Sees("plan").Types("\x01\x01\x18").Misses("plan"); // Ctrl+A at the start marks everything, Ctrl+X cuts it
        evan.Sees("Word").Types("\x16x\r"); // Ctrl+V
        ann.Types("\x16\x16\r");
        await Task.WhenAll(one, other).WaitAsync(Limit);
        Assert.Equal(("planplan", "x", "of Evan, of Evan", "plan"), (first, second, console, ann.Terminal.Copied));
    }

    [Fact]
    public async Task Shift_and_Enter_begin_a_new_line_where_the_terminal_can_tell_them()
    {
        using RemotePerson page = new(info: Page()), unknown = new();
        string text = "";
        void Program() => text = new TextArea("Message").EnterSends().Ask();
        Task first = page.Runs(Program);
        page.Sees("Shift+Enter new line").Types("a\e[13;2ub\r");
        await first.WaitAsync(Limit);
        Assert.Equal("a\nb", text);
        Assert.Contains(KeyDecoder.TellAll, page.Codes);
        Task second = unknown.Runs(Program);
        unknown.Sees("Ctrl+J new line").Types("a\nb\r");
        await second.WaitAsync(Limit);
        Assert.Equal("a\nb", text);
        Assert.DoesNotContain(KeyDecoder.TellAll, unknown.Codes);
    }

    [Fact]
    public void A_program_can_write_somewhere_else_for_a_while()
    {
        using var person = new RemotePerson();
        var writer = new StringWriter();
        UiOutput before = UI.Output;
        Assert.True(In(person, () =>
        {
            UiOutput own = UI.Output;
            UI.Output = UiOutput.To(writer);
            UI.Say("to the file");
            UI.Output = own;
            UI.Say("to the person");
            return ReferenceEquals(own, person.Terminal);
        }));
        Assert.Equal("to the person", person.End());
        Assert.Equal("to the file", writer.ToString().Trim());
        Assert.Same(before, UI.Output);
    }

    // ------------------------------------------------------------------ keys

    [Fact]
    public async Task A_key_works_while_something_moves()
    {
        using var person = new RemotePerson(60);
        using var pressed = new ManualResetEventSlim();
        Task run = person.Runs(() => UI.Progress(progress =>
        {
            progress.On("p", "pause", pressed.Set);
            progress.Add("Copying", 2).Advance();
            Assert.True(pressed.Wait(Limit));
        }));
        person.Sees("p pause").Types("p");
        await run.WaitAsync(Limit);
    }

    [Fact]
    public async Task Ctrl_C_ends_the_work_of_a_command_and_its_shell_goes_on()
    {
        using var person = new RemotePerson(60);
        int code = -1;
        Task run = person.Runs(() => code = UI.App("shop", "Sells things")
            .Command("wait", "Waits", c => c.Do(async token =>
            {
                UI.Say("waiting");
                await Task.Delay(Timeout.Infinite, token);
            }))
            .Shell("shop> ").Run([]));
        person.Sees("shop>").Types("wait\r").Sees("waiting").Types("\x03").Sees("shop> \n".TrimEnd()).Types("exit\r");
        await run.WaitAsync(Limit);
        Assert.Equal(0, code);
    }

    [Fact]
    public async Task What_a_command_says_is_for_the_person_who_has_typed_it()
    {
        using var person = new RemotePerson(60, height: 20);
        Task run = person.Runs(() => UI.App("shop", "Sells things").Json()
            .Command("list", "Shows them", c => c.Do(() =>
            {
                UI.Heading("In the shop");
                string town = UI.Ask("Which town?");
                Assert.True(UI.Copy(town));
                UI.Table(["Item", "In stock"], [["Apple", 3]]);
            }))
            .Command("sell", "Sells one", c => c.Do(() => throw new UiAppException("It is closed.")))
            .Shell("shop> ").Run([]));
        person.Sees("shop>").Types("lst\r").Sees("--help\nshop>").Types("sell\r").Sees("closed.\nshop>");
        person.Types("list --json\r").Sees("Which town?").Types("London\r").Sees("]\nshop>").Types("exit\r");
        await run.WaitAsync(Limit);
        string text = person.End();
        Assert.Contains("\e]52;c;TG9uZG9u", person.Codes);
        Assert.Equal("""
            shop  Sells things
            Type help to see the commands, and exit to leave.
            shop> lst
            ✗ "shop" has no command "lst". Did you mean shop list?
            Help: shop --help
            shop> sell
            ✗ It is closed.
            shop> list --json
            In the shop
            ✓ Which town?  London
            [
              {
                "item": "Apple",
                "inStock": 3
              }
            ]
            shop> exit
            """, text.TrimEnd());
    }

    [Fact]
    public async Task Ctrl_C_takes_back_the_steps_of_a_list_and_ends_only_this_program()
    {
        using var person = new RemotePerson(60);
        var log = new List<string>();
        Task run = person.Runs(() => new TaskList()
            .Add("Copy", () => log.Add("copied")).Undo(() => log.Add("taken back"))
            .Add("Wait", step => Task.Delay(Timeout.Infinite, step.Token))
            .Run());
        person.Sees("Wait").Types("\x03");
        OperationCanceledException end = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Limit));
        Assert.True(PromptLoop.IsFromUser(end));
        Assert.Equal(["copied", "taken back"], log);
    }

    /// <summary>The first Ctrl+C is for a marked text, but only as long as there is one.</summary>
    [Fact]
    public async Task Ctrl_C_ends_the_work_after_a_window_that_was_closed_with_a_marked_text()
    {
        using var person = new RemotePerson(60);
        Task run = person.Runs(() =>
        {
            TextBox city = new TextBox("City").StartWith("London");
            UI.FullScreen(() => city, keys => keys.On("F6", "close", keys.Close));
            new TaskList().Add("Copy", () => { }).Undo(() => { }).Add("Wait", step => Task.Delay(Timeout.Infinite, step.Token)).Run();
        });
        person.Sees("London").Types("\e[1;6D").Sees("Ctrl+X").Types("\e[17~").Sees("Wait").Types("\x03"); // Ctrl+Shift+Left marks the word
        OperationCanceledException end = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Limit));
        Assert.True(PromptLoop.IsFromUser(end));
    }

    /// <summary>A program can keep a recording for everybody. Whoever goes away while it is made must not leave a half of it to the others.</summary>
    [Fact]
    public async Task What_runs_in_the_memory_is_not_ended_with_the_connection()
    {
        var keys = new StreamKeys();
        keys.End();
        var screen = new MemoryScreen(30, 4);
        string tested = string.Empty;
        await Task.Run(() => UI.WriteTo(new RemoteTerminal(Stream.Null, keys, () => (40, 10), ColorMode.None), () =>
        {
            screen.Run(Work);
            tested = UI.Test(Work).Text;
        })).WaitAsync(Limit);
        Assert.Equal("✓ Copy    0 ms\n✓ Upload  0 ms", screen.Text);
        Assert.Contains("✓ Upload", tested);
    }

    [Fact]
    public async Task Ctrl_C_waits_for_the_end_of_what_runs_in_the_memory()
    {
        using var person = new RemotePerson();
        var screen = new MemoryScreen(30, 4);
        string answer = string.Empty;
        Task run = person.Types("\x03").Runs(() =>
        {
            screen.Run(Work);
            answer = UI.Ask("Name");
        });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Limit));
        Assert.Equal("✓ Copy    0 ms\n✓ Upload  0 ms", screen.Text);
        Assert.Empty(answer);
    }

    private static void Work() => new TaskList().Add("Copy", () => Thread.Sleep(20)).Undo(() => { }).Add("Upload", () => Thread.Sleep(20)).Run();

    [Fact]
    public async Task Any_key_is_one_of_the_person_also_on_a_build_server()
    {
        string? before = Environment.GetEnvironmentVariable("CI");
        try
        {
            Environment.SetEnvironmentVariable("CI", "true");
            using RemotePerson ann = new(), ian = new();
            bool pressed = false, plain = false;
            Task first = ann.Runs(() => pressed = UI.WaitForKey("Press a key"));
            ann.Sees("Press a key").Types("x");
            Task second = ian.Runs(() =>
            {
                UI.Plain = true;
                plain = UI.WaitForKey("Press a key");
            });
            ian.Sees("Press a key").Types("x");
            await Task.WhenAll(first, second).WaitAsync(Limit);
            Assert.True(pressed && plain);
        }
        finally
        {
            Environment.SetEnvironmentVariable("CI", before);
        }
    }

    // ------------------------------------------------------------------ lines

    /// <summary>A program in plain mode, for a screen reader: it asks for whole lines.</summary>
    private static async Task<(T Answer, RemotePerson Person)> InLines<T>(Func<T> program, Action<RemotePerson> types, RemotePerson person)
    {
        T answer = default!;
        Task run = person.Runs(() =>
        {
            UI.Plain = true;
            answer = program();
        });
        types(person);
        await run.WaitAsync(Limit);
        return (answer, person);
    }

    [Fact]
    public async Task Lines_are_shown_while_they_are_typed()
    {
        using var person = new RemotePerson();
        (string answer, _) = await InLines(() => UI.Ask("Name"), p => p.Sees(">").Types("Anx\x7fn 日本\x7f👍🏽").Sees("Ann 日👍🏽").Types("\x7f\x7f\r\n"), person);
        Assert.Equal("Ann", answer.Trim());
        Assert.Contains("> Ann", person.End());
    }

    [Fact]
    public async Task Ctrl_U_empties_the_line_and_a_line_feed_ends_it_too()
    {
        using var person = new RemotePerson();
        ((string, string) answer, _) = await InLines(() => (UI.Ask("Name"), UI.Ask("City")),
            p => p.Sees(">").Types("Evan").Sees("> Evan").Types("\x15Ian\n").Sees("City").Types("Leeds\r\n"), person);
        Assert.Equal(("Ian", "Leeds"), answer);
    }

    [Fact]
    public async Task Nobody_sees_a_password_that_is_typed_as_a_line()
    {
        using var person = new RemotePerson();
        (string answer, _) = await InLines(() => UI.AskPassword("Password"), p => p.Sees(">").Types("secxr\x7f\x7fret\r"), person);
        Assert.Equal("secret", answer);
        person.End();
        Assert.All(["s", "e", "c", "*"], sign => Assert.DoesNotContain("> " + sign, person.Codes));
    }

    [Fact]
    public async Task Ctrl_D_ends_a_text_of_several_lines()
    {
        using var person = new RemotePerson();
        (string answer, _) = await InLines(() => new TextArea("Note").Ask(), p => p.Sees(">").Types("one\rtwo\r\x04"), person);
        Assert.Equal("one\ntwo", answer);
    }

    [Theory]
    [InlineData("\x03")]
    [InlineData(null)]
    public async Task Ctrl_C_and_the_end_of_the_connection_end_a_line(string? keys)
    {
        using var person = new RemotePerson();
        Task run = person.Runs(() =>
        {
            UI.Plain = true;
            UI.Ask("Name");
        });
        person.Sees(">");
        if (keys is null) person.HangsUp();
        else person.Types(keys);
        Assert.True(PromptLoop.IsFromUser(await Assert.ThrowsAnyAsync<OperationCanceledException>(() => run.WaitAsync(Limit))));
    }

    [Fact]
    public async Task A_shell_of_commands_reads_lines_too()
    {
        using var person = new RemotePerson(60);
        int code = -1;
        Task run = person.Runs(() =>
        {
            UI.Plain = true;
            code = UI.App("shop", "Sells things").Command("hello", "Says hello", c => c.Do(() => UI.Say("Hello Ann"))).Shell("shop> ").Run([]);
        });
        person.Sees("shop>").Types("hello\r").Sees("Hello Ann").Types("exit\r");
        await run.WaitAsync(Limit);
        Assert.Equal(0, code);
    }

    // ------------------------------------------------------------------ files and programs of the server

    [Fact]
    public async Task Nobody_at_the_other_end_gets_an_editor()
    {
        using var person = new RemotePerson(60);
        string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName()), text = "";
        Task run = person.Runs(() => text = new TextArea("Note").EditIn($"touch {file} #").Ask());
        person.Sees("Ctrl+D").Types("a\x0f\eOSb").Sees("ab").Types("\x04"); // Ctrl+O and F4
        await run.WaitAsync(Limit);
        Assert.Equal("ab", text);
        Assert.DoesNotContain("editor", person.Codes);
        Assert.False(File.Exists(file));
    }

    /// <summary>
    /// The command <c>mcp</c> is for an agent at the input of the program, and that is not the one of a person here. It only says what it is, and not
    /// where the program is on the server.
    /// </summary>
    [Fact]
    public async Task Nobody_at_the_other_end_gets_the_server_for_agents()
    {
        using var person = new RemotePerson(80, height: 20);
        UiCommandBase app = UI.App("shop", "Sells things").Mcp().Command("list", "Shows them", c => c.Do(() => { }));
        Task run = Task.Run(() => UI.RunIn(person.Terminal, person.Terminal, null, () => UI.WriteTo(UiOutput.Console, () => app.Run(["mcp"]))));
        person.Sees("\"command\": \"shop\"").Sees("list  Shows them");
        await run.WaitAsync(Limit);
    }

    [Fact]
    public async Task Older_answers_are_kept_for_this_person_and_not_in_a_file()
    {
        using RemotePerson ann = new(), ian = new();
        string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        string second = "", other = "";
        string City(string name) => new TextBox(name).History(file).Ask();
        Task run = ann.Runs(() => (_, second) = (City("First"), City("Second")));
        ann.Sees("? First").Types("Leeds\r").Sees("? Second").Types("\e[A").Sees("? Second  Leeds").Types("\r");
        await run.WaitAsync(Limit);
        run = ian.Runs(() => other = City("First"));
        ian.Sees("? First").Types("\e[ADurham\r");
        await run.WaitAsync(Limit);
        Assert.Equal(("Leeds", "Durham", false), (second, other, File.Exists(file)));
    }

    [Fact]
    public void A_log_in_a_view_takes_only_the_lines_of_this_person()
    {
        using RemotePerson ann = new(60), ian = new(60);
        string file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        try
        {
            string view = In(ann, () =>
            {
                var lines = new LogView();
                UI.Log.AlsoTo(file).Into(lines);
                UI.Log.Info("for Ann");
                ian.Runs(() => UI.Log.Info("for Ian")).WaitAsync(Limit).GetAwaiter().GetResult();
                return lines.TextOf(60);
            });
            Assert.Contains("for Ann", view);
            Assert.DoesNotContain("for Ian", view);
            Assert.Contains("for Ian", ian.End());
            ((RemoteTerminal)ann.Terminal).Person.End(); // the file is closed with the program
            Assert.Contains("for Ann", File.ReadAllText(file));
            In(ann, () => { UI.Log.Info("late"); return true; });
            Assert.DoesNotContain("late", File.ReadAllText(file));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
