using System.Globalization;
using Xunit;

namespace Consolette.Tests;

/// <summary>The questions with a text, a number, a password and yes or no, asked with keys.</summary>
public sealed class PromptTests
{
    /// <summary>Runs code while the output is recorded.</summary>
    internal static string Recorded(Action run)
    {
        UiOutput output = UI.Output;
        UiRecorder log = UiOutput.Record();
        UI.Output = log;
        try
        {
            run();
        }
        finally
        {
            UI.Output = output;
        }

        return log.Text;
    }

    internal static TestInputReader Keys(string text, params ConsoleKey[] then)
    {
        var reader = new TestInputReader();
        reader.SendText(text);
        foreach (ConsoleKey key in then) reader.SendKey(key, key == ConsoleKey.Enter ? '\r' : '\0');
        return reader;
    }

    // ---------- asking ----------

    [Fact]
    public void An_answer_leaves_exactly_one_line()
    {
        string log = Recorded(() => Assert.Equal("Ann", new TextBox("Name", Keys("Ann", ConsoleKey.Enter)).Ask()));
        Assert.Equal("✓ Name  Ann\n", log);
        Assert.Equal("", Recorded(() => new TextBox("Name", Keys("Ann", ConsoleKey.Enter)).LeaveNothing().Ask()));
    }

    [Fact]
    public void Esc_throws_from_Ask_and_returns_false_from_TryAsk()
    {
        string log = Recorded(() =>
        {
            Assert.Throws<OperationCanceledException>(() => new TextBox("Name", Keys("An", ConsoleKey.Escape)).Ask());
            Assert.False(new Select<int>("Number", Keys("", ConsoleKey.Escape)).Items(1, 2).TryAsk(out int number));
            Assert.Equal(0, number);
            Assert.True(new Confirm("Sure?", Keys("y")).TryAsk(out bool yes));
            Assert.True(yes);
        });
        Assert.Equal("✗ Name  cancelled\n✗ Number  cancelled\n✓ Sure?  Yes\n", log);
    }

    [Fact]
    public void Ctrl_C_throws_from_both()
    {
        Recorded(() =>
        {
            foreach (bool tryAsk in new[] { false, true })
            {
                var reader = new TestInputReader();
                reader.SendKey(ConsoleKey.C, '\x03', ConsoleModifiers.Control);
                var box = new TextBox("Name", reader);
                Assert.Throws<OperationCanceledException>(() => tryAsk ? box.TryAsk(out _).ToString() : box.Ask());
            }
        });
    }

    [Fact]
    public void A_cancelled_token_stops_the_question()
    {
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        Assert.Throws<OperationCanceledException>(() => new TextBox("Name", Keys("a", ConsoleKey.Enter)).Ask(stop.Token));
    }

    [Fact]
    public void A_wrong_answer_is_explained_and_the_message_goes_away_when_it_is_right()
    {
        TextBox box = new TextBox("Name").Validate(x => x.Length < 3 ? "At least 3 letters" : null).Type("An");
        Assert.DoesNotContain("letters", box.ToText()); // not before the user is done
        box.Press(ConsoleKey.Enter);
        Shown.Is("""
            ? Name  An
            ✗ At least 3 letters
            """, box);
        Shown.Is("? Name  Ann", box.Type("n"));
        Shown.Is("✓ Name  Ann", box.Press(ConsoleKey.Enter));
    }

    [Fact]
    public void The_check_with_a_message_and_more_than_one_check_work()
    {
        TextBox box = new TextBox("Name").Validate(x => x.Length > 1, "Too short").Validate(x => !x.Contains(' '), "No blanks");
        Assert.Contains("Too short", box.Type("a").Press(ConsoleKey.Enter).ToText());
        Assert.Contains("No blanks", box.Type(" b").Press(ConsoleKey.Enter).ToText());
        Assert.Contains("✓ Name  ab", box.Press(ConsoleKey.LeftArrow).Press(ConsoleKey.Backspace).Press(ConsoleKey.Enter).ToText());
    }

    [Fact]
    public void A_slow_check_can_refuse_the_answer()
    {
        int calls = 0;
        string log = Recorded(() => Assert.Equal("ann2", new TextBox("User", Keys("ann\r2\r"))
            .ValidateAsync(async (name, stop) =>
            {
                calls++;
                await Task.Delay(5, stop);
                return name == "ann" ? "This name is taken" : null;
            })
            .Ask()));
        Assert.Equal(2, calls);
        Assert.Equal("✓ User  ann2\n", log);
    }

