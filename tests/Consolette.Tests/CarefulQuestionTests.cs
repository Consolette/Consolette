using Xunit;

namespace Consolette.Tests;

/// <summary>Questions before something that cannot be undone, new passwords, and the wait for a key.</summary>
public sealed class CarefulQuestionTests
{
    private static T Asked<T>(Func<T> ask, Action<UiKeys> keys)
    {
        T? result = default;
        UI.Test(() => result = ask(), keys);
        return result!;
    }

    private static readonly ConsoleModifiers Ctrl = ConsoleModifiers.Control, Shift = ConsoleModifiers.Shift;

    // ------------------------------------------------------------------ yes and no

    [Fact]
    public void The_look_for_danger_never_marks_yes()
    {
        Shown.Is("""
            ┏━ Delete? ━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━┓
            ┃  Yes   ▐No▌                              ┃
            ┗━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━┛
              ←→ move   Enter take   y/n answer
            """, new Confirm("Delete?").Default(true).Style(ConfirmStyles.Danger), 60);
        Assert.False(Asked(() => new Confirm("Delete?").Style(ConfirmStyles.Danger).Default(true).Ask(), keys => keys.Enter()));
        Assert.True(Asked(() => new Confirm("Delete?").Style(ConfirmStyles.Danger).Ask(), keys => keys.Left().Enter()));
        Assert.True(Asked(() => new Confirm("Go on?").Style(ConfirmStyles.Buttons).Default(true).Ask(), keys => keys.Enter()));
    }

    [Fact]
    public void The_end_of_a_pipe_does_not_say_yes_to_danger()
    {
        PipeTests.With("", () => Assert.Throws<InvalidOperationException>(() => new Confirm("Delete?").Default(true).Style(ConfirmStyles.Danger).Ask()));
        PipeTests.With("y\n", () => Assert.True(new Confirm("Delete?").Style(ConfirmStyles.Danger).Ask()));
    }

    [Fact]
    public void Only_the_typed_word_says_yes()
    {
        Assert.False(Asked(() => UI.Confirm("Delete the database?", mustType: "prod"), keys => keys.See("type prod to say yes").See("Enter no").Enter()));
        Assert.True(Asked(() => UI.Confirm("Delete the database?", mustType: "prod"),
            keys => keys.Type("Prod").Enter().See("Type prod to say yes, or nothing to say no.").Backspace(4).Type("prod").See("Enter yes").Enter()));
        Assert.False(Asked(() => new Confirm("Delete?").MustType("prod").Default(true).Ask(), keys => keys.Enter()));
    }

    [Fact]
    public void A_pipe_has_to_give_the_same_word()
    {
        PipeTests.With("prod\n\nno\n", () =>
        {
            Assert.True(UI.Confirm("Delete?", mustType: "prod"));
            Assert.False(UI.Confirm("Delete?", mustType: "prod"));
            Assert.False(UI.Confirm("Delete?", mustType: "prod"));
        });
        PipeTests.With("y\ny\n", () => Assert.Throws<InvalidOperationException>(() => UI.Confirm("Delete?", mustType: "prod")));
        PipeTests.With("", () => Assert.Throws<InvalidOperationException>(() => UI.Confirm("Delete?", mustType: "prod")));
    }

    [Fact]
    public void The_word_works_in_a_form()
    {
        FormAnswers answers = Asked(() => new Form("Wipe").Confirm("sure", "Sure?", x => x.MustType("prod")).Ask(),
            keys => keys.See("type prod to say yes").Type("pro").See("  pro ").Enter().See("or nothing").Type("d").Enter().Enter());
        Assert.True(answers.Yes("sure"));
    }

    [Fact]
    public void Every_short_question_takes_a_stop_signal()
    {
        using var stop = new CancellationTokenSource();
        stop.Cancel();
        foreach (Action ask in new Action[]
        {
            () => UI.Confirm("Go on?", cancellationToken: stop.Token), () => UI.Confirm("Go on?", "yes", stop.Token), () => UI.Ask("Name", cancellationToken: stop.Token),
            () => UI.Ask<int>("Age", cancellationToken: stop.Token), () => UI.Ask("Port", 80, cancellationToken: stop.Token), () => UI.AskPassword(cancellationToken: stop.Token),
            () => UI.WaitForKey(cancellationToken: stop.Token), () => UI.Fill<TypedFormTests.Point>("Point", stop.Token),
        }) Assert.ThrowsAny<OperationCanceledException>(ask);
    }

    // ------------------------------------------------------------------ passwords

    [Fact]
    public void A_new_password_is_typed_twice()
    {
        string password = Asked(() => new PasswordBox("New password").Twice().Validate(x => x.Length < 3 ? "Too short" : null).Ask(), keys => keys
            .Type("ab").Enter().See("Too short").Type("c").Enter().See("••••••••  again").Enter().See("once more")
            .Type("abd").Enter().See("not the same").Type("abc").Tab().Type("abc").Enter());
        Assert.Equal("abc", password);
    }

    [Fact]
    public void There_is_a_way_back_to_the_first_password()
    {
        Assert.Equal("abcd", Asked(() => new PasswordBox("New password").Twice().Ask(),
            keys => keys.Type("abc").Enter().Press(ConsoleKey.Tab, with: Shift).Type("d").Enter().Type("abcd").Enter()));
        Assert.Equal("ab", Asked(() => new PasswordBox("New password").Twice().Ask(), keys => keys.Type("abc").Enter().Backspace().Backspace().Enter().Type("ab").Enter()));
    }

