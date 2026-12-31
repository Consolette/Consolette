namespace Consolette.Tests;

/// <summary>The mouse marks a part of a typed text: with the button down, and with two or three clicks.</summary>
public sealed class MouseMarkTests
{
    private const ConsoleModifiers Control = ConsoleModifiers.Control, Alt = ConsoleModifiers.Alt, Shift = ConsoleModifiers.Shift;

    private static void Try(UiComponent part, Action<UiKeys> keys, int width = 40, int height = 12) =>
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Run(() => part, own => own.On("F12", "leave", own.Close).ShowKeys(false));
        }), keys, width, height);

    private static TextBox Box(string text) => new TextBox("Text").StartWith(text);

    private static TextArea Area(string text) => new TextArea("Notes").StartWith(text);

    // ---------- letters ----------

    [Theory]
    [InlineData("wo", "thr", "one t[wo thr]ee")]
    [InlineData("two", "two", "one [two] three")]
    [InlineData("three", "one", "on[e two t]hree")] // to the left, with the letter that was pressed
    [InlineData("one", "two three", "[one two three]")]
    [InlineData("w", "w", "one two three")] // the pointer has not left the letter, so it is a click
    public void The_mark_goes_from_the_letter_that_was_pressed_to_the_pointer(string from, string to, string expected)
    {
        TextBox box = Box("one two three");
        Try(box, keys => keys.Drag(from, to).Marks("? Text  " + expected).Leave());
    }

    [Fact]
    public void Beside_the_text_everything_up_to_its_end_is_marked() => Try(Box("one two three"), keys => keys
        .Drag(12, 0, 39, 0).Marks("? Text  one [two three]")
        .Drag(12, 0, 0, 0).Marks("? Text  [one t]wo three")
        .Drag(12, 0, 14, 9).Marks("? Text  one [two] three") // below the text its column counts
        .Drag(30, 0, 12, 0).Marks("? Text  one [two three]") // from behind the text
        .Drag(30, 0, 38, 0).Marks("? Text  one two three")
        .Leave());

    [Fact]
    public void The_mark_can_turn_around_and_vanish_again()
    {
        TextBox box = Box("one two three");
        Try(box, keys => keys
            .Down("two").Marks("? Text  one two three").To("three").Marks("? Text  one [two t]hree").To("one").Marks("? Text  [one t]wo three")
            .To("two").Marks("? Text  one two three").Look(_ => Assert.Equal(4, box.CursorPosition)).To("w").Marks("? Text  one [tw]o three").Release()
            .Look(_ => Assert.Equal(6, box.CursorPosition)).Type("X").Look(_ => Assert.Equal("one Xo three", box.Text)).Leave());
    }

    [Fact]
    public void What_was_marked_is_copied_cut_and_replaced() => Try(Box("one two three"), keys => keys
        .Drag("two", "two").Press(ConsoleKey.C, with: Control).Marks("? Text  one two three")
        .Press(ConsoleKey.End).Press(ConsoleKey.V, with: Control).See("one two threetwo")
        .Drag("one", "one").Type("1").See("Text  1 two threetwo")
        .Press(ConsoleKey.Z, with: Alt).Marks("? Text  [one] two threetwo")
        .Press(ConsoleKey.X, with: Control).See("Text   two threetwo").Leave());

    [Fact]
    public void A_click_takes_the_mark_away_and_puts_the_cursor_there()
    {
        TextBox box = Box("one two three");
        Try(box, keys => keys.Drag("one", "two").Marks("? Text  [one two] three").Click("w").Marks("? Text  one two three").Look(_ => Assert.Equal(5, box.CursorPosition)).Leave());
    }

    [Theory]
    [InlineData("日本と大阪", 10, 12, "日[本と]大阪")] // a wide letter has two columns, and both are the letter
    [InlineData("日本と大阪", 11, 13, "日[本と]大阪")]
    [InlineData("日本と大阪", 13, 11, "日[本と]大阪")]
    [InlineData("日本と大阪", 10, 11, "日本と大阪")]
    [InlineData("a👩‍👩‍👧be\u0301", 9, 11, "a[👩‍👩‍👧b]e\u0301")]
    [InlineData("a👩‍👩‍👧be\u0301", 12, 11, "a👩‍👩‍👧[be\u0301]")]
    public void Nothing_is_cut_in_two(string text, int from, int to, string expected) => Try(Box(text), keys => keys.Drag(from, 0, to, 0).Marks("? Text  " + expected).Leave());

    [Fact]
    public void Shift_and_a_click_mark_from_the_cursor()
    {
        TextBox box = Box("one two three");
        Try(box, keys => keys.Click("one").Down("three", Shift).Marks("? Text  [one two t]hree").To("two").Marks("? Text  [one t]wo three").Release()
            .Down("w", Shift).Marks("? Text  [one tw]o three").Release().Look(_ => Assert.Equal(6, box.CursorPosition)).Leave());
    }

    // ---------- words and the line ----------

    [Theory]
    [InlineData("foo_bar(baz, qux)", "foo", "[foo_bar](baz, qux)")]
    [InlineData("foo_bar(baz, qux)", "az", "foo_bar([baz], qux)")]
    [InlineData("foo_bar(baz, qux)", ", ", "foo_bar(baz[,] qux)")]
    [InlineData("foo_bar(baz, qux)", " qux", "foo_bar(baz,[ ]qux)")]
    [InlineData("a := b", ":=", "a [:=] b")]
    [InlineData("日本 👩‍👩‍👧x ok", "x ok", "日本 [👩‍👩‍👧x] ok")]
    [InlineData("日本 👩‍👩‍👧x ok", "本", "[日本] 👩‍👩‍👧x ok")]
    [InlineData("naïve cafe\u0301 no", "fe\u0301", "naïve [cafe\u0301] no")]
    public void Two_clicks_mark_what_belongs_together(string text, string on, string expected) =>
        Try(Box(text), keys => keys.Click(on, times: 2).Marks("? Text  " + expected).Leave());

    [Fact]
    public void Three_clicks_mark_the_line_and_the_fourth_one_begins_again()
    {
        TextBox box = Box("one two three");
        Try(box, keys => keys.Click("two", times: 3).Marks("? Text  [one two three]").Click("two").Marks("? Text  one two three").Look(_ => Assert.Equal(4, box.CursorPosition))
            .Click("two").Marks("? Text  one [two] three").Type("2").Look(_ => Assert.Equal("one 2 three", box.Text)).Leave());
    }

    [Fact]
    public void Two_clicks_behind_the_text_mark_its_last_word() => Try(Box("one two three"), keys => keys
        .Click(35, 0, times: 2).Marks("? Text  one two [three]").Press(ConsoleKey.Home).Click(35, 0, times: 2).Marks("? Text  one two [three]").Leave());

    [Fact]
    public void After_two_clicks_the_mark_grows_by_words() => Try(Box("one two three, four"), keys => keys
        .Click("two").Down("two").To("hree").Marks("? Text  one [two three], four").To("four").Marks("? Text  one [two three, four]")
        .To("e two").Marks("? Text  [one two] three, four").To("two").Marks("? Text  one [two] three, four").Release().Leave());

    [Fact]
    public void A_movement_is_no_click() => Try(Box("one two three"), keys => keys
        .Drag("two", "three").Click("two").Marks("? Text  one two three").Leave());

    // ---------- a long text ----------

    [Fact]
    public void The_mark_goes_over_rows()
    {
        TextArea area = Area("Dear Ann,\n\nsee you in Leeds");
        Try(area, keys => keys
            .Drag("Ann", "see").MarksRows("Dear [Ann, ]", "[ ]", "[see] you in Leeds")
            .Down("you").To("Ann").MarksRows("Dear [Ann, ]", "[ ]", "[see y]ou in Leeds")
            .To(20, 2).MarksRows("Dear Ann,", "[ ]", "[see y]ou in Leeds") // the empty row
            .To(0, 1).MarksRows("[Dear Ann, ]", "[ ]", "[see y]ou in Leeds")
            .To(30, 1).MarksRows("Dear Ann,[ ]", "[ ]", "[see y]ou in Leeds")
            .To(30, 9).MarksRows("Dear Ann,", string.Empty, "see [you in Leeds]").Release().Press(ConsoleKey.Delete).Look(_ => Assert.Equal("Dear Ann,\n\nsee ", area.Text)).Leave());
    }

    [Fact]
    public void Two_clicks_mark_a_word_and_three_a_line_of_a_long_text()
    {
        TextArea area = Area("Dear Ann,\n\nsee you in Leeds");
        Try(area, keys => keys
            .Click("you", times: 2).MarksRows("Dear Ann,", string.Empty, "see [you] in Leeds")
            .Click("you").MarksRows("Dear Ann,", string.Empty, "[see you in Leeds]")
            .Click(5, 2, times: 2).MarksRows("Dear Ann,", string.Empty, "see you in Leeds") // there is nothing in an empty row
            .Click(30, 1, times: 2).MarksRows("Dear Ann[,]", string.Empty, "see you in Leeds").Leave());
    }

    [Fact]
    public void Rows_that_are_broken_are_one_line() => Try(Area("one two three four five six seven\neight"), keys => keys
        .Drag("four", "five").MarksRows("one two three", "[four five] six", "seven", "eight")
        .Drag("four", "three").MarksRows("one two thre[e ]", "[f]our five six", "seven", "eight")
        .Down("four").To(19, 1).MarksRows("one two three", "[f]our five six", "seven", "eight").Release()
        .Click("five", times: 3).MarksRows("[one two three ]", "[four five six ]", "[seven]", "eight").Leave(), width: 20);

    [Fact]
    public void A_long_text_scrolls_with_the_pointer()
    {
        TextArea area = Area(string.Join('\n', Enumerable.Range(1, 40).Select(i => $"row {i}")));
        Try(area, keys => keys
            .Press(ConsoleKey.Home, with: Control).See("row 1").Down("row 5").To(4, 11).See("row 11").To(4, 11).To(4, 11).See("row 17").Marks("? Notes").Release().Press(ConsoleKey.C, with: Control)
            .Press(ConsoleKey.End, with: Control).Down("row 38").To(4, 0).To(4, 0).To(4, 0).See("row 30").Release().Press(ConsoleKey.Delete)
            .Look(_ => Assert.StartsWith("row 1\n", area.Text)).Leave(), height: 10);
        Assert.EndsWith("row 40", area.Text);
        Assert.True(area.Text.Length < 260, area.Text);
    }

    // ---------- other fields and questions ----------

    [Fact]
    public void A_password_is_marked_but_nobody_learns_its_words() => Try(new PasswordBox("Password").StartWith("my dog 7"), keys => keys
        .Drag(14, 0, 15, 0).Marks("? Password  ••[••]••••").Click(14, 0, times: 2).Marks("? Password  [••••••••]")
        .Press(ConsoleKey.C, with: Control).See("A secret text is not copied").Leave());

    [Fact]
    public void What_was_said_about_a_copy_goes_with_the_next_click_or_mark() => Try(new PasswordBox("Password").StartWith("my dog 7"), keys =>
    {
        void Copy() => keys.Wait(1).Click(14, 0, times: 2).Press(ConsoleKey.C, with: Control).See("not copied");
        Copy();
        keys.Click(12, 0).Look(window => Assert.DoesNotContain("not copied", window.Text));
        Copy();
        keys.Wait(1).Drag(14, 0, 16, 0).Marks("? Password  ••[•••]•••").Look(window => Assert.DoesNotContain("not copied", window.Text)).Leave();
    });

    [Fact]
    public void In_a_field_with_a_form_of_its_own_the_mouse_only_puts_the_cursor()
    {
        TextBox box = new TextBox("Phone").Pattern("##-##").StartWith("1234");
        Try(box, keys => keys.Drag("2", "4").Marks("? Phone  12-34").Click("2", times: 2).Marks("? Phone  12-34").Press(ConsoleKey.Delete).Look(_ => Assert.DoesNotContain("2", box.Text)).Leave());
    }

    [Fact]
    public void In_a_form_the_mark_stays_in_the_field_that_was_pressed()
    {
        Form form = new Form("Order").Text("name", "Name", box => box.StartWith("Ann Miller")).Text("town", "Town", box => box.StartWith("Leeds or London"));
        Try(form, keys => keys
            .Down("Leeds").To("or").Look(window => Assert.Contains("[Leeds o]r London", MarkedTextTests.Look(window, window.Width)))
            .To("Miller").Look(window => Assert.Contains("Ann Miller", MarkedTextTests.Look(window, window.Width))).Release()
            .Drag("Ann", "Mill").Look(window => Assert.Contains("[Ann Mill]er", MarkedTextTests.Look(window, window.Width)))
            .Look(window => Assert.Contains("Leeds or London", MarkedTextTests.Look(window, window.Width))).Leave(), height: 16);
    }

    [Fact]
    public void In_a_dialog_and_in_a_question_on_a_window()
    {
        string answer = string.Empty;
        UI.Test(() => UI.FullScreen(() => new Pane("the page below"), own => own.Mouse().On("F2", "ask", () => answer = Box("one two three").Ask())
                .On("F3", "dialog", () => new Dialog("Person").Show(new Form().Text("name", "Name", box => box.StartWith("Ann Miller"))).Button("Save").Ask())),
            keys => keys.Press(ConsoleKey.F2).Drag("two", "two").Look(window => Assert.Contains("one [two] three", MarkedTextTests.Look(window, window.Width)))
                .Click("one", times: 2).Look(window => Assert.Contains("[one] two three", MarkedTextTests.Look(window, window.Width))).Type("1").Enter().Look(_ => Assert.Equal("1 two three", answer))
                .Press(ConsoleKey.F3).Drag("Mill", "Mill").Look(window => Assert.Contains("Ann [Mill]er", MarkedTextTests.Look(window, window.Width))).Escape().Escape().Escape(), 60, 20);
    }

    // ---------- the program ----------

    [Fact]
    public void A_program_that_reads_its_keys_hears_nothing_of_a_movement()
    {
        var got = new List<ConsoleKey>();
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Show(() => "hello");
            for (int i = 0; i < 3; i++) got.Add(screen.ReadKey().Key);
        }), keys => keys.Type("a").To("hello").To("llo").Release().Type("b").Point(1, _ => new MouseReport(MouseAction.Release, 3, 3)).Type("c"));
        Assert.Equal([ConsoleKey.A, ConsoleKey.B, ConsoleKey.C], got);
    }

    [Fact]
    public void Who_types_does_not_mark_any_more()
    {
        TextBox box = Box("one two three");
        Try(box, keys => keys.Down("one").To("two").Type("X").To("hree").Marks("? Text  Xwo three").Release().Look(_ => Assert.Equal("Xwo three", box.Text)).Leave());
    }

    [Fact]
    public void A_movement_over_a_list_or_a_button_does_nothing()
    {
        var taken = new List<string>();
        Select<string> list = new Select<string>("Town").Items("London", "Leeds", "Durham").OnAnswer(taken.Add);
        Try(list, keys => keys.Down("Leeds").To("Durham").Release().Enter().Click("Durham", times: 2).Look(_ => Assert.Equal(["Leeds", "Durham"], taken)).Leave());
    }

    [Fact]
    public void A_text_that_the_program_changes_meanwhile_is_not_marked()
    {
        TextBox box = Box("one two three");
        Try(box, keys => keys.Down("one").Look(_ => box.Type("X")).To(12, 0).Release().Press(ConsoleKey.End).Marks("? Text  Xone two three").Leave());
    }

    [Fact]
    public void Without_the_place_a_test_says_what_is_on_the_screen() => Assert.Contains("Cannot click on \"four\", it is not on the screen.",
        Assert.Throws<InvalidOperationException>(() => Try(Box("one two three"), keys => keys.Drag("one", "four"))).Message);
}

