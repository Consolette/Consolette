using System.Text;

namespace Consolette.Tests;

/// <summary>A part of a typed text can be marked, copied, cut and replaced, in every place where somebody types a text.</summary>
public sealed class MarkedTextTests
{
    private const ConsoleModifiers Shift = ConsoleModifiers.Shift, Control = ConsoleModifiers.Control, Alt = ConsoleModifiers.Alt;

    /// <summary>The picture with [ and ] around everything that is marked.</summary>
    internal static string Look(UiComponent field, int width = 60)
    {
        UiTheme theme = ThemeManager.Current;
        var text = new StringBuilder();
        foreach (List<TextSegment> row in field.RowsFor(width))
        {
            if (text.Length > 0) text.Append('\n');
            foreach (TextSegment part in row) text.Append(part.Style.Background == theme.Marking() ? $"[{part.Text}]" : part.Text);
        }

        return text.Replace("][", string.Empty).ToString();
    }

    private static void Looks(string expected, UiComponent field, int width = 60) =>
        Assert.Equal(expected.ReplaceLineEndings("\n"), string.Join('\n', Look(field, width).Split('\n').Select(line => line.TrimEnd())));

    private static TextBox Typed(string text = "one two three") => new TextBox("Text").Type(text);

    // ---------- to mark ----------

    [Fact]
    public void Shift_and_the_arrows_mark_letters() => Looks("""
        ? Text  one two th[ree]
          Ctrl+C copy   Ctrl+X cut
        """, Typed().Press(ConsoleKey.LeftArrow, Shift).Press(ConsoleKey.LeftArrow, Shift).Press(ConsoleKey.LeftArrow, Shift));

    [Theory]
    [InlineData(ConsoleKey.LeftArrow, Shift | Control, "one two [three]")]
    [InlineData(ConsoleKey.LeftArrow, Shift | Alt, "one two [three]")]
    [InlineData(ConsoleKey.Home, Shift, "[one two three]")]
    [InlineData(ConsoleKey.End, Shift, "one two three")]
    [InlineData(ConsoleKey.LeftArrow, Control, "one two three")]
    public void Words_and_the_whole_line(ConsoleKey key, ConsoleModifiers with, string expected) =>
        Assert.StartsWith("? Text  " + expected, Look(Typed().Press(key, with)));

    [Fact]
    public void The_mark_follows_the_cursor_to_both_sides()
    {
        TextBox box = Typed().Press(ConsoleKey.LeftArrow, Control).Press(ConsoleKey.RightArrow, Shift | Control);
        Assert.StartsWith("? Text  one two [three]", Look(box));
        Assert.StartsWith("? Text  one [two ]three", Look(box.Press(ConsoleKey.LeftArrow, Shift | Control).Press(ConsoleKey.LeftArrow, Shift | Control)));
    }

    [Fact]
    public void Ctrl_A_goes_to_the_start_and_then_marks_everything()
    {
        TextBox box = Typed().Press(ConsoleKey.A, Control);
        Assert.Equal((0, "? Text  one two three"), (box.CursorPosition, Look(box).TrimEnd()));
        Assert.StartsWith("? Text  [one two three]", Look(box.Press(ConsoleKey.A, Control)));
        Assert.StartsWith("? Text  [one two three]", Look(box.Press(ConsoleKey.A, Control)));
        Assert.Equal("x", box.Type("x").Text);
        Assert.Equal("? Text", Look(new TextBox("Text").Press(ConsoleKey.A, Control)).TrimEnd());
    }

