using Xunit;

namespace Consolette.Tests;

public sealed class FormTests
{
    private static Form User(IInputReader? reader = null) => new Form("New user", reader).Text("name", "Name", x => x.Required()).Number("age", "Age", x => x.Range(18, 99))
        .Select("role", "Role", ["Developer", "Designer"]).Confirm("news", "News?").Submit("Create");

    [Fact]
    public void A_form_shows_all_questions_at_once() => Shown.Is("""
        ╭─ New user ────────────────────────────────────────╮
        │   Name    Ann                                     │
        │                                                   │
        │ ▸ Age     12                                      │
        │           ✗ Please type a number from 18 to 99    │
        │                                                   │
        │   Role    Developer ▼                             │
        │                                                   │
        │   News?   No ●○ Yes                               │
        │                                                   │
        │         [ Create ]                                │
        ╰───────────────────────────────────────────────────╯
          Tab next   Enter next field   Esc cancel   Shift+Tab back
        """, User().Type("Ann").Press(ConsoleKey.Enter).Type("12").Press(ConsoleKey.Enter), 80);

    [Fact]
    public void The_answers_have_names_and_types()
    {
        TestInputReader keys = PromptTests.Keys("Ann\r34\r", ConsoleKey.DownArrow, ConsoleKey.Enter, ConsoleKey.Y, ConsoleKey.Enter, ConsoleKey.Enter);
        string log = PromptTests.Recorded(() =>
        {
            FormAnswers user = User(keys).Ask();
            Assert.Equal(["name", "age", "role", "news"], user.Names);
            Assert.Equal("Ann", user.Text("name"));
            Assert.Equal(34, user.Get<int>("AGE"));
            Assert.Equal(34, user.Number("age"));
            Assert.Equal("34", user.Text("age"));
            Assert.Equal("Designer", user.Get<string>("role"));
            Assert.False(user.Yes("news"));
            Assert.Contains("no field \"x\"", Assert.Throws<KeyNotFoundException>(() => user["x"]).Message);
            Assert.Throws<InvalidCastException>(() => user.Get<DateOnly>("name"));
        });
        Assert.Equal("✓ New user  Ann, 34, Designer, No\n", log);
    }

    [Fact]
    public void Letters_answer_yes_and_no_without_leaving_the_form()
    {
        Form form = new Form("Data").Confirm("ok", "Good?").Text("name", "Name").Type("y");
        Assert.Contains("No ○● Yes", form.ToText());
        Assert.Equal(0, form.FocusedFieldIndex);
    }

    [Fact]
    public void The_arrows_walk_through_a_form_and_change_no_number()
    {
        Form form = new Form("Data").Text("name", "Name").Number("effort", "Effort", x => x.Range(1, 10).StartWith("3")).Question("due", new ValueBox<DateOnly>("Due")).Submit("Save");
        foreach (int field in new[] { 1, 2, 3, 3 }) Assert.Equal(field, form.Press(ConsoleKey.DownArrow).FocusedFieldIndex);
        foreach (int field in new[] { 2, 1, 0, 0 }) Assert.Equal(field, form.Press(ConsoleKey.UpArrow).FocusedFieldIndex);
        form.Press(ConsoleKey.Tab).Press(ConsoleKey.PageUp).Press(ConsoleKey.PageDown);
        Assert.Equal(3, form.FocusedField is NumberBox effort ? effort.Value : 0);
        Assert.Equal(4, new NumberBox("Effort").StartWith("3").Press(ConsoleKey.UpArrow).Value); // alone the arrows still change it
    }

    [Fact]
    public void The_last_line_names_the_key_that_changes_the_answer()
    {
        (IFormInput Field, string Keys)[] all =
        [
            (new TextBox("A"), ""), (new NumberBox("A"), ""), (new PasswordBox("A"), ""), (new Toggle("A"), "Space switch   "), (new Slider("A"), "←→ change   "),
            (new Rating("A"), "←→ choose   "), (new Confirm("A"), "←→ move   "), (new Confirm("A").MustType("shop"), ""), (new MultiSelect<string>("A").Items("a", "b"), "Space choose   "),
            (new Toggles("A").Items("a", "b"), "Space switch   "), (new Arrange<string>("A").Items("a", "b"), "Space take   "),
            (new Select<string>("A").Items("a", "b"), "↑↓ choose   "), (new SearchBox<string>("A").Items("a", "b"), "↑↓ choose   "), (new ColorPicker("A"), "↑↓ choose   "),
            (new DatePicker("A"), "↑↓ week   "), (new DateTimePicker("A"), "↑↓ week   "), (new TimePicker("A"), "↑↓ change   "),
        ];
        foreach ((IFormInput field, string keys) in all)
            Assert.Equal($"  Tab next   Enter next field   {keys}Esc cancel   Shift+Tab back", Shown.Text(new Form("Data").Question("a", field).Text("b", "B").Submit("Save").Width(100), 100).Split('\n')[^1]);
    }