    [Fact]
    public void The_time_limit_takes_the_default()
    {
        Recorded(() =>
        {
            TimeSpan soon = TimeSpan.FromMilliseconds(30);
            Assert.Equal("app", new TextBox("Name", new TestInputReader()).Default("app").Timeout(soon).Ask());
            Assert.True(new Confirm("Go on?", new TestInputReader()).Default(true).Timeout(soon).Ask());
            Assert.Throws<TimeoutException>(() => new NumberBox("Number", new TestInputReader()).Timeout(soon).Ask());
            string late = Assert.Throws<TimeoutException>(() => new NumberBox("Port", new TestInputReader()).Default(80).Validate(x => x == 80 ? "It is taken" : null).Timeout(soon).Ask()).Message;
            Assert.Equal("No answer to \"Port\" in time: It is taken", late);
        });
    }

    [Fact]
    public void A_question_can_be_asked_again()
    {
        Recorded(() =>
        {
            var box = new TextBox("Name", Keys("a\rb\r"));
            Assert.Equal("a", box.Ask());
            Assert.Equal("b", box.Ask());
        });
    }

    // ---------- looks ----------

    [Fact]
    public void The_looks_differ_and_stay_one_line_after_the_answer()
    {
        Shown.Presets<PromptStyle>(typeof(PromptStyles), style => new TextBox("Name").Style(style).Type("Ann"));
        Assert.True(PromptStyles.All.Count >= 7);
        foreach (PromptStyle style in PromptStyles.All)
        {
            Assert.Single(new TextBox("Name").Style(style).Type("Ann").Press(ConsoleKey.Enter).ToText().TrimEnd('\n').Split('\n'));
        }
    }

    [Fact]
    public void The_boxed_look_puts_the_question_into_the_frame() => Shown.Is("""
        ╭─ Name ───────────────────────────────────╮
        │ Ann                                      │
        ╰──────────────────────────────────────────╯
          Your first name is enough.
        """, new TextBox("Name").Help("Your first name is enough.").Style(PromptStyles.Boxed).Type("Ann"));

    [Fact]
    public void A_question_can_stand_in_other_components() => Shown.Is("""
        ╭─ Setup ────────────────╮
        │ ? Name  Ann            │
        ╰────────────────────────╯
        """, new Pane(new TextBox("Name").Type("Ann")).Title("Setup"));

    [Theory]
    [InlineData(200)]
    [InlineData(80)]
    [InlineData(40)]
    [InlineData(12)]
    [InlineData(5)]
    [InlineData(1)]
    public void No_look_is_wider_than_the_window(int width)
    {
        foreach (PromptStyle style in PromptStyles.All)
        {
            TextBox box = new TextBox("A long question about a name?").Help("Some help.").Validate(_ => "This is wrong").Style(style).Type("日本語 and more").Press(ConsoleKey.Enter);
            (int columns, int rows) = box.Measure(width);
            Assert.InRange(columns, 1, width);
            Assert.Equal(rows, box.Rows(width));
        }
    }

    // ---------- text ----------

    [Theory]
    [InlineData(ConsoleKey.A, "Xone two")] // start
    [InlineData(ConsoleKey.E, "one twoX")] // end
    [InlineData(ConsoleKey.W, "one X")] // removes a word
    [InlineData(ConsoleKey.U, "X")] // removes everything before the cursor
    [InlineData(ConsoleKey.LeftArrow, "one Xtwo")] // one word to the left
    public void Control_keys_edit_the_line(ConsoleKey key, string expected) =>
        Assert.Equal(expected, new TextBox().Type("one two").Press(key, ConsoleModifiers.Control).Type("X").Text);

    [Theory]
    [InlineData("press #️⃣", 6)] // # and two marks are one emoji
    [InlineData("1 *️⃣2️⃣", 2)]
    [InlineData("to a#️⃣", 3)]
    [InlineData("a 👩‍👩‍👧", 2)]
    [InlineData("no cafe\u0301", 3)]
    [InlineData("one (two)", 5)]
    public void A_jump_over_a_word_never_stops_in_a_sign(string text, int start)
    {
        TextBox box = new TextBox().Type(text).Press(ConsoleKey.LeftArrow, ConsoleModifiers.Control);
        Assert.Equal(start, box.CursorPosition);
        Assert.Equal(text.TrimEnd(')').Length, box.Press(ConsoleKey.RightArrow, ConsoleModifiers.Control).CursorPosition);
        Assert.Equal(text[..start], box.Press(ConsoleKey.End).Press(ConsoleKey.W, ConsoleModifiers.Control).Text);
    }

