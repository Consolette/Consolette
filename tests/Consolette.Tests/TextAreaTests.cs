using Xunit;

namespace Consolette.Tests;

/// <summary>The question for a text with several lines.</summary>
public sealed class TextAreaTests
{
    private const string Notes = "Faster export\n\n- The list of orders opens in half the time and scrolls\n- Two themes";

    private static TextArea Area(string text = "") => new TextArea("Notes").StartWith(text);

    private static TextArea Done(TextArea area) => area.Press(ConsoleKey.D, ConsoleModifiers.Control);

    /// <summary>Asks with these keys and then Ctrl+D.</summary>
    private static string Answer(TextArea area) => area.Ask();

    private static TestInputReader Keys(string text)
    {
        TestInputReader keys = PromptTests.Keys(text);
        keys.SendKey(ConsoleKey.D, '\x04', ConsoleModifiers.Control);
        return keys;
    }

    // ---------- the picture ----------

    [Fact]
    public void The_text_wraps_between_words_and_the_keys_say_how_to_end() => Shown.Is("""
        ? Notes
        │ Faster export
        │
        │ - The list of orders opens in
        │ half the time and scrolls
        │ - Two themes
          Ctrl+D done   Enter new line
        """, Area(Notes), 34);

    [Fact]
    public void An_empty_text_has_room_for_lines_and_shows_the_placeholder() => Shown.Is("""
        ? Notes
        │ What is new?
        │
        │
          Ctrl+D done   Enter new line   Esc cancel
        """, new TextArea("Notes").Placeholder("What is new?"));

    [Fact]
    public void The_answer_is_one_line_with_the_first_line_and_the_number_of_lines()
    {
        Shown.Is("✓ Notes  Faster export … 4 lines", Done(Area(Notes)));
        Shown.Is("✓ Notes  one", Done(Area("one")));
        Shown.Is("✓ Notes  (empty)", Done(Area()));
        Shown.Is("✓ Notes  A very long first li … 2 lines", Done(Area("A very long first line that has no room\nx")), 40);
    }

    [Fact]
    public void Line_numbers_and_a_counter() => Assert.Equal("""
        ? Notes
        │  1  one
        │  2  two
        │
        │                                   7 / 20
          Ctrl+D done   Enter new line   Esc cancel
        """.ReplaceLineEndings("\n"), Area("one\ntwo").LineNumbers().MaxLength(20).ToText(60).TrimEnd());

    [Fact]
    public void Every_look_is_different_and_fits_everywhere()
    {
        Shown.Presets<PromptStyle>(typeof(PromptStyles), style => Area(Notes).MaxLength(200).Style(style));
        foreach (PromptStyle style in PromptStyles.All)
        {
            foreach (int width in new[] { 200, 64, 40, 24, 12, 6, 2, 1 })
            {
                string[] rows = Area(Notes + "\n日本語のテキスト 👩‍💻").Style(style).MaxLength(500).LineNumbers().ToText(width).Split('\n');
                Assert.All(rows, row => Assert.True(CharacterWidth.Width(row.TrimEnd()) <= width, $"{width}: \"{row}\""));
            }
        }
    }

    [Fact]
    public void A_long_text_scrolls_with_the_cursor()
    {
        TextArea area = Area(string.Join('\n', Enumerable.Range(1, 40).Select(i => $"line {i}")));
        string text = Shown.Text(area);
        Assert.Contains("line 40", text);
        Assert.DoesNotContain("line 30 ", text);
        Assert.Contains("┃", text);
        Assert.Contains("line 1 ", Shown.Text(area.Press(ConsoleKey.Home, ConsoleModifiers.Control)));
        Assert.DoesNotContain("line 12", Shown.Text(area));
        Assert.Contains("line 12", Shown.Text(area.Press(ConsoleKey.PageDown).Press(ConsoleKey.PageDown)));
    }

    // ---------- keys ----------

