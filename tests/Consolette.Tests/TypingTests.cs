using System.Text;
using System.Text.RegularExpressions;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Everything about typing: key codes, the cursor, undo, suggestions, the history, patterns, colors and the chat.</summary>
public sealed class TypingTests
{
    // ---------- key codes ----------

    private static List<ConsoleKeyInfo> Decoded(string bytes)
    {
        var keys = new KeyDecoder();
        keys.Add(Encoding.UTF8.GetBytes(bytes));
        keys.Finish();
        var all = new List<ConsoleKeyInfo>();
        while (keys.HasKey) all.Add(keys.Next());
        return all;
    }

    [Theory]
    [InlineData("\e[I")] // the window has the focus
    [InlineData("\e[<0;10;5M")] // the mouse
    [InlineData("\e[99;3~")]
    [InlineData("\e[1;5R")] // the place of the cursor
    [InlineData("\eOz")]
    [InlineData("\e[?62;4c")]
    [InlineData("\e[57441;2u")] // Shift alone
    [InlineData("\e[27~")]
    [InlineData("\e[30~")]
    [InlineData("\e[35~")]
    public void A_code_without_a_meaning_gives_no_key(string code)
    {
        Assert.Empty(Decoded(code));
        Assert.Equal("ab", string.Concat(Decoded("a" + code + "b").Select(key => key.KeyChar)));
    }

    [Theory]
    [InlineData("\e[13;2u", ConsoleKey.Enter, ConsoleModifiers.Shift, '\r')]
    [InlineData("\e[27;2;13~", ConsoleKey.Enter, ConsoleModifiers.Shift, '\r')]
    [InlineData("\n", ConsoleKey.Enter, ConsoleModifiers.Control, '\n')]
    [InlineData("\e\r", ConsoleKey.Enter, ConsoleModifiers.Alt, '\r')]
    [InlineData("\e[99;5u", ConsoleKey.C, ConsoleModifiers.Control, '\x03')]
    [InlineData("\e[27u", ConsoleKey.Escape, ConsoleModifiers.None, '\x1b')]
    [InlineData("\x1f", ConsoleKey.D7, ConsoleModifiers.Control, '\x1f')]
    [InlineData("\ez", ConsoleKey.Z, ConsoleModifiers.Alt, 'z')]
    [InlineData("\e\e[D", ConsoleKey.LeftArrow, ConsoleModifiers.Alt, '\0')]
    [InlineData("\e[1;5C", ConsoleKey.RightArrow, ConsoleModifiers.Control, '\0')]
    [InlineData("\e[15~", ConsoleKey.F5, ConsoleModifiers.None, '\0')]
    [InlineData("\e[21;2~", ConsoleKey.F10, ConsoleModifiers.Shift, '\0')]
    [InlineData("\e[24~", ConsoleKey.F12, ConsoleModifiers.None, '\0')]
    [InlineData("\e[25~", ConsoleKey.F13, ConsoleModifiers.None, '\0')]
    [InlineData("\e[26~", ConsoleKey.F14, ConsoleModifiers.None, '\0')]
    [InlineData("\e[28~", ConsoleKey.F15, ConsoleModifiers.None, '\0')]
    [InlineData("\e[29~", ConsoleKey.F16, ConsoleModifiers.None, '\0')]
    [InlineData("\e[31~", ConsoleKey.F17, ConsoleModifiers.None, '\0')]
    [InlineData("\e[32~", ConsoleKey.F18, ConsoleModifiers.None, '\0')]
    [InlineData("\e[33~", ConsoleKey.F19, ConsoleModifiers.None, '\0')]
    [InlineData("\e[34;5~", ConsoleKey.F20, ConsoleModifiers.Control, '\0')]
    [InlineData("\e[57363u", ConsoleKey.Applications, ConsoleModifiers.None, '\0')] // the key with a small menu on it
    [InlineData("\eOP", ConsoleKey.F1, ConsoleModifiers.None, '\0')]
    [InlineData("\eOM", ConsoleKey.Enter, ConsoleModifiers.None, '\r')]
    [InlineData("\eOu", ConsoleKey.D5, ConsoleModifiers.None, '5')]
    [InlineData("\e[57404u", ConsoleKey.D5, ConsoleModifiers.None, '5')]
    [InlineData("\e[Z", ConsoleKey.Tab, ConsoleModifiers.Shift, '\t')]
    public void A_known_code_is_one_key(string code, ConsoleKey key, ConsoleModifiers held, char character)
    {
        ConsoleKeyInfo one = Assert.Single(Decoded(code));
        Assert.Equal((key, held, character), (one.Key, one.Modifiers, one.KeyChar));
    }