    [Fact]
    public void Text_after_the_cursor_can_be_removed_and_put_back()
    {
        TextBox box = new TextBox().Type("one two").Press(ConsoleKey.LeftArrow, ConsoleModifiers.Alt).Press(ConsoleKey.K, ConsoleModifiers.Control);
        Assert.Equal("one ", box.Text);
        Assert.Equal("one two", box.Press(ConsoleKey.Y, ConsoleModifiers.Control).Text);
        Assert.Equal("e two", box.Press(ConsoleKey.Home).Press(ConsoleKey.Delete).Press(ConsoleKey.D, ConsoleModifiers.Control).Text);
        Assert.Equal(" two", box.Press(ConsoleKey.Delete, ConsoleModifiers.Control).Text);
    }

    [Fact]
    public void Suggestions_are_taken_with_tab_or_the_right_arrow()
    {
        TextBox box = new TextBox("Branch").Suggest("main", "feature/login", "feature/logout").Type("fea");
        Shown.Is("""
            ? Branch  feature/login
                feature/login
                feature/logout
            """, box);
        Assert.Equal("fea", box.Text);
        Assert.Equal("feature/logout", box.Press(ConsoleKey.DownArrow).Press(ConsoleKey.Tab).Text);
        Assert.Equal("main", new TextBox().Suggest("main").Type("M").Press(ConsoleKey.RightArrow).Text);
        Assert.Equal("fe", new TextBox().Suggest(typed => [typed + "x"]).Type("fe").Text);
    }