    [Theory]
    [InlineData(ConsoleKey.LeftArrow, 4)]
    [InlineData(ConsoleKey.RightArrow, 7)]
    [InlineData(ConsoleKey.Home, 0)]
    [InlineData(ConsoleKey.End, 13)]
    public void A_key_without_shift_takes_the_mark_away(ConsoleKey key, int cursor)
    {
        TextBox box = Typed().Press(ConsoleKey.LeftArrow, Control).Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow, Shift | Control);
        Assert.StartsWith("? Text  one [two] three", Look(box));
        Assert.Equal((cursor, "? Text  one two three"), (box.Press(key).CursorPosition, Look(box).TrimEnd()));
    }

    [Fact]
    public void Everybody_sees_and_reads_it_in_every_theme() => Assert.All(UiThemes.All.Where(theme => theme.Selection.Kind == ColorKind.Rgb), theme =>
    {
        UiStyle[] looks = [theme.TextStyle, theme.MutedStyle, theme.Accent, theme.Error];
        Assert.All(looks, look => Assert.InRange(UiTheme.Contrast(look.AsMarked(theme).Foreground, look.AsMarked(theme).Background), 4.5, 21));
        Assert.InRange(UiTheme.Contrast(theme.Marking(), theme.Surface), 1.4, 21); // a field in a form has this background
    });

    [Theory]
    [InlineData(ColorMode.Ansi16)]
    [InlineData(ColorMode.None)]
    public void With_few_colors_the_marked_text_is_reversed(ColorMode colors)
    {
        List<List<TextSegment>> rows = PlainText.Draw(colors, () => Typed().Press(ConsoleKey.LeftArrow, Shift | Control).RowsFor(40), asked: true);
        string marked = string.Concat(rows.SelectMany(row => row).Where(part => part.Style.IsReverse).Select(part => part.Text));
        Assert.Equal("hree", marked); // the cursor stands on the first letter, so that one is not reversed
    }

    // ---------- to change ----------

    [Fact]
    public void What_is_typed_takes_the_place_of_the_mark()
    {
        TextBox box = Typed().Press(ConsoleKey.LeftArrow, Shift | Control).Type("four");
        Assert.Equal("one two four", box.Text);
        Assert.Equal("one two three", box.Press(ConsoleKey.Z, Alt).Text); // one step
        Assert.StartsWith("? Text  one two [three]", Look(box));
        Assert.Equal("one two four", box.Press(ConsoleKey.Z, Alt | Shift).Text);
    }

    [Theory]
    [InlineData(ConsoleKey.Backspace, ConsoleModifiers.None)]
    [InlineData(ConsoleKey.Delete, ConsoleModifiers.None)]
    [InlineData(ConsoleKey.D, Control)]
    [InlineData(ConsoleKey.W, Control)]
    [InlineData(ConsoleKey.U, Control)]
    [InlineData(ConsoleKey.K, Control)]
    [InlineData(ConsoleKey.Backspace, Control)]
    [InlineData(ConsoleKey.X, Control)]
    public void A_key_that_takes_something_away_takes_the_mark(ConsoleKey key, ConsoleModifiers with)
    {
        TextBox box = Typed().Press(ConsoleKey.LeftArrow, Control).Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow, Shift | Control).Press(key, with);
        Assert.Equal(("one  three", 4), (box.Text, box.CursorPosition));
        Assert.Equal("one two three", box.Press(ConsoleKey.Z, Alt).Text);
        Assert.StartsWith("? Text  one [two] three", Look(box));
    }

    [Fact]
    public void Every_change_is_a_step_of_its_own()
    {
        TextBox box = Typed().Press(ConsoleKey.LeftArrow, Shift | Control).Press(ConsoleKey.Backspace).Press(ConsoleKey.Backspace);
        Assert.Equal("one two", box.Text);
        Assert.Equal("one two ", box.Press(ConsoleKey.Z, Alt).Text);
        Assert.Equal("one two three", box.Press(ConsoleKey.Z, Alt).Text);
    }

    [Fact]
    public void A_letter_that_may_not_stand_there_changes_nothing()
    {
        var number = new NumberBox<int>("Age").Type("42");
        number.Press(ConsoleKey.LeftArrow, Shift).Type("x");
        Assert.Equal("42", number.Text);
        Assert.Contains("4[2]", Look(number));
        Assert.Equal("47", number.Type("7").Text);
        TextBox full = new TextBox().MaxLength(3).Type("abc").Press(ConsoleKey.LeftArrow, Shift).Type("de");
        Assert.Equal("abd", full.Text);
    }

    [Fact]
    public void Nothing_is_cut_in_two()
    {
        TextBox box = new TextBox("Text").Type("日本👩‍👩‍👧e\u0301").Press(ConsoleKey.LeftArrow, Shift);
        Assert.StartsWith("? Text  日本👩‍👩‍👧[e\u0301]", Look(box));
        Assert.StartsWith("? Text  日本[👩‍👩‍👧e\u0301]", Look(box.Press(ConsoleKey.LeftArrow, Shift)));
        Assert.StartsWith("? Text  日[本👩‍👩‍👧e\u0301]", Look(box.Press(ConsoleKey.LeftArrow, Shift)));
        Assert.Equal("日👍", box.Type("👍").Text);
        Assert.Equal("日本👩‍👩‍👧e\u0301", box.Press(ConsoleKey.Z, Alt).Text);
    }

    [Fact]
    public void A_field_that_scrolls_shows_what_is_marked()
    {
        TextBox box = new TextBox().Type("abcdefghijklmnopqrstuvwxyz");
        Looks("…opqrstuvwxyz", box, 14);
        Looks("…opqrstuvwx[yz]", box.Press(ConsoleKey.LeftArrow, Shift).Press(ConsoleKey.LeftArrow, Shift).ShowKeys(false), 14);
        Looks("[abcdefghijklm…]", box.Press(ConsoleKey.Home, Shift), 14);
    }

    // ---------- to copy ----------

    [Fact]
    public void Ctrl_C_copies_and_the_next_one_cancels()
    {
        TextBox box = Typed().Press(ConsoleKey.LeftArrow, Shift | Control).Press(ConsoleKey.C, Control);
        Assert.False(box.IsCancelled);
        Assert.StartsWith("? Text  one two three", Look(box)); // the mark is gone
        Assert.Equal("one two threethree", box.Press(ConsoleKey.V, Control).Text);
        Assert.Equal("one two threethreethree", box.Press(ConsoleKey.Y, Control).Text);
        Assert.True(box.Press(ConsoleKey.C, Control).IsCancelled);
    }

    [Fact]
    public void Escape_takes_the_mark_away_and_the_next_one_cancels()
    {
        TextBox box = Typed().Press(ConsoleKey.LeftArrow, Shift).Press(ConsoleKey.Escape);
        Assert.Equal((false, "? Text  one two three"), (box.IsCancelled, Look(box).TrimEnd()));
        Assert.True(box.Press(ConsoleKey.Escape).IsCancelled);
    }

    [Fact]
    public void What_was_cut_can_be_put_in_again_and_again()
    {
        TextBox box = Typed().Press(ConsoleKey.LeftArrow, Shift | Control).Press(ConsoleKey.X, Control).Press(ConsoleKey.Home).Press(ConsoleKey.V, Control).Press(ConsoleKey.V, Control);
        Assert.Equal("threethreeone two ", box.Text);
        Assert.Equal("threeone two ", box.Press(ConsoleKey.Z, Alt).Text); // every one is a step
        Assert.Equal("Xtwo ", box.Press(ConsoleKey.Home).Press(ConsoleKey.RightArrow, Shift | Control).Type("X").Press(ConsoleKey.Delete).Text);
    }

    [Fact]
    public void A_password_is_replaced_but_never_copied()
    {
        PasswordBox box = new PasswordBox("Password").Type("secret").Press(ConsoleKey.A, Control).Press(ConsoleKey.A, Control);
        Looks("? Password  [••••••]", box);
        box.Press(ConsoleKey.C, Control);
        Assert.False(box.IsCancelled);
        Looks("""
            ? Password  ••••••
              ! A secret text is not copied
            """, box);
        box.Press(ConsoleKey.A, Control).Press(ConsoleKey.A, Control).Press(ConsoleKey.X, Control);
        Assert.Equal("secret", box.Text);
        Assert.Equal("new", box.Type("new").Text);
        Assert.True(box.Press(ConsoleKey.C, Control).IsCancelled);
    }

    [Fact]
    public void Nobody_marks_what_nobody_sees() =>
        Assert.Equal("secretX", new PasswordBox("Password").ShowNothing().Type("secret").Press(ConsoleKey.A, Control).Press(ConsoleKey.A, Control).Press(ConsoleKey.End).Type("X").Text);

    // ---------- a long text ----------

    private static TextArea Long(string text) => new TextArea("Message").Type(text);

    [Fact]
    public void Shift_marks_rows_in_a_long_text()
    {
        TextArea area = Long("Dear Ann,\nsee you\nin Leeds").Press(ConsoleKey.UpArrow, Shift);
        Looks("""
            ? Message
            │ Dear Ann,
            │ see you[ ]
            │ [in Leeds]
              Ctrl+C copy   Ctrl+X cut
            """, area);
        Looks("""
            ? Message
            │ Dear Ann[, ]
            │ [see you ]
            │ [in Leeds]
              Ctrl+C copy   Ctrl+X cut
            """, area.Press(ConsoleKey.UpArrow, Shift));
        Assert.Equal("Dear Ann!", area.Type("!").Text);
        Assert.Equal("Dear Ann,\nsee you\nin Leeds", area.Press(ConsoleKey.Z, Alt).Text);
    }

    [Fact]
    public void Shift_and_an_arrow_at_the_end_of_a_long_text_marks_the_rest()
    {
        TextArea area = Long("one\ntwo").Press(ConsoleKey.Home, Control).Press(ConsoleKey.RightArrow).Press(ConsoleKey.UpArrow, Shift);
        Assert.Contains("[o]ne", Look(area));
        area.Press(ConsoleKey.End, Control).Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Press(ConsoleKey.DownArrow, Shift);
        Assert.Contains("t[wo]", Look(area));
        Assert.Equal("one\nt", area.Press(ConsoleKey.Backspace).Text);
    }

    [Theory]
    [InlineData(ConsoleKey.Home, Shift | Control, "[one ]\n[two ]\n[th]ree")]
    [InlineData(ConsoleKey.End, Shift | Control, "one\ntwo\nth[ree]")]
    [InlineData(ConsoleKey.Home, Shift, "one\ntwo\n[th]ree")]
    [InlineData(ConsoleKey.End, Shift, "one\ntwo\nth[ree]")]
    [InlineData(ConsoleKey.PageUp, Shift, "on[e ]\n[two ]\n[th]ree")]
    public void The_start_and_the_end_of_a_long_text(ConsoleKey key, ConsoleModifiers with, string expected)
    {
        TextArea area = Long("one\ntwo\nthree").Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow).Press(ConsoleKey.LeftArrow);
        Look(area);
        Assert.Equal(expected, string.Join('\n', Look(area.Press(key, with)).Split('\n').Skip(1).Take(3).Select(row => row[2..].TrimEnd())));
    }

    [Fact]
    public void Ctrl_A_marks_the_whole_long_text()
    {
        TextArea area = Long("one\ntwo").Press(ConsoleKey.A, Control);
        Assert.Equal(4, area.CursorPosition); // the start of the line
        Assert.Contains("[one ]", Look(area.Press(ConsoleKey.A, Control)));
        Assert.Equal("one\ntwo\none\ntwo", area.Press(ConsoleKey.C, Control).Press(ConsoleKey.Enter).Press(ConsoleKey.V, Control).Text);
    }

    [Fact]
    public void A_wrapped_text_shows_the_mark_in_every_row()
    {
        TextArea area = Long("日本 and 👩‍👩‍👧 and a long line of words that has no end");
        Look(area, 24);
        area.Press(ConsoleKey.Home, Shift);
        string[] rows = Look(area, 24).Split('\n')[1..^1];
        Assert.All(rows, row => Assert.StartsWith("[", row[2..]));
        Assert.Equal("日本 and 👩‍👩‍👧 and a long line of words that has no end", string.Join(' ', rows.Select(row => row[2..].TrimEnd().Trim('[', ']').TrimEnd())));
        Assert.Equal(string.Empty, area.Press(ConsoleKey.Backspace).Text);
    }

    [Fact]
    public void Escape_in_a_long_text_takes_the_mark_first()
    {
        TextArea area = Long("one").Press(ConsoleKey.LeftArrow, Shift).Press(ConsoleKey.Escape);
        Assert.DoesNotContain("Esc again", Look(area));
        Assert.Contains("Esc again throws the text away", Look(area.Press(ConsoleKey.Escape)));
        Assert.False(area.IsCancelled);
        Assert.True(area.Press(ConsoleKey.Escape).IsCancelled);
    }

    // ---------- other questions ----------

    [Fact]
    public void In_a_form_the_mark_belongs_to_its_field()
    {
        Form form = new Form("Order").Text("name", "Name").Text("town", "Town");
        form.Style(PromptStyles.Simple);
        form.Type("Ann").Press(ConsoleKey.LeftArrow, Shift).Press(ConsoleKey.LeftArrow, Shift);
        Looks("""
            ? Order
            ▸ Name   A[nn]

              Town

                   [ Submit ]
              Ctrl+C copy   Ctrl+X cut
            """, form);
        new MemoryScreen().Run(() => form.Press(ConsoleKey.C, Control).Press(ConsoleKey.Tab).Press(ConsoleKey.V, Control)); // what was copied is for every field
        Assert.Equal((false, "nn"), (form.IsCancelled, ((TextBox)form.FocusedField!).Text));
        form.Press(ConsoleKey.LeftArrow, Shift).Press(ConsoleKey.Tab, Shift).Press(ConsoleKey.Tab);
        Assert.DoesNotContain("[nn", Look(form)); // nobody comes back to an old mark
        Assert.False(form.Press(ConsoleKey.LeftArrow, Shift).Press(ConsoleKey.Escape).IsCancelled);
        Assert.True(form.Press(ConsoleKey.C, Control).IsCancelled);
    }

    [Fact]
    public void In_a_dialog_with_a_form_too()
    {
        Dialog dialog = new Dialog("New person").Show(new Form().Text("name", "Name")).Button("Save").Button("Cancel").Type("Ann").Press(ConsoleKey.Home, Shift);
        Assert.Contains("[Ann]", Look(dialog));
        Assert.Contains("Ctrl+C copy", Look(dialog));
        Assert.False(dialog.Press(ConsoleKey.C, Control).IsCancelled);
        Assert.DoesNotContain("[Ann]", Look(dialog));
        Assert.True(dialog.Press(ConsoleKey.C, Control).IsCancelled);
    }

    [Theory]
    [InlineData(ConsoleKey.Tab)]
    [InlineData(ConsoleKey.Enter)]
    [InlineData(ConsoleKey.DownArrow)]
    public void A_button_of_a_dialog_leaves_no_mark_behind(ConsoleKey leaves)
    {
        Dialog dialog = new Dialog("New person").Show(new Form().Text("name", "Name")).Button("Save").Button("Cancel").Type("Ann").Press(ConsoleKey.Home, Shift);
        Assert.Contains("[Ann]", Look(dialog));
        dialog.Press(leaves);
        Assert.DoesNotContain("Ctrl+C copy", Look(dialog));
        dialog.Press(ConsoleKey.UpArrow);
        Assert.DoesNotContain("[Ann]", Look(dialog));
        Assert.True(dialog.Press(ConsoleKey.C, Control).IsCancelled);
    }

    [Fact]
    public void Fields_with_a_form_of_their_own_and_filters_stay_as_they_are()
    {
        var number = new TextBox("Phone").Pattern("##-##").Type("1234").Press(ConsoleKey.LeftArrow, Shift).Press(ConsoleKey.LeftArrow, Shift);
        Assert.DoesNotContain("[", Look(number));
        Assert.True(number.Press(ConsoleKey.C, Control).IsCancelled);
        var list = new Select<string>("Town").Items("Leeds", "London").Type("Lo").Press(ConsoleKey.LeftArrow, Shift);
        Assert.True(list.Press(ConsoleKey.C, Control).IsCancelled);
    }

    [Fact]
    public void A_suggestion_is_not_taken_while_something_is_marked()
    {
        TextBox box = new TextBox("Branch").Suggest("main", "feature/login").Type("fea").Press(ConsoleKey.LeftArrow, Shift).Press(ConsoleKey.RightArrow, Shift);
        Assert.Equal("fea", box.Press(ConsoleKey.LeftArrow, Shift).Press(ConsoleKey.RightArrow).Text);
        Assert.Equal("feature/login", box.Press(ConsoleKey.Backspace).Type("a").Press(ConsoleKey.RightArrow).Text);
    }

    // ---------- a question at a terminal ----------

    private const string Left = "\e[1;2D", ToStart = "\e[1;2H", CtrlC = "\x03", CtrlV = "\x16", CtrlX = "\x18", CtrlU = "\x15"; // with Shift

    /// <summary>Runs a program at the terminal of somebody at the other end, and waits until it has ended.</summary>
    internal static void With(RemotePerson person, Action program, Action<RemotePerson> use)
    {
        using (person)
        {
            Task work = person.Runs(program);
            use(person);
            Assert.True(work.Wait(TimeSpan.FromSeconds(20)), $"The program does not end. The screen shows:\n{person.Text}");
        }
    }

    [Fact]
    public void Ctrl_C_copies_in_a_question_and_the_next_one_cancels()
    {
        string? answer = "not yet";
        bool cancelled = false;
        With(new RemotePerson(), () =>
        {
            answer = new TextBox("Name").Ask();
            try
            {
                new TextBox("Town").Ask();
            }
            catch (OperationCanceledException)
            {
                cancelled = true;
            }
        }, person =>
        {
            person.Sees("? Name").Types("Ann").Sees("Ann").Types(ToStart).Sees("Ctrl+C copy").Types(CtrlC).Misses("Ctrl+C copy");
            person.Types("\e[F" + CtrlV + "\r").Sees("? Town").Types(CtrlV).Sees("Town  Ann").Types(Left).Sees("Ctrl+C copy").Types(CtrlC + CtrlC).Sees("cancelled");
        });
        Assert.Equal(("AnnAnn", true), (answer, cancelled));
    }

    [Fact]
    public void Two_persons_do_not_share_what_they_copy()
    {
        string? first = null, second = null;
        With(new RemotePerson(), () => first = new TextBox("Name").Ask(), person =>
        {
            person.Sees("? Name").Types("Ann" + ToStart).Sees("Ctrl+C copy").Types(CtrlC).Misses("Ctrl+C copy");
            With(new RemotePerson(), () => second = new TextBox("Name").Ask(), other => other.Sees("? Name").Types("Evan" + CtrlV + "\r"));
            person.Types(CtrlU + CtrlV + CtrlV + "\r");
        });
        Assert.Equal(("AnnAnnAnn", "Evan"), (first, second));
    }

    [Fact]
    public void The_text_goes_into_the_clipboard_once()
    {
        using var _ = new Variables(("TERM_PROGRAM", "WezTerm"));
        var screen = new MemoryScreen(40, 8);
        var keys = new TestInputReader();
        keys.SendText("Ann");
        keys.SendKey(ConsoleKey.Home, modifiers: Shift);
        keys.SendKey(ConsoleKey.C, '\x03', Control);
        keys.SendEnter();
        string? answer = null;
        screen.Run(() => answer = new TextBox("Name", keys).Ask());
        Assert.Equal("Ann", answer);
        Assert.Equal(2, screen.Codes.Split($"\e]52;c;{Convert.ToBase64String("Ann"u8)}\e\\").Length);
        Assert.Equal("✓ Name  Ann", screen.Text);
    }

    [Fact]
    public void A_terminal_without_a_clipboard_says_so()
    {
        using var _ = new Variables(("TERM_PROGRAM", "Apple_Terminal"));
        var screen = new MemoryScreen(60, 8);
        screen.Run(() => Looks("""
            ? Text  one two three
              ! Ctrl+V has the text, the clipboard does not
            """, Typed().Press(ConsoleKey.LeftArrow, Shift).Press(ConsoleKey.C, Control)));
        Assert.DoesNotContain("\e]52", screen.Codes);
    }

    // ---------- a full window ----------

    [Fact]
    public void A_window_shows_what_a_field_says_about_Ctrl_C()
    {
        var box = new TextBox("Text").StartWith(new string('x', 90_000)); // too long for the clipboard of a terminal
        With(new RemotePerson(60), () => UI.FullScreen(() => box, keys => { }), person => person
            .Sees("? Text").Types(ToStart).Sees("Ctrl+X cut").Types(CtrlC).Sees("the clipboard does not").Types("\e[F").Misses("the clipboard").Types(CtrlC));
    }

    [Fact]
    public void Ctrl_C_copies_in_a_window_and_the_next_one_ends_it()
    {
        bool? done = null;
        var box = new TextBox("Name");
        With(new RemotePerson(), () => done = UI.FullScreen(() => new Stack("a window", box)), person =>
        {
            person.Sees("? Name").Types("Ann" + ToStart).Sees("Ctrl+C copy").Types(CtrlC).Misses("Ctrl+C copy").Types("\e[F" + CtrlV).Sees("AnnAnn");
            person.Types(CtrlC).Misses("a window");
        });
        Assert.Equal((false, "AnnAnn"), (done!.Value, box.Text));
    }

    [Fact]
    public void In_a_window_the_marked_text_has_the_keys_before_the_program()
    {
        int closed = 0;
        var box = new TextBox("Name").Type("Ann Evan");
        With(new RemotePerson(60), () => UI.FullScreen(() => box, keys => keys.On("Ctrl+X", "close it", () => closed++)), person =>
        {
            person.Sees("Ctrl+X close it").Types(Left).Sees("Ctrl+X cut").Misses("close it").Types(CtrlX).Sees("Ctrl+X close it");
            person.Types(CtrlX);
            for (long end = Environment.TickCount64 + 20_000; closed == 0 && Environment.TickCount64 < end; Thread.Sleep(5)) { }
            person.Types(CtrlC);
        });
        Assert.Equal((1, "Ann Eva"), (closed, box.Text));
    }

    [Fact]
    public void Escape_in_a_window_takes_the_mark_away_first()
    {
        var box = new TextBox("Name").Type("Ann");
        With(new RemotePerson(), () => UI.FullScreen(() => box, keys => { }), person =>
        {
            person.Sees("? Name").Types(Left).Sees("Ctrl+X cut").Types("\e").Misses("Ctrl+X cut");
            person.Sees("? Name").Types("\e").Misses("? Name");
        });
        Assert.Equal("Ann", box.Text);
    }

    [Fact]
    public void Tab_leaves_the_field_and_takes_its_mark_away()
    {
        TextBox name = new TextBox("Name").Type("Ann"), town = new TextBox("Town");
        With(new RemotePerson(60), () => UI.FullScreen(() => new Stack(name, town), keys => { }), person =>
        {
            person.Sees("? Name").Types(ToStart).Sees("Ctrl+X cut").Types("\t").Misses("Ctrl+X cut").Types("\e[Z" + "x").Sees("xAnn").Types(CtrlC);
        });
        Assert.Equal("xAnn", name.Text);
    }

    [Fact]
    public void A_question_on_a_window_copies_too()
    {
        string? town = null;
        bool? done = null;
        With(new RemotePerson(60, 12), () => done = UI.FullScreen(() => "a window", keys => keys.On("a", "ask", () => town = new TextBox("Town").Ask())), person =>
        {
            person.Sees("a window").Types("a").Sees("? Town").Types("Leeds" + ToStart).Sees("Ctrl+X cut").Types(CtrlC).Misses("Ctrl+X cut").Types("\r");
            person.Misses("Town").Types("a").Sees("? Town").Types("York" + ToStart).Sees("Ctrl+X cut").Types(CtrlC + CtrlC).Misses("a window");
        });
        Assert.Equal(("Leeds", false), (town, done!.Value));
    }
}