    private static List<ConsoleKeyInfo> Read(params ConsoleKeyInfo[] waiting)
    {
        var keys = new Queue<ConsoleKeyInfo>(waiting);
        var all = new List<ConsoleKeyInfo>();
        while (true)
        {
            if (TypedAhead.TryTake(out ConsoleKeyInfo early)) all.Add(early);
            else if (keys.Count > 0) all.Add(KeyCodes.Whole(keys.Dequeue(), () => keys.Count > 0, keys.Dequeue));
            else return all;
        }
    }

    private static ConsoleKeyInfo[] Letters(string text) =>
        [.. text.Select(c => new ConsoleKeyInfo(c, c == '\e' ? ConsoleKey.Escape : KeyDecoder.KeyOf(c), false, false, false))];

    [Fact]
    public void Codes_that_come_letter_by_letter_are_put_together()
    {
        // What .NET gives for a code that it does not know.
        Assert.Equal(default, Assert.Single(Read(Letters("\e[I"))));
        Assert.Equal([ConsoleKey.A, default, ConsoleKey.B], Read(Letters("a\e[99;3~b")).Select(key => key.Key));
        Assert.Equal([ConsoleKey.Escape], Read(Letters("\e")).Select(key => key.Key));
        Assert.Equal([ConsoleKey.Escape, ConsoleKey.A], Read(Letters("\ea")).Select(key => key.Key));
        ConsoleKeyInfo shiftEnter = Assert.Single(Read(Letters("\e[13;2u")));
        Assert.Equal((ConsoleKey.Enter, ConsoleModifiers.Shift), (shiftEnter.Key, shiftEnter.Modifiers));
    }

    [Theory]
    [InlineData("\e[", "A")]
    [InlineData("\e[", "<65;10;5M")]
    [InlineData("\e[13", ";2u")]
    [InlineData("\e[1;", "5C")]
    [InlineData("\e[<0;1", "0;5M")]
    public void Codes_that_come_in_pieces_over_a_slow_line_are_one_key(string first, string rest)
    {
        // Letter by letter, as .NET gives them.
        var keys = new Queue<ConsoleKeyInfo>(Letters(first));
        long began = 0;
        ConsoleKeyInfo one = KeyCodes.Whole(keys.Dequeue(), () =>
        {
            if (keys.Count > 0) return true;
            if (began == 0) began = System.Diagnostics.Stopwatch.GetTimestamp();
            if (System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds < 100) return false;
            foreach (ConsoleKeyInfo key in Letters(rest)) keys.Enqueue(key);
            return true;
        }, keys.Dequeue);
        Assert.Empty(keys);
        Assert.False(TypedAhead.TryTake(out _));

        // As bytes, from /dev/tty or a connection.
        var screen = new MemoryScreen();
        var decoder = new KeyDecoder(screen.Clock);
        decoder.Add(Encoding.UTF8.GetBytes(first));
        screen.Wait(0.4);
        decoder.Pause();
        Assert.False(decoder.HasKey);
        decoder.Add(Encoding.UTF8.GetBytes(rest));
        Assert.Equal(one, decoder.HasKey ? decoder.Next() : default);
        Assert.False(decoder.HasKey);
    }

    // Everything that the library asks a terminal, and "d" is a key that deletes something in many programs.
    private const string Answers = "\e]11;rgb:1e1e/dede/2e2e\e\\\e]7501;?\a\e_Gi=31;OK\e\\\e[6;20;10t\e[?62;4;22c";

    /// <summary>The terminal did not answer in time, so its answers can come at any moment.</summary>
    private static void WhileAnswersAreMissing(Action work)
    {
        bool? before = TerminalQuestion.WantsState;
        TerminalQuestion.Test = _ => [];
        try
        {
            TerminalQuestion.AskPictures();
            Assert.True(TerminalQuestion.IsMissing);
            work();
        }
        finally
        {
            (TerminalQuestion.Test, TerminalQuestion.WantsState) = (null, before);
            while (TypedAhead.TryTake(out _)) { }
        }
    }

    private static string Names(IEnumerable<ConsoleKeyInfo> keys) =>
        string.Join(" ", keys.Where(key => key != default).Select(key => (key.Modifiers.HasFlag(ConsoleModifiers.Alt) ? "Alt+" : "") + (key.KeyChar < ' ' ? key.Key : key.KeyChar)));