    [Fact]
    public void With_little_room_that_key_is_worth_more_than_tab()
    {
        Form form = new Form("Data").Toggle("https", "HTTPS").Text("name", "Name").Submit("Save");
        foreach ((int width, string line) in new[]
        {
            (59, "  Tab next   Enter next field   Space switch   Esc cancel"), (58, "  Enter next field   Space switch   Esc cancel"),
            (48, "  Enter next field   Space switch   Esc cancel"), (47, "  Enter next field   Space switch"), (35, "  Enter next field   Space switch"), (32, "  Enter next field"),
        })
            Assert.Equal(line, Shown.Text(form, width).Split('\n')[^1]);
    }

    [Fact]
    public void The_button_checks_everything_and_goes_to_the_first_problem()
    {
        Form form = User().Press(ConsoleKey.Tab, ConsoleModifiers.Shift);
        Assert.Null(form.FocusedField);
        Assert.Contains("▐ Create ▌", form.ToText());
        form.Press(ConsoleKey.Enter);
        Assert.Equal(0, form.FocusedFieldIndex);
        Assert.Contains("✗ Please type something", form.ToText());
        Assert.Contains("✗ Please type a whole number", form.ToText());
    }

    [Fact]
    public void A_changed_field_says_what_is_wrong_when_it_is_left()
    {
        Form form = User().Press(ConsoleKey.Tab).Type("5").Press(ConsoleKey.Tab);
        Assert.Equal(2, form.FocusedFieldIndex); // it does not hold the user back
        Assert.Contains("from 18 to 99", form.ToText());
        Assert.DoesNotContain("type something", form.ToText()); // this field was only passed
    }

    [Fact]
    public void The_form_can_check_all_answers_together()
    {
        Form form = new Form("Password").Password("one", "Password").Password("two", "Again")
            .Validate(x => x.Text("one") != x.Text("two") ? "The passwords are not the same" : null).Submit("Save");
        form.Type("abc").Press(ConsoleKey.Tab).Type("abd").Press(ConsoleKey.Enter).Press(ConsoleKey.Enter);
        Assert.Contains("✗ The passwords are not the same", form.ToText());
        Assert.DoesNotContain("same", form.Press(ConsoleKey.Tab).ToText());
    }

    [Fact]
    public void A_slow_check_of_a_field_brings_the_cursor_back()
    {
        TestInputReader keys = PromptTests.Keys("ann\r\r\r2\r\r\r");
        PromptTests.Recorded(() =>
        {
            FormAnswers answers = new Form("Login", keys)
                .Text("user", "User", x => x.ValidateAsync(name => Task.FromResult(name == "ann" ? "This name is taken" : null)))
                .Text("city", "City").Submit("Go").Ask();
            Assert.Equal("ann2", answers.Text("user"));
        });
    }

    [Fact]
    public void The_list_with_the_cursor_is_open()
    {
        Form form = User().FocusOn("role");
        Assert.Contains("❯ Developer", form.ToText());
        Assert.Contains("❯ Designer", form.Press(ConsoleKey.DownArrow).ToText());
        Assert.DoesNotContain("❯", form.Press(ConsoleKey.Tab).ToText());
    }

    [Fact]
    public void Everything_can_stand_between_the_fields()
    {
        Form form = new Form("Order").Show("Your basket").Show(new Table("Item", "Price").Row("Tea", "3")).Text("name", "Name")
            .Question("tip", new NumberBox<decimal>("Tip").Unit("€")).SelectMany("extra", "Extras", ["Milk", "Sugar"], more: x => x.Preselect("Milk"));
        string text = form.ToText();
        Assert.Contains("Your basket", text);
        Assert.Contains("Tea", text);
        Assert.Contains("Milk ▼", text);
        Assert.Contains("€", text);
        Assert.Throws<ArgumentException>(() => form.Text("name", "Again"));
    }