/// <summary>The single steps of a mouse, and a look at what is marked.</summary>
internal static class MouseSteps
{
    /// <summary>The button goes down on the first letter of this text.</summary>
    public static UiKeys Down(this UiKeys keys, string on, ConsoleModifiers with = 0) => keys.At(MouseAction.Press, on, with);

    /// <summary>The pointer goes to the first letter of this text.</summary>
    public static UiKeys To(this UiKeys keys, string text) => keys.At(MouseAction.Drag, text);

    public static UiKeys To(this UiKeys keys, int column, int row) => keys.Point(1, _ => new MouseReport(MouseAction.Drag, column, row));

    /// <summary>The button goes up.</summary>
    public static UiKeys Release(this UiKeys keys) => keys.Point(1, _ => new MouseReport(MouseAction.Release, 0, 0));

    private static UiKeys At(this UiKeys keys, MouseAction action, string text, ConsoleModifiers with = 0) =>
        keys.Point(1, window => keys.Find(window, text) is var (column, row) ? new MouseReport(action, column, row, with) : default);

    /// <summary>The first row of the window, with [ and ] around everything that is marked.</summary>
    public static UiKeys Marks(this UiKeys keys, string row) =>
        keys.Look(window => Assert.Equal(row, MarkedTextTests.Look(window, window.Width).Split('\n')[0].TrimEnd()));

    /// <summary>The rows of a long text, without what stands before them.</summary>
    public static UiKeys MarksRows(this UiKeys keys, params string[] rows) => keys.Look(window => Assert.Equal(string.Join('\n', rows),
        string.Join('\n', MarkedTextTests.Look(window, window.Width).Split('\n').Where(row => row.StartsWith('│')).Select(row => row[1..].Trim()))));

    /// <summary>Closes the window, whatever is marked and asked.</summary>
    public static void Leave(this UiKeys keys) => keys.Press(ConsoleKey.F12);
}