    [Fact]
    public void An_answer_of_the_terminal_that_comes_too_late_is_not_typed()
    {
        // A slow line cuts it anywhere, also in the middle of its first code.
        for (int cut = 0; cut <= Answers.Length; cut++)
        {
            WhileAnswersAreMissing(() =>
            {
                var screen = new MemoryScreen();
                var decoder = new KeyDecoder(screen.Clock) { TakesAnswers = true };
                decoder.Add(Encoding.ASCII.GetBytes("An" + Answers[..cut]));
                screen.Wait(0.05);
                decoder.Pause();
                decoder.Add(Encoding.ASCII.GetBytes(Answers[cut..] + "n\r"));
                Assert.Equal((cut, "A n n Enter"), (cut, Names(decoder.TakeRest())));
                Assert.False(TerminalQuestion.IsMissing); // the last answer was there
                Assert.True(TerminalQuestion.WantsState);
            });
        }

        // .NET gives it letter by letter, and Esc with the next letter often as one key with Alt.
        WhileAnswersAreMissing(() => Assert.Equal("A n n", Names(Read(Letters("An" + Answers + "n")))));
        WhileAnswersAreMissing(() => Assert.Equal("A n n", Names(Read(WithAlt("An" + Answers + "n")))));
    }

    private static ConsoleKeyInfo[] WithAlt(string text) => [.. Regex.Matches(text, "\e[^\e]|.", RegexOptions.Singleline)
        .Select(piece => new ConsoleKeyInfo(piece.Value[^1], KeyDecoder.KeyOf(piece.Value[^1]), shift: false, alt: piece.Length == 2, control: false))];

    [Theory]
    [InlineData("\e]", "Alt+]")]
    [InlineData("\e_", "Alt+_")]
    [InlineData("\e]x", "Alt+] x")]
    [InlineData("\e_x", "Alt+_ x")]
    [InlineData("\e]\e[A", "Alt+] UpArrow")]
    [InlineData("\e]\e\\", "Alt+] Alt+\\")]
    [InlineData("\e]11;rgb:12", "")] // the rest of it never comes
    [InlineData("\e]11;rgb:12\r", "Enter")]
    [InlineData("\e]11;rgb:12\e[Ax", "UpArrow x")]
    [InlineData("\e]11;rgb:12\e]7501;?\ax", "x")]
    [InlineData("\e\e]11;rgb:1/2/3\ax", "Escape x")]
    [InlineData("\e\e[6;20;10tx", "Escape x")]
    public void Keys_stay_keys_while_an_answer_is_missing(string typed, string expected)
    {
        WhileAnswersAreMissing(() =>
        {
            var decoder = new KeyDecoder { TakesAnswers = true };
            decoder.Add(Encoding.ASCII.GetBytes(typed));
            Assert.Equal(expected, Names(decoder.TakeRest()));
        });
        WhileAnswersAreMissing(() => Assert.Equal(expected, Names(Read(WithAlt(typed)))));
        // Letter by letter "Esc" and "]" are two keys.
        WhileAnswersAreMissing(() => Assert.Equal(expected.Replace("Alt+", "Escape "), Names(Read(Letters(typed)))));
    }

    [Fact]
    public void Who_types_goes_on_after_half_an_answer_and_nobody_else_waits_for_one()
    {
        WhileAnswersAreMissing(() =>
        {
            var screen = new MemoryScreen();
            var decoder = new KeyDecoder(screen.Clock) { TakesAnswers = true };
            decoder.Add("\e]11;rgb:12"u8);
            screen.Wait(0.6);
            decoder.Pause();
            decoder.Add("Ann"u8);
            Assert.Equal("A n n", Names(decoder.TakeRest()));

            // The keys of somebody at the other end of a connection have nothing to do with this terminal.
            var remote = new KeyDecoder(screen.Clock);
            remote.Add("\e]1"u8);
            Assert.Equal("Alt+] 1", Names(remote.TakeRest()));
        });
        Assert.Equal("Alt+] 1", Names(Decoded("\e]1")));
    }

    [Fact]
    public void A_letter_that_comes_in_pieces_is_one_letter_and_a_single_Esc_does_not_wait()
    {
        var screen = new MemoryScreen();
        var decoder = new KeyDecoder(screen.Clock);
        decoder.Add([0xe6, 0x97]);
        screen.Wait(0.4);
        decoder.Pause();
        decoder.Add([0xa5]);
        Assert.Equal('日', decoder.Next().KeyChar);

        decoder.Add([0x1b]);
        screen.Wait(0.02);
        decoder.Pause();
        Assert.False(decoder.HasKey);
        screen.Wait(0.02);
        decoder.Pause();
        Assert.Equal(ConsoleKey.Escape, decoder.Next().Key);
    }