    [Fact]
    public void The_history_brings_old_answers_back()
    {
        List<string> history = ["one", "two"];
        TextBox box = new TextBox("Command").History(history).Type("new").Press(ConsoleKey.UpArrow);
        Assert.Equal("two", box.Text);
        Assert.Equal("one", box.Press(ConsoleKey.UpArrow).Press(ConsoleKey.UpArrow).Text);
        Assert.Equal("new", box.Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow).Text);
        box.Press(ConsoleKey.Enter);
        Assert.Equal(["one", "two", "new"], history);
    }

    [Fact]
    public void Only_fixed_answers_are_taken()
    {
        TextBox box = new TextBox("Environment").OneOf("dev", "staging", "prod").Default("dev").Type("test").Press(ConsoleKey.Enter);
        Shown.Is("""
            ? Environment ([dev] / staging / prod)  test
            ✗ Please type one of these: dev, staging, prod
            """, box);
        Shown.Is("✓ Environment  prod", box.Press(ConsoleKey.U, ConsoleModifiers.Control).Type("PROD").Press(ConsoleKey.Enter));
    }

    [Fact]
    public void A_required_text_and_a_default()
    {
        Assert.Contains("✗ Please type something", new TextBox("Name").Required().Press(ConsoleKey.Enter).ToText());
        Shown.Is("? Name (app)", new TextBox("Name").Default("app").Required());
        Shown.Is("✓ Name  app", new TextBox("Name").Default("app").Required().Press(ConsoleKey.Enter));
        Shown.Is("✓ Name  (empty)", new TextBox("Name").Press(ConsoleKey.Enter));
        Assert.Equal("app-1", new TextBox("Name").StartWith("app").Type("-1").Text);
    }

    /// <summary>At the first start there is no old value: <c>.Default(settings.Name).Required()</c>.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void An_empty_default_is_none_where_a_text_is_needed(string nothing)
    {
        Shown.Is("""
            ? Name
            ✗ Please type something
            """, new TextBox("Name").Default(nothing).Required().Press(ConsoleKey.Enter));
        Assert.Contains("✗ Please type something", new TextArea("Notes").Required().Default(nothing).Press(ConsoleKey.D, ConsoleModifiers.Control).ToText());
        Assert.Contains("✗ Please type the password", new PasswordBox("Password").Required().Default(nothing).Press(ConsoleKey.Enter).ToText());
        Shown.Is("✓ Name  (empty)", new TextBox("Name").Default("").Press(ConsoleKey.Enter)); // here it may stay empty
    }

    // ---------- values ----------

    private static T Value<T>(string typed) where T : IParsable<T>
    {
        T value = default!;
        Recorded(() => value = new TextBox<T>("Value", Keys(typed, ConsoleKey.Enter)).Ask());
        return value;
    }

    [Fact]
    public void Any_type_that_can_be_read_from_a_text_can_be_asked()
    {
        Assert.Equal(42, Value<int>(" 42 "));
        Assert.Equal(-1.5m, Value<decimal>("-1,5"));
        Assert.Equal(1.5, Value<double>("1.5"));
        Assert.Equal(new DateOnly(2026, 12, 28), Value<DateOnly>("2026-12-28"));
        Assert.Equal(new TimeOnly(14, 30), Value<TimeOnly>("14:30"));
        Assert.Equal(TimeSpan.FromMinutes(90), Value<TimeSpan>("1h 30m"));
        Assert.Equal(TimeSpan.FromSeconds(1.5), Value<TimeSpan>("1.5s"));
        Assert.Equal(new TimeSpan(1, 30, 0), Value<TimeSpan>("01:30:00"));
        Assert.Equal(Guid.Empty, Value<Guid>(Guid.Empty.ToString()));
        Assert.True(Value<bool>("yes"));
        Assert.Equal(System.Net.IPAddress.Loopback, Value<System.Net.IPAddress>("127.0.0.1"));
    }

    [Theory]
    [InlineData("abc", "Please type a whole number")]
    [InlineData("99999999999", "This number is too big")]
    [InlineData("", "Please type a whole number")]
    public void A_text_that_does_not_fit_gets_a_friendly_message(string typed, string message) =>
        Assert.Contains("✗ " + message, new TextBox<int>("Age").Type(typed).Press(ConsoleKey.Enter).ToText());

    [Fact]
    public void Other_types_have_their_own_messages()
    {
        static string Message<T>() where T : IParsable<T> => new TextBox<T>("Value").Type("?").Press(ConsoleKey.Enter).ToText();
        Assert.Contains("a date like 2026-12-28", Message<DateOnly>());
        Assert.Contains("a time like 14:30", Message<TimeOnly>());
        Assert.Contains("a duration like 90s", Message<TimeSpan>());
        Assert.Contains("yes or no", Message<bool>());
        Assert.Contains("an ID like", Message<Guid>());
        Assert.Contains("not below 0", new TextBox<uint>("Value").Type("-5").Press(ConsoleKey.Enter).ToText());
        Assert.Contains("What?", new TextBox<Guid>("Value").WrongText("What?").Type("x").Press(ConsoleKey.Enter).ToText());
    }

    // ---------- numbers ----------

    [Fact]
    public void Numbers_have_a_range_steps_and_a_unit()
    {
        NumberBox box = new NumberBox("Memory").Range(1, 64).Unit("GB").Type("99").Press(ConsoleKey.Enter);
        Shown.Is("""
            ? Memory (1 to 64)  99  GB
            ✗ Please type a number from 1 to 64
            """, box);
        Assert.Equal(64, box.Value);
        Assert.Equal(1, new NumberBox().Range(1, 64).Press(ConsoleKey.UpArrow).Value); // the first step goes into the range
        Assert.Equal(11, new NumberBox().Default(1).Press(ConsoleKey.PageUp).Value);
        Shown.Is("✓ Memory  16 GB", new NumberBox("Memory").Unit("GB").Type("16").Press(ConsoleKey.Enter));
    }

    [Fact]
    public void Decimal_numbers_take_a_point_or_a_comma_and_keep_their_places()
    {
        Assert.Equal(13.0m, new NumberBox<decimal>().Step(0.5m).Type("12,5").Press(ConsoleKey.UpArrow).Value);
        Assert.Equal("13.0", new NumberBox<decimal>().Step(0.5m).Type("12,5").Press(ConsoleKey.UpArrow).Text);
        Assert.Equal("1.5.", new NumberBox<double>().Type("1.5.x").Text); // letters are not typed, but no sign of a number gets lost
        Assert.Equal("1.5", new NumberBox().Type("1.5").Text);
        Assert.Equal("-5-", new NumberBox().Type("-5-").Text);
    }

    [Fact]
    public void Small_and_unsigned_types_stay_in_their_range()
    {
        Assert.Equal((byte)0, new NumberBox<byte>().Press(ConsoleKey.DownArrow).Value);
        Assert.Equal((byte)255, new NumberBox<byte>().Type("255").Press(ConsoleKey.UpArrow).Value);
        Assert.Contains("not below 0", new NumberBox<uint>("Number").Type("-5").Press(ConsoleKey.Enter).ToText());
        Assert.Contains("too big", new NumberBox<byte>("Number").Type("300").Press(ConsoleKey.Enter).ToText());
    }

    // ---------- passwords ----------

    [Fact]
    public void A_password_never_shows_its_text_or_its_length()
    {
        Shown.Is("? Password  •••", new PasswordBox("Password").Type("abc"));
        Shown.Is("? Password  ***", new PasswordBox("Password").Mask('*').Type("abc"));
        Shown.Is("? Password", new PasswordBox("Password").ShowNothing().Type("abc"));
        Assert.Equal(new PasswordBox("P").Type("abc").Press(ConsoleKey.Enter).ToText(), new PasswordBox("P").Type("abcdef").Press(ConsoleKey.Enter).ToText());
        Assert.DoesNotContain("old", new PasswordBox("Password").Default("old").ToText().Replace("old one", ""));
        Assert.Contains("Please type the password", new PasswordBox("Password").Required().Press(ConsoleKey.Enter).ToText());
    }

    // ---------- yes or no ----------

    [Fact]
    public void Yes_and_no_have_keys_arrows_and_own_words()
    {
        Shown.Is("? Deploy? [y/N]", new Confirm("Deploy?"));
        Shown.Is("? Deploy? [Y/n]", new Confirm("Deploy?").Default(true));
        Shown.Is("✓ Deploy?  Yes", new Confirm("Deploy?").Press(ConsoleKey.LeftArrow).Press(ConsoleKey.Enter));
        Shown.Is("✓ Deploy?  No", new Confirm("Deploy?").Default(true).Type("n"));
        Shown.Is("✓ Keep it?  Keep", new Confirm("Keep it?").Yes("Keep").No("Delete").Type("k"));
        Shown.Is("? Keep it? [K/d]", new Confirm("Keep it?").Yes("Keep").No("Delete").Default(true));
    }

    [Fact]
    public void The_looks_of_yes_and_no_differ()
    {
        Shown.Presets<ConfirmStyle>(typeof(ConfirmStyles), style => new Confirm("Deploy?").Style(style));
        Assert.True(ConfirmStyles.All.Count >= 5);
        Shown.Is("""
            ? Deploy?  No ○● Yes
              ←→ move   Enter take   y/n answer
            """, new Confirm("Deploy?").Default(true).Style(ConfirmStyles.Toggle));
    }

    [Fact]
    public void The_settings_change_all_questions()
    {
        try
        {
            UI.Prompts.Style = PromptStyles.Arrow;
            UI.Prompts.ListStyle = SelectStyles.Bar;
            UI.Prompts.ConfirmStyle = ConfirmStyles.Radio;
            UI.Prompts.ShowKeys = false;
            Shown.Is("Name\n❯ Ann", new TextBox("Name").Type("Ann"));
            Shown.Is("Color\n┃ Red\n│ Blue", new Select<string>("Color").Items("Red", "Blue"));
            Assert.Contains("◉ No", new Confirm("Sure?").ToText());
        }
        finally
        {
            (UI.Prompts.Style, UI.Prompts.ListStyle, UI.Prompts.ConfirmStyle, UI.Prompts.ShowKeys) =
                (PromptStyles.Simple, SelectStyles.Pointer, ConfirmStyles.Simple, true);
        }
    }

    [Fact]
    public void Numbers_look_the_same_in_every_language()
    {
        CultureInfo before = CultureInfo.CurrentCulture;
        try
        {
            // Like German: a comma for the decimal places.
            var own = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            (own.NumberFormat.NumberDecimalSeparator, own.NumberFormat.NumberGroupSeparator) = (",", ".");
            CultureInfo.CurrentCulture = own;
            Shown.Is("✓ Price  1.5", new NumberBox<decimal>("Price").Type("1,5").Press(ConsoleKey.Enter));
            Shown.Is("✓ Price  1.5", new TextBox<decimal>("Price").Type("1.5").Press(ConsoleKey.Enter));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