    [Fact]
    public void Enter_starts_a_line_and_Ctrl_D_or_Alt_Enter_ends_the_text()
    {
        PromptTests.Recorded(() =>
        {
            Assert.Equal("one\ntwo\n", Answer(new TextArea("Notes", Keys("one\rtwo\r"))));
            var keys = PromptTests.Keys("one", ConsoleKey.Enter);
            keys.SendKey(ConsoleKey.Enter, '\r', ConsoleModifiers.Alt);
            Assert.Equal("one\n", new TextArea("Notes", keys).Ask());
        });
    }

    [Fact]
    public void Up_and_down_go_through_visible_rows_and_remember_the_column()
    {
        TextArea area = Area("a long first line\nab\nanother long line");
        Assert.Equal(area.Text.Length, area.CursorPosition);
        area.Press(ConsoleKey.UpArrow);
        Assert.Equal("a long first line\nab".Length, area.CursorPosition);
        area.Press(ConsoleKey.UpArrow);
        Assert.Equal("a long first line".Length, area.CursorPosition);
        area.Press(ConsoleKey.UpArrow);
        Assert.Equal(0, area.CursorPosition);
        area.Press(ConsoleKey.End).Press(ConsoleKey.DownArrow).Press(ConsoleKey.DownArrow);
        Assert.Equal(area.Text.Length, area.CursorPosition);
    }

    [Fact]
    public void Home_End_and_Ctrl_U_stay_in_their_line_and_Backspace_joins_two()
    {
        TextArea area = Area("one\ntwo\nthree").Press(ConsoleKey.UpArrow).Press(ConsoleKey.Home);
        Assert.Equal(4, area.CursorPosition);
        area.Press(ConsoleKey.End).Press(ConsoleKey.U, ConsoleModifiers.Control);
        Assert.Equal("one\n\nthree", area.Text);
        area.Press(ConsoleKey.Backspace);
        Assert.Equal("one\nthree", area.Text);
        area.Press(ConsoleKey.K, ConsoleModifiers.Control);
        Assert.Equal("onethree", area.Text);
    }

    [Fact]
    public void Tab_writes_a_tab_and_the_picture_shows_spaces()
    {
        TextArea area = Area("a").Press(ConsoleKey.Tab).Type("b");
        Assert.Equal("a\tb", area.Text);
        Assert.Contains("│ a   b", Shown.Text(area));
    }

    [Fact]
    public void Esc_asks_once_before_a_text_is_lost()
    {
        TextArea area = Area().Type("much work").Press(ConsoleKey.Escape);
        Assert.Contains("! Esc again throws the text away", Shown.Text(area));
        Assert.DoesNotContain("!", Shown.Text(area.Type("x")));
        Shown.Is("✗ Notes  cancelled", area.Press(ConsoleKey.Escape).Press(ConsoleKey.Escape));
        Shown.Is("✗ Notes  cancelled", Area("not changed").Press(ConsoleKey.Escape));
    }

    [Fact]
    public void Wide_characters_and_emoji_are_moved_over_as_one()
    {
        TextArea area = Area("日本👩‍💻").Press(ConsoleKey.LeftArrow);
        Assert.Equal(2, area.CursorPosition);
        area.Press(ConsoleKey.Delete);
        Assert.Equal("日本", area.Text);
    }

    // ---------- limits and answers ----------

    [Fact]
    public void The_largest_length_stops_typing_and_a_longer_text_is_refused()
    {
        TextArea area = Area().MaxLength(5).Type("1234567");
        Assert.Equal("12345", area.Text);
        Assert.Contains("5 / 5", Shown.Text(area));
        var error = Assert.Throws<InvalidOperationException>(() => PipeTests.With("123456\n", () => new TextArea("Notes").MaxLength(5).Ask()));
        Assert.Contains("The text is 1 character too long", error.Message);
    }

    [Fact]
    public void Required_default_and_checks()
    {
        Assert.Contains("✗ Please type something", Shown.Text(Done(new TextArea("Notes").Required())));
        PromptTests.Recorded(() =>
        {
            Assert.Equal("a\nb", Answer(new TextArea("Notes", Keys("")).Default("a\nb")));
            Assert.Equal("ok", Answer(new TextArea("Notes", Keys("ok")).Validate(text => text == "ok" ? null : "Type ok")));
        });
        Assert.Contains("✗ Type ok", Shown.Text(Done(Area("no").Validate(text => text == "ok" ? null : "Type ok"))));
    }