    [Fact]
    public void Enter_keeps_the_old_password_without_typing_it_twice() =>
        Assert.Equal("old", Asked(() => new PasswordBox("Password").Default("old").Twice().Ask(), keys => keys.Enter()));

    [Fact]
    public void A_key_shows_the_password_as_long_as_the_user_wants()
    {
        Recording log = UI.Test(() => new PasswordBox("Password").Peek().Ask(), keys => keys.Type("secret").See("••••••").See("Ctrl+T show it")
            .Press(ConsoleKey.T, with: Ctrl).See("secret").See("Ctrl+T hide it").Type("s").See("secrets").Press(ConsoleKey.T, with: Ctrl)
            .Look(window => Assert.False(window.Contains("secret"))).Press(ConsoleKey.T, with: Ctrl).Enter());
        Assert.False(log.Contains("secret"));
    }

    [Fact]
    public void Two_passwords_work_in_a_form_and_in_a_pipe()
    {
        FormAnswers answers = Asked(() => new Form("User").Password("key", "Password", x => x.Twice().Peek()).Ask(),
            keys => keys.See("Ctrl+T shows it").Type("abc").Enter().See("again").Type("ab").Tab().See("not the same").Tab().Type("c").Enter().Enter());
        Assert.Equal("abc", answers.Text("key"));
        PipeTests.With("abc\nnext\n", () =>
        {
            Assert.Equal("abc", new PasswordBox("New password").Twice().Ask());
            Assert.Equal("next", UI.Ask("Other"));
        });
    }

    [Fact]
    public void A_wrong_password_in_a_pipe_is_not_in_the_message()
    {
        InvalidOperationException? error = null;
        PipeTests.With("hunter2\n", () => error = Assert.Throws<InvalidOperationException>(() => UI.AskPassword("Password", _ => "Too short")));
        Assert.DoesNotContain("hunter2", error!.Message);
        Assert.Contains("Too short", error.Message);
    }

    // ------------------------------------------------------------------ any key

    [Fact]
    public void Any_key_goes_on()
    {
        Recording log = UI.Test(() =>
        {
            Assert.True(UI.WaitForKey());
            Assert.True(UI.WaitForKey("Look at it"));
            Assert.True(UI.WaitForKey("Again"));
            UI.Print("after");
        }, keys => keys.See("Press any key to go on").Type("x").See("Look at it").Escape().Enter());
        Assert.Equal("after", log.Text.Trim());
    }

    [Fact]
    public void The_time_runs_out_and_nobody_waits_for_it()
    {
        long started = Environment.TickCount64;
        Assert.False(Asked(() => UI.WaitForKey("Restarting, a key stops it", TimeSpan.FromSeconds(100)), keys => keys.See("a key stops it  ━━━━━━━━━━━━━━━━━━━━ 100 s")));
        Assert.True(Environment.TickCount64 - started < 20_000);
        Assert.True(Asked(() => UI.WaitForKey("Restarting", TimeSpan.FromSeconds(100)), keys => keys.Type("x")));
    }

    [Fact]
    public void The_bar_becomes_shorter()
    {
        Assert.Equal("Restarting  ━━━━━━━━━━━━━━────── 7 s", Bar(secondsLeft: 7));
        Assert.Equal("Restarting  ━━────────────────── 1 s", Bar(secondsLeft: 1));
        Assert.Equal("Restarting  7 s", Bar(secondsLeft: 7, width: 17));
    }

    private static string Bar(int secondsLeft, int width = 60) =>
        string.Join("\n", ((IQuestion)new KeyWait("Restarting", TimeSpan.FromSeconds(10))).Picture(width, 10, string.Empty, secondsLeft).Select(row => string.Concat(row.Select(part => part.Text)).TrimEnd()));

    [Fact]
    public void A_question_with_a_time_limit_can_be_tested_too() =>
        Assert.Equal(443, Asked(() => new NumberBox("Port").Default(443).Timeout(TimeSpan.FromMinutes(5)).Ask(), keys => keys.Type("80").Backspace(2).See("300 s")));

    [Fact]
    public void A_screen_reader_hears_words_and_no_bars()
    {
        UI.Plain = true;
        try
        {
            Shown.Is("Delete the database? (type prod to say yes)", new Confirm("Delete the database?").MustType("prod"));
            UI.Test(() => new PasswordBox("New password").Twice().Ask(), keys => keys.Type("a").Enter().See("New password: once more").Type("a").Enter());
            UI.Test(() => UI.WaitForKey("Restarting", TimeSpan.FromSeconds(10)), keys => keys.Look(window => Assert.Equal("Restarting 10 s", window.Text)).Enter());
        }
        finally
        {
            UI.Plain = false;
        }
    }

    [Fact]
    public void Simple_terminals_get_simple_signs()
    {
        UI.Prompts.Style = PromptStyles.Ascii;
        try
        {
            Assert.All(new Confirm("Delete?").MustType("prod").ToText(), c => Assert.True(c < 128));
            Assert.Equal("Restarting  ##########---------- 5 s", Bar(secondsLeft: 5));
        }
        finally
        {
            UI.Prompts.Style = PromptStyles.Simple;
        }
    }

    [Fact]
    public void Without_a_terminal_nobody_waits() => UI.WriteTo(MemoryScreen.Pipe(), () => Assert.False(UI.WaitForKey("Restarting", TimeSpan.FromHours(1))));
}