    /// <summary>Esc before the code of a key is Alt. The pointer can move at the same moment, a window can get the focus, and then it is the key Esc.</summary>
    [Theory]
    [InlineData("\e\e[<0;3;1M", "Escape Press")]
    [InlineData("\e\e[<32;3;1Mq", "Escape Drag Q")]
    [InlineData("\e[<32;2;1M\e\e[<32;3;1M\e[<0;3;1M", "Drag Escape Drag Press")]
    [InlineData("\e\e[<32;3;1M\e\e[<65;3;1M", "Escape Drag Escape WheelDown")]
    [InlineData("\e\e[<1;3;1Mq", "Escape Q")] // the button in the middle means nothing
    [InlineData("\e\e[Iq", "Escape Q")]
    [InlineData("\e\e[Oq", "Escape Q")]
    [InlineData("\e\e[?62;4cq", "Escape Q")]
    [InlineData("\e\e[13;2u", "Escape Enter", "Enter")] // a way to say Alt that .NET does not know
    [InlineData("\e\e", "Escape Escape")]
    [InlineData("\e\eq", "Escape Escape Q", "Escape Q")] // Alt and a letter
    [InlineData("\e\e\e[<32;3;1M", "Escape Escape Drag")]
    [InlineData("\e[<32;3\e[<0;4;1Mq", "Press Q")] // the rest of the first one is lost
    [InlineData("\e\e[<32;3\e[<0;4;1Mq", "Escape Press Q")]
    [InlineData("\e[<32;3\eq", "Escape Q", "Q")]
    public void Esc_right_before_a_message_of_the_terminal_is_one_Esc(string typed, string seen, string? asBytes = null)
    {
        static string Name(ConsoleKeyInfo key) => MouseReport.Of(key) is { } report ? report.Action.ToString() : key == default ? "" : key.Key.ToString();
        TypedAhead.TellsMouse = true;
        try
        {
            Assert.Equal(seen, string.Join(' ', Read(Letters(typed)).Select(Name).Where(name => name != "")));
        }
        finally
        {
            TypedAhead.TellsMouse = false;
        }

        var decoder = new KeyDecoder { TellsMouse = true };
        decoder.Add(Encoding.UTF8.GetBytes(typed));
        decoder.Finish();
        var names = new List<string>();
        while (decoder.HasKey) names.Add(Name(decoder.Next()));
        Assert.Equal(asBytes ?? seen, string.Join(' ', names));
    }

    [Fact]
    public void Esc_right_before_a_pasted_text_is_one_Esc()
    {
        const string Typed = "\e\e[200~ab\e[201~";
        Assert.Equal(Typed, string.Concat(Decoded(Typed).Select(key => key.KeyChar)));
        Assert.Equal(Typed, string.Concat(Read(Letters(Typed)).Select(key => key.KeyChar)));
    }

    [Fact]
    public void Where_clicks_can_come_a_code_can_be_cut_after_its_Esc()
    {
        var screen = new MemoryScreen();
        var decoder = new KeyDecoder(screen.Clock) { TellsMouse = true };
        decoder.Add("\e[<0;3;1M\e"u8);
        Assert.NotNull(MouseReport.Of(decoder.Next()));
        screen.Wait(0.08);
        decoder.Pause();
        Assert.False(decoder.HasKey);
        decoder.Add("[<65;3;1M"u8);
        Assert.NotNull(MouseReport.Of(decoder.Next()));
        Assert.False(decoder.HasKey);

        decoder.Add([0x1b]);
        screen.Wait(0.12);
        decoder.Pause();
        Assert.Equal(ConsoleKey.Escape, decoder.Next().Key);
    }

    [Theory]
    [InlineData("[<65;10;5M", "wheel")]
    [InlineData("[<0;3;1m", "release")] // a button that goes up
    [InlineData("[<32;3;1Mq", "drag q")] // a movement with the button down
    [InlineData("[<35;10;5M", "move")] // a movement without a button
    [InlineData("[<2;10;5M", "menu")] // the right button
    [InlineData("[<1;10;5M", "nothing")] // the button in the middle
    [InlineData("[", "[")]
    [InlineData("[x", "[x")]
    [InlineData("[<b>", "[<b>")]
    [InlineData("[<0;3M", "[<0;3M")]
    [InlineData("[<0;3;M", "[<0;3;M")]
    [InlineData("[<65;10;5Mq", "wheel q")]
    [InlineData("[\e[A", "[UpArrow")]
    [InlineData("[<\e[<65;10;5Mq", "[<wheel q")]
    [InlineData("‹65;10;5Mq", "wheel q")]
    [InlineData("‹35;10;5Mq", "move q")]
    [InlineData("‹1;10;5Mq", "nothingq")]
    [InlineData("‹", "F7")]
    [InlineData("‹q", "F7q")]
    [InlineData("‹1a", "F71a")]
    public void Where_clicks_can_come_a_message_without_its_beginning_is_no_text(string typed, string seen)
    {
        // .NET reads 1,024 bytes at once. When they end after "Esc [" it gives "[", and after "Esc [ <" Ctrl+Shift+F7, here ‹.
        TypedAhead.TellsMouse = true;
        try
        {
            var f7 = new ConsoleKeyInfo('\0', ConsoleKey.F7, shift: true, alt: false, control: true);
            var keys = new Queue<ConsoleKeyInfo>(Letters(typed).Select(key => key.KeyChar == '‹' ? f7 : key));
            string all = "";
            while (TypedAhead.TryTake(out ConsoleKeyInfo key) || keys.Count > 0)
            {
                if (key == default) key = KeyCodes.Whole(keys.Dequeue(), () => keys.Count > 0, keys.Dequeue);
                all += MouseReport.Of(key) is { } report ? $"{(report.Action == MouseAction.WheelDown ? "wheel" : report.Action.ToString().ToLowerInvariant())} "
                    : key == default ? "nothing" : key.KeyChar == '\0' ? key.Key : key.KeyChar;
            }

            Assert.Equal(seen, all.TrimEnd());
        }
        finally
        {
            TypedAhead.TellsMouse = false;
        }
    }