    [Fact]
    public void A_pipe_gives_the_whole_text()
    {
        string log = PipeTests.With("first\r\n\r\nthird\tx\r\n", () => Assert.Equal("first\n\nthird\tx", UI.AskText("Notes")));
        Assert.Equal("✓ Notes  first … 3 lines\n", log);
        PipeTests.With("", () => Assert.Equal("before", new TextArea("Notes").Default("before").Ask()));
    }

    [Fact]
    public void In_a_form_the_last_field_takes_the_rest_of_the_pipe()
    {
        PipeTests.With("2.4\none\ntwo\n", () =>
        {
            FormAnswers answers = new Form().Question("version", new TextBox("Version")).Question("notes", new TextArea("Notes")).Ask();
            Assert.Equal("2.4", answers.Get<string>("version"));
            Assert.Equal("one\ntwo", answers.Get<string>("notes"));
        });
    }

    [Fact]
    public void In_a_form_Enter_is_a_new_line_and_Tab_goes_on()
    {
        PromptTests.Recorded(() =>
        {
            TestInputReader keys = PromptTests.Keys("one\rtwo");
            keys.SendTab();
            keys.SendEnter();
            FormAnswers answers = new Form("Release", keys).Question("notes", new TextArea("Notes")).Ask();
            Assert.Equal("one\ntwo", answers.Get<string>("notes"));
        });
        Shown.Is("""
            ╭─ Release ───────────────────────────────────────────╮
            │ ▸ Notes   one                                       │
            │           two                                       │
            │                                                     │
            │                                                     │
            │         [ Submit ]                                  │
            ╰─────────────────────────────────────────────────────╯
              Tab next   Enter new line   Esc cancel   Shift+Tab back
            """, new Form("Release").Question("notes", new TextArea("Notes")).Type("one\ntwo"));
    }

    [Fact]
    public void Signs_that_control_a_terminal_never_reach_the_screen()
    {
        TextArea area = Area("a\x1b[31mred\x07\r\nb");
        Assert.DoesNotContain('\x1b', area.Text);
        Assert.DoesNotContain('\x07', area.Text);
        Assert.Contains('\n', area.Text);
    }

    [Fact]
    public void UI_Test_types_a_text_with_lines()
    {
        string answer = "";
        Recording shown = UI.Test(() => answer = UI.AskText("Notes", placeholder: "What is new?"), keys => keys
            .See("What is new?").Type("one").Enter().Type("two").See("│ two").Press(ConsoleKey.D, with: ConsoleModifiers.Control));
        Assert.Equal("one\ntwo", answer);
        Assert.Equal("✓ Notes  one … 2 lines", shown.Text.TrimEnd());
    }

    // ---------- the editor of the user ----------

    [Fact]
    public void The_key_for_the_editor_is_shown_only_when_there_is_one()
    {
        Assert.Contains("Ctrl+O editor", Shown.Text(Area().EditIn("vi")));
        Assert.DoesNotContain("editor", Shown.Text(Area().EditIn("")));
    }

    [Fact]
    public void The_editor_changes_the_text_and_a_broken_one_does_not()
    {
        if (OperatingSystem.IsWindows()) return; // the commands are for a shell of Unix
        PromptTests.Recorded(() =>
        {
            Assert.Equal("before\nadded", Edited("printf '\\nadded\\n' >>"));
            Assert.Equal("before", Edited("false"));
            Assert.Equal("before", Edited("no-such-editor-anywhere 2>/dev/null"));
        });

        static string Edited(string command)
        {
            var keys = new TestInputReader();
            keys.SendKey(ConsoleKey.O, '\x0f', ConsoleModifiers.Control);
            keys.SendKey(ConsoleKey.D, '\x04', ConsoleModifiers.Control);
            return new TextArea("Notes", keys).StartWith("before").EditIn(command).Ask();
        }
    }
}