    [Theory]
    [InlineData(200)]
    [InlineData(50)]
    [InlineData(20)]
    [InlineData(12)]
    [InlineData(1)]
    public void A_form_fits_into_every_window(int width)
    {
        foreach (PromptStyle style in PromptStyles.All)
        {
            Form form = User().Style(style);
            (int columns, int rows) = form.Measure(width);
            Assert.InRange(columns, 1, width);
            Assert.Equal(rows, form.Rows(width));
        }
    }

    [Fact]
    public void In_a_low_window_the_field_with_the_cursor_is_visible()
    {
        Form form = new Form("Data");
        for (int i = 0; i < 12; i++) form.Text("f" + i, "Field " + i);
        for (int height = 6; height < 32; height++)
        {
            for (int i = 0; i <= 12; i++)
            {
                var buffer = Rendering.ScreenBuffer.Create(50, height);
                form.Render(buffer, 0, 0, 50);
                string all = string.Join('\n', Enumerable.Range(0, height).Select(y => string.Concat(Enumerable.Range(0, 50).Select(x => buffer.ReadCell(x, y).Rune.ToString()))));
                Assert.True(all.Contains(i < 12 ? "▸ Field " + i : "▐ Submit"), $"height {height}, stop {i}:\n{all}");
                form.Press(ConsoleKey.Tab);
            }
        }
    }

    // ---------- the questions are answered together with the form ----------

    [Fact]
    public void A_field_keeps_its_older_answers()
    {
        List<string> names = ["Ann"], notes = [], hidden = [];
        Form Person() => new Form("Person").Text("name", "Name", box => box.History(names)).Question("note", new TextArea("Note").History(notes))
            .Text("other", "Other", box => box.History(hidden).Default("nobody")).When(answers => answers.Text("name") == "x");
        UI.Test(() => Person().Ask(), keys => keys.Up().See("Ann").Press(ConsoleKey.Backspace, 3).Type("Evan").Tab().Type("one").Tab().Enter());
        Assert.Equal(["Ann", "Evan"], names);
        Assert.Equal(["one"], notes);
        Assert.Empty(hidden); // nobody has asked it

        UI.Test(() => new Dialog("Person").Show(Person()).Button("Save").Ask(), keys => keys.Type("Mary").Tab(2).Enter());
        UI.Test(() => new Dialog("Name").Show(new TextBox("Name").History(names)).Button("Save").Ask(), keys => keys.Type("Lucy").Enter().Enter());
        Assert.Equal(["Ann", "Evan", "Mary", "Lucy"], names);

        Assert.Throws<OperationCanceledException>(() => UI.Test(() => Person().Ask(), keys => keys.Type("Kate").Escape()));
        Assert.Equal(["Ann", "Evan", "Mary", "Lucy"], names);
    }

    [Fact]
    public void Every_question_knows_its_own_answer()
    {
        var name = new TextBox("Name");
        var sure = new Confirm("Sure?");
        Form form = new Form("Person").Question(name).Question(sure);
        UI.Test(() => form.Ask(), keys => keys.Type("Ann").Enter().Type("y").Enter().Enter());
        Assert.Equal("Ann", name.Answer);
        Assert.True(sure.Result);

        // The same questions in a new form begin with what is in them.
        UI.Test(() => new Form("Person").Question(name).Question(sure).Ask(), keys => keys.See("Ann").Type("e").Enter().Enter().Enter());
        Assert.Equal("Anne", name.Answer);
    }

    [Fact]
    public void A_form_that_stays_in_a_window_takes_one_answer_after_the_other()
    {
        var answers = new List<string>();
        Form form = new Form("Person").Text("name", "Name").OnAnswer(person => answers.Add(person.Text("name")));
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Run(() => form, (ScreenKeys own) => own.On("F12", "leave", own.Close));
        }), keys => keys.Type("Ann").Click("Submit").Click("Ann").Press(ConsoleKey.End).Type("e").Click("Submit").Press(ConsoleKey.F12));
        Assert.Equal(["Ann", "Anne"], answers);
    }
}