    // ---------- the cursor ----------

    /// <summary>Draws the question into a window in memory, as the ask loop does it.</summary>
    private static MemoryScreen Drawn(IFormInput question, int width = 40)
    {
        var screen = new MemoryScreen(width, 12);
        screen.Run(() =>
        {
            var region = new PromptRegion(screen);
            region.Show(question.Inner.Picture(width, 11, string.Empty, -1));
        });
        return screen;
    }

    [Theory]
    [InlineData("", 8)]
    [InlineData("ab", 10)]
    [InlineData("日本", 12)]
    [InlineData("e\u0301", 9)]
    [InlineData("👩‍🚀", 10)]
    public void The_cursor_stands_behind_the_last_letter(string text, int column)
    {
        MemoryScreen screen = Drawn(new TextBox("Name").Type(text));
        Assert.Equal((column, 0), screen.Cursor);
        Assert.True(screen.CursorVisible);
        Assert.DoesNotContain("\e[0;7", screen.Codes); // the terminal draws the cursor, nobody else
    }

    [Fact]
    public void The_cursor_is_on_the_letter_where_the_next_one_goes()
    {
        Assert.Equal((10, 0), Drawn(new TextBox("Name").Type("日本").Press(ConsoleKey.LeftArrow)).Cursor);
        Assert.Equal((4, 1), Drawn(new TextBox("Name").Style(PromptStyles.Boxed).Type("ab")).Cursor);
        Assert.Equal((4, 2), Drawn(new TextArea("Text").Type("one\ntw")).Cursor);
        Assert.Equal((10, 0), Drawn(new TextBox("Name").Suggest("abc", "abd").Type("ab")).Cursor);
        Assert.Equal((11, 0), Drawn(new TextBox("Phone").Pattern("(##) ##").Type("1")).Cursor);
    }

    [Fact]
    public void A_question_without_a_field_hides_the_cursor()
    {
        MemoryScreen screen = Drawn(new Confirm("Sure?"));
        Assert.DoesNotContain(Caret.Show, screen.Codes);
    }

    [Fact]
    public void A_picture_of_a_question_still_has_a_painted_cursor() => Assert.Contains("\e[0;7", new TextBox("Name").Type("a").ToAnsi(40));

    // ---------- undo ----------

    private static ConsoleKeyInfo Key(ConsoleKey key, ConsoleModifiers held = 0, char c = '\0') =>
        new(c, key, held.HasFlag(ConsoleModifiers.Shift), held.HasFlag(ConsoleModifiers.Alt), held.HasFlag(ConsoleModifiers.Control));

    private static readonly ConsoleKeyInfo Back = Key(ConsoleKey.D7, ConsoleModifiers.Control, '\x1f'), Again = Key(ConsoleKey.Z, ConsoleModifiers.Alt | ConsoleModifiers.Shift, 'Z');

    private static LineEditor Typed(string text)
    {
        var editor = new LineEditor();
        foreach (char c in text) editor.Insert(c);
        return editor;
    }

    [Fact]
    public void Undo_takes_back_one_word_after_the_other()
    {
        LineEditor editor = Typed("one two  three");
        var seen = new List<string>();
        while (editor.Press(Back)) seen.Add(editor.Text);
        Assert.Equal(["one two  ", "one ", ""], seen);
        while (editor.Press(Again)) seen.Add(editor.Text);
        Assert.Equal(["one ", "one two  ", "one two  three"], seen[3..]);
        Assert.Equal(14, editor.Cursor);
    }

    [Fact]
    public void Every_cut_is_a_step_and_a_new_letter_ends_the_way_forward()
    {
        LineEditor editor = Typed("one two");
        editor.Press(Key(ConsoleKey.W, ConsoleModifiers.Control));
        editor.Press(Key(ConsoleKey.W, ConsoleModifiers.Control));
        Assert.Equal("", editor.Text);
        editor.Press(Back);
        Assert.Equal("one ", editor.Text);
        editor.Insert('x');
        Assert.False(editor.Press(Again));
        editor.Press(Key(ConsoleKey.Z, ConsoleModifiers.Alt, 'z'));
        editor.Press(Key(ConsoleKey.Z, ConsoleModifiers.Alt, 'z'));
        Assert.Equal("one two", editor.Text);
    }

    [Fact]
    public void Several_deleted_letters_come_back_together()
    {
        LineEditor editor = Typed("hello");
        for (int i = 0; i < 3; i++) editor.Press(Key(ConsoleKey.Backspace));
        Assert.Equal("he", editor.Text);
        editor.Press(Back);
        Assert.Equal("hello", editor.Text);
    }

    [Fact]
    public void Undo_works_in_a_long_text_and_after_a_taken_suggestion()
    {
        Assert.Equal("one\n", new TextArea("Text").Type("one\ntwo").Press(ConsoleKey.Z, ConsoleModifiers.Alt).Text);
        TextBox box = new TextBox("Name").Suggest("main").Type("ma").Press(ConsoleKey.Tab);
        Assert.Equal("main", box.Text);
        Assert.Equal("ma", box.Press(ConsoleKey.Z, ConsoleModifiers.Alt).Text);
    }

    [Fact]
    public void Undo_works_in_the_filter_of_a_list()
    {
        Select<string> list = new Select<string>("City").Items("London", "Leeds", "Durham").Type("lee");
        Assert.DoesNotContain("London", Shown.Text(list));
        Assert.Contains("London", Shown.Text(list.Press(ConsoleKey.Z, ConsoleModifiers.Alt)));
    }

    [Fact]
    public void A_text_of_the_program_cannot_be_taken_back() => Assert.Equal("shop", new TextBox("Name").StartWith("shop").Press(ConsoleKey.Z, ConsoleModifiers.Alt).Text);

    // ---------- suggestions ----------

    private static TextBox Command() => new TextBox("Command").Suggest(("add", "Adds an item"), ("address", "Shows the place"), ("list", "Shows all items"));

    [Fact]
    public void A_list_appears_when_more_than_one_fits()
    {
        Shown.Is("""
            ? Command  add
                add      Adds an item
                address  Shows the place
            """, Command().Type("ad"));
        Shown.Is("? Command", Command());
        Shown.Is("""
            ? Command  address
                add      Adds an item
              ❯ address  Shows the place
            """, Command().Type("ad").Press(ConsoleKey.Tab).Press(ConsoleKey.Tab));
    }

    [Fact]
    public void Tab_goes_around_and_Esc_brings_the_typed_text_back()
    {
        TextBox box = Command().Type("ad");
        Assert.Equal("add", box.Press(ConsoleKey.Tab).Text);
        Assert.Equal("address", box.Press(ConsoleKey.Tab).Text);
        Assert.Equal("add", box.Press(ConsoleKey.Tab).Text);
        Assert.Equal("address", box.Press(ConsoleKey.Tab, ConsoleModifiers.Shift).Text);
        Assert.Equal("ad", box.Press(ConsoleKey.Escape).Text);
        Assert.Equal("list", Command().Press(ConsoleKey.Tab).Press(ConsoleKey.UpArrow).Text);
    }

    [Fact]
    public void Enter_takes_what_the_line_shows()
    {
        Assert.Equal("address", UI.Test(() => UI.Say(Command().Ask()), keys => keys.Type("ad").Tab(2).Enter()).Text.Split('\n')[^1]);
        Assert.Equal("ad", UI.Test(() => UI.Say(Command().Ask()), keys => keys.Type("ad").Enter()).Text.Split('\n')[^1]);
    }

    [Fact]
    public void The_word_at_the_cursor_counts_when_the_line_does_not_fit()
    {
        TextBox box = new TextBox("Tags").Suggest("red", "green", "grey").Type("blue, gr").Press(ConsoleKey.Tab);
        Assert.Equal("blue, green", box.Text);
        Assert.Equal("blue, green red", box.Type(" re").Press(ConsoleKey.Tab).Text);
    }

    [Fact]
    public void Letters_may_be_left_out_and_the_found_ones_have_a_color()
    {
        TextBox box = new TextBox("Branch").Suggest("feature/login", "main").Type("flog");
        Shown.Is("""
            ? Branch  flog
                feature/login
            """, box);
        Assert.Contains("\e[0;1;4;", box.ToAnsi(40));
        Shown.Is("? Branch  xyz", new TextBox("Branch").Suggest("feature/login", "main").Type("xyz"));
    }

    [Fact]
    public void Objects_and_functions_can_be_suggested()
    {
        TextBox box = new TextBox("Server").Suggest(new[] { ("db-1", 5), ("db-2", 7) }, x => x.Item1, x => $"{x.Item2} GB").Type("db");
        Shown.Is("""
            ? Server  db-1
                db-1  5 GB
                db-2  7 GB
            """, box);
        Shown.Is("""
            ? Path  a1
                a1  first
                a2  second
            """, new TextBox("Path").Suggest(typed => [(typed + "1", "first"), (typed + "2", "second")]).Type("a"));
    }

    [Fact]
    public void Many_suggestions_scroll_and_a_narrow_window_leaves_the_texts_out()
    {
        TextBox box = new TextBox("Number").Suggest(Enumerable.Range(1, 40).Select(i => $"item {i}")).Type("item").Press(ConsoleKey.UpArrow);
        string[] rows = Shown.Text(box).Split('\n');
        Assert.Equal(7, rows.Length);
        Assert.StartsWith("  ❯ item 40", rows[^1]);
        for (int width = 1; width < 50; width++) Assert.InRange(Command().Type("ad").Measure(width).Width, 1, width);
    }

    [Fact]
    public void In_a_form_the_list_hangs_below_the_field_and_Tab_goes_on()
    {
        Form form = new Form("User").Text("city", "City", x => x.Suggest("London", "Lewes")).Text("name", "Name").Type("l");
        Assert.Contains("Lewes", Shown.Text(form));
        form.Press(ConsoleKey.Tab).Press(ConsoleKey.Tab).Type("Ann");
        Assert.DoesNotContain("Lewes", Shown.Text(form));
        Assert.Contains("Ann", Shown.Text(form));
    }

    // ---------- the line below ----------

    [Fact]
    public void A_preview_shows_what_was_understood()
    {
        TextBox When() => new TextBox("When").Help("A day").Preview(x => DateOnly.TryParseExact(x, "yyyy-MM-dd", out DateOnly day) ? $"{day.DayOfWeek}" : null);
        Shown.Is("""
            ? When  2027-03-08
              Monday
            """, When().Type("2027-03-08"));
        Shown.Is("""
            ? When  2027
              A day
            """, When().Type("2027"));
        Assert.Contains("╭", Shown.Text(new TextBox("Name").Preview(x => new Pane(x)).Type("a")));
    }

    // ---------- the history ----------

    [Fact]
    public void Ctrl_R_looks_for_an_older_answer()
    {
        List<string> history = ["select 1", "delete", "select 2", "select 1"];
        TextBox box = new TextBox("Query").History(history).Type("sel").Press(ConsoleKey.R, ConsoleModifiers.Control);
        Shown.Is("""
            ? Query  sel
                select 1
                select 2
              Enter take   Ctrl+R older   Esc back
            """, box);
        Assert.Equal("select 2", box.Press(ConsoleKey.R, ConsoleModifiers.Control).Press(ConsoleKey.R, ConsoleModifiers.Control).Text);
        Assert.Equal("sel", box.Press(ConsoleKey.Escape).Text);
        Assert.Equal("? Query  sel", Shown.Text(box));
        string last = UI.Test(() => UI.Say(new TextBox("Query").History(history).Ask()),
            keys => keys.Press(ConsoleKey.R, with: ConsoleModifiers.Control).Type("del").Enter().Type("!").Enter()).Text;
        Assert.EndsWith("delete!", last);
    }

    [Fact]
    public void A_history_stays_in_a_file_that_only_the_user_can_read()
    {
        string folder = Directory.CreateTempSubdirectory("consolette-").FullName, path = Path.Combine(folder, "deep", "my.txt");
        try
        {
            var file = new HistoryFile(path);
            file.Add("one");
            file.Add("one");
            file.Add("two\nlines \\ and a sign");
            Assert.Equal(["one", "two\nlines \\ and a sign"], new HistoryFile(path).Answers);
            Assert.Equal(2, File.ReadAllLines(path).Length);
            if (!OperatingSystem.IsWindows()) Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(path));
            for (int i = 0; i < 1200; i++) file.Add($"line {i}");
            IList<string> read = new HistoryFile(path).Answers;
            Assert.Equal((500, "line 1199"), (read.Count, read[^1]));
            Assert.InRange(File.ReadAllLines(path).Length, 500, 1000);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_history_that_cannot_be_written_does_not_disturb()
    {
        string file = Path.GetTempFileName();
        try
        {
            var history = new HistoryFile(Path.Combine(file, "below a file"));
            history.Add("one");
            Assert.Equal(["one"], history.Answers);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void A_test_of_a_program_does_not_write_a_history()
    {
        string name = "consolette-test-" + Guid.NewGuid().ToString("N");
        UI.Test(() => new TextBox("Name").History(name).Ask(), keys => keys.Type("a").Enter());
        Assert.Empty(new HistoryFile(name).Answers);
    }

    // ---------- a fixed form ----------

    private static TextBox Phone() => new TextBox("Phone").Pattern("+353 ## ### ####");

    [Fact]
    public void A_pattern_shows_what_is_missing_and_puts_the_signs_itself()
    {
        Assert.StartsWith("? Phone  +353 __ ___ ____", Shown.Text(Phone()));
        TextBox box = Phone().Type("9912");
        Shown.Is("? Phone  +353 99 12_ ____", box);
        Assert.Equal("+353 99 12", box.Text);
        Assert.Equal("", Phone().Text);
        Shown.Is("✓ Phone  +353 99 123 4567", Phone().Type("991234567").Press(ConsoleKey.Enter));
        Shown.Is("""
            ? Phone  +353 99 ___ ____
            ✗ Please type all of it, like +353 12 345 6789
            """, Phone().Type("99x").Press(ConsoleKey.Enter));
    }

    [Theory]
    [InlineData("+353 99 123 4567")]
    [InlineData("99 123 4567")]
    [InlineData("991234567")]
    public void The_fixed_signs_may_be_typed_too(string text)
    {
        Assert.Equal("+353 99 123 4567", Phone().Type(text).Text);
        Assert.Equal("+353 99 123 4567", Phone().StartWith(text).Text);
        Assert.Equal("+353 99 123 4567", new TextBox("Phone").StartWith(text).Pattern("+353 ## ### ####").Text);
    }

    [Fact]
    public void Keys_work_inside_of_a_pattern()
    {
        TextBox box = new TextBox("Plate").Pattern("??-###-*").Type("ab123");
        Assert.Equal("ab-123-", box.Text);
        Assert.Equal("ab-12", box.Press(ConsoleKey.Backspace).Text);
        Assert.Equal("ab-12", box.Press(ConsoleKey.Home).Type("7").Text); // no digit goes where a letter belongs
        Assert.Equal("#1", new TextBox("Number").Pattern("\\##").Type("1").Text);
        Assert.Throws<ArgumentException>(() => new TextBox("Name").Pattern("abc"));
    }

    // ---------- colors ----------

    [Fact]
    public void Code_has_its_colors_while_it_is_typed()
    {
        string plain = new TextBox("Query").Type("select 1").ToAnsi(40), colored = new TextBox("Query").Language("sql").Type("select 1").ToAnsi(40);
        Assert.NotEqual(plain, colored);
        Assert.Equal("? Query  select 1", Shown.Text(new TextBox("Query").Language("sql").Type("select 1")));
        TextArea area = new TextArea("Config").Language("json").Type("{\n\t\"port\": 80\n}");
        Assert.Equal(Shown.Text(new TextArea("Config").Type("{\n\t\"port\": 80\n}")), Shown.Text(area));
        Assert.Equal("{\n\t\"port\": 80\n}", area.Text);
    }

    [Fact]
    public void The_colors_belong_to_the_right_letters()
    {
        const string text = "a\n\"b\" 1\n\n\ttrue";
        UiStyle[] styles = new TypedColors("json").Of(text, UI.Theme);
        CodePaint paint = CodePaint.For(UI.Theme);
        var rows = Highlighter.Rows("\"b\" 1", CodeLanguage.Find("json"), paint);
        Assert.Equal(rows[0][0].Style, styles[text.IndexOf('"')]);
        Assert.Equal(rows[0][^1].Style, styles[text.IndexOf('1')]);
        Assert.Equal(styles[text.IndexOf('t', 8)], styles[text.Length - 1]);
    }

    // ---------- the chat ----------

    [Fact]
    public void In_a_chat_Enter_sends_and_the_field_grows()
    {
        TextArea chat = new TextArea("You").EnterSends();
        Shown.Is("""
            ? You
            │ Hello
              Enter send   Ctrl+J new line   Esc cancel
            """, chat.Type("Hello"));
        Assert.Equal(4, Shown.Text(chat.Press(ConsoleKey.Enter, ConsoleModifiers.Shift).Type("you")).Split('\n').Length);
        Assert.Equal("Hello\nyou\n", chat.Press(ConsoleKey.Enter, ConsoleModifiers.Alt).Text);
        Shown.Is("✓ You  Hello … 3 lines", chat.Press(ConsoleKey.Enter));
        Assert.Equal("one\ntwo", new TextArea("You").EnterSends().Type("one").Press(ConsoleKey.J, ConsoleModifiers.Control).Type("two").Text);
    }

    [Fact]
    public void A_chat_has_a_history_too()
    {
        List<string> history = ["first\nsecond", "last"];
        TextArea chat = new TextArea("You").EnterSends().History(history).Type("new").Press(ConsoleKey.UpArrow);
        Assert.Equal("last", chat.Text);
        Assert.Equal("first\nsecond", chat.Press(ConsoleKey.UpArrow).Text);
        Assert.Equal("new", chat.Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow).Text);
        chat.Press(ConsoleKey.Enter);
        Assert.Equal("new", history[^1]);
    }
}
