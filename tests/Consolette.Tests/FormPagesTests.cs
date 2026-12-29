using Xunit;

namespace Consolette.Tests;

/// <summary>Fields that depend on other answers, and forms with several pages.</summary>
public sealed class FormPagesTests
{
    private static readonly string[] England = ["London", "Leeds"], Austria = ["Wien", "Graz"], All = ["a", "b", "c"], Some = ["c", "b"];

    private static Form Project() => new Form("New project")
        .Page("Basics").Text("name", "Name", x => x.Required()).Confirm("docker", "Docker?")
        .Page("Docker").When(a => a.Yes("docker")).Text("image", "Image", x => x.StartWith("dotnet:10")).Number("port", "Port", x => x.StartWith("80").Range(1, 65535))
        .Page("Place").Text("street", "Street").Submit("Create");

    private static Form Address() => new Form("Address").Select("country", "Country", ["England", "Austria"])
        .Select("city", "City", a => a.Text("country") == "Austria" ? Austria : England);

    [Fact]
    public void A_field_is_shown_only_when_it_is_needed()
    {
        FormAnswers? answers = null;
        Recording log = UI.Test(() => answers = new Form("App").Confirm("docker", "Docker?").Text("image", "Image", x => x.Required()).When(a => a.Yes("docker")).Text("note", "Note").Ask(),
            keys => keys.Look(window => Assert.False(window.Contains("Image"))).Type("y").See("Image").Down().Type("nginx").Up().Type("n")
                .Look(window => Assert.False(window.Contains("Image"))).Down().Type("x").Enter().Enter());
        Assert.Equal(["docker", "note"], answers!.Names);
        Assert.False(answers.Has("image"));
        Assert.True(answers.Has("note"));
        Assert.Contains("was hidden", Assert.Throws<KeyNotFoundException>(() => answers.Text("image")).Message);
        Assert.Equal("✓ App  No, x", log.Text);
    }

    [Fact]
    public void A_condition_can_look_at_something_else_too()
    {
        bool isAdmin = false;
        Form form = new Form("x").Text("a", "A").Text("b", "B").When(_ => isAdmin);
        Assert.Single(form.Fields);
        isAdmin = true;
        Assert.Equal(2, form.Type("x").Fields.Count);
    }

    [Fact]
    public void Two_conditions_have_to_be_true_together()
    {
        Form form = new Form("x").Toggle("a", "A").Toggle("b", "B").Text("c", "C").When(x => x.Yes("a")).When(x => x.Yes("b"));
        Assert.Equal(2, form.Fields.Count);
        form.Press(ConsoleKey.Spacebar);
        Assert.Equal(2, form.Fields.Count);
        form.Press(ConsoleKey.Tab).Press(ConsoleKey.Spacebar);
        Assert.Equal(3, form.Fields.Count);
    }

    [Fact]
    public void A_field_that_depends_on_a_hidden_field_sees_no_answer()
    {
        Form form = new Form("x").Toggle("a", "A", true).Text("b", "B", x => x.StartWith("yes")).When(x => x.Yes("a")).Text("c", "C").When(x => x.Text("b") == "yes");
        Assert.Equal(3, form.Fields.Count);
        form.Press(ConsoleKey.Spacebar);
        Assert.Single(form.Fields);
    }

    [Fact]
    public void Text_between_the_fields_can_have_a_condition_too()
    {
        Form form = new Form("x").Toggle("a", "Backup").Show("It takes some minutes.").When(x => x.Yes("a"));
        Assert.DoesNotContain("minutes", form.ToText());
        Assert.Contains("minutes", form.Press(ConsoleKey.Spacebar).ToText());
    }

    [Fact]
    public void When_needs_something_before_it() => Assert.Throws<InvalidOperationException>(() => new Form("x").When(_ => true));

    [Fact]
    public void A_list_follows_another_answer()
    {
        FormAnswers? answers = null;
        UI.Test(() => answers = Address().Ask(), keys => keys.Down().Enter().See("Wien").Look(window => Assert.False(window.Contains("London"))).Down().Enter().Enter());
        Assert.Equal("Graz", answers!.Text("city"));
    }

    [Fact]
    public void A_list_keeps_what_was_chosen_when_it_is_still_there()
    {
        Form form = new Form("x").Select("kind", "Kind", ["all", "some"]).Select("item", "Item", a => a.Text("kind") == "all" ? All : Some)
            .SelectMany("many", "Many", a => a.Text("kind") == "all" ? All : Some);
        form.Press(ConsoleKey.Tab).Press(ConsoleKey.DownArrow).Press(ConsoleKey.Tab).Press(ConsoleKey.DownArrow).Press(ConsoleKey.Spacebar);
        Assert.Contains("Many   b ▼", form.Press(ConsoleKey.Tab, ConsoleModifiers.Shift).ToText());
        form.Press(ConsoleKey.Tab, ConsoleModifiers.Shift).Press(ConsoleKey.DownArrow);
        Assert.Contains("Item   b ▼", form.ToText());
        Assert.Contains("Many   b ▼", form.ToText());
    }

    [Fact]
    public void The_function_of_a_list_is_called_only_when_its_answer_changes()
    {
        int calls = 0;
        Form form = new Form("x").Select("country", "Country", ["England", "Austria"]).Text("name", "Name").Select("city", "City", a =>
        {
            calls++;
            return a.Text("country") == "Austria" ? Austria : England;
        });
        _ = form.ToText();
        form.Press(ConsoleKey.Tab).Type("many letters");
        _ = form.ToText();
        Assert.Equal(1, calls);
        form.Press(ConsoleKey.Tab, ConsoleModifiers.Shift).Press(ConsoleKey.DownArrow);
        _ = form.ToText();
        Assert.Equal(2, calls);
    }

    [Fact]
    public void The_pages_stand_above_the_fields() => Shown.Is("""
        ╭─ New project ───────────────────────────────────────╮
        │ ● Basics ────── ○ Place                             │
        │                                                     │
        │ ▸ Name                                              │
        │                                                     │
        │   Docker?   No ●○ Yes                               │
        │                                                     │
        │           [ Next ]                                  │
        ╰─────────────────────────────────────────────────────╯
          Tab next   Enter next field   Esc cancel   Shift+Tab back
        """, Project(), 80);

    [Fact]
    public void A_page_is_checked_before_the_next_one_and_there_is_a_way_back()
    {
        FormAnswers? answers = null;
        Recording log = UI.Test(() => answers = Project().Ask(), keys => keys
            .Tab().Tab().Enter().See("Please type something") // the button "Next" checks this page
            .Type("shop").Enter().Space().See("○ Docker").Enter().See("dotnet:10")
            .Press(ConsoleKey.Tab, with: ConsoleModifiers.Shift).See("shop") // back
            .Enter().Enter().Backspace(2).Type("0").Enter().See("from 1 to 65535").Backspace().Type("81").Enter()
            .See("✓ Docker").See("[ Create ]").Type("Quay 1").Enter().Enter());
        Assert.Equal(81, answers!.Number("port"));
        Assert.Equal("✓ New project  shop, Yes, dotnet:10, 81, Quay 1", log.Text);
    }

    [Fact]
    public void A_page_that_is_not_needed_is_left_out()
    {
        FormAnswers? answers = null;
        UI.Test(() => answers = Project().Ask(), keys => keys.Type("shop").Enter().Enter().See("Street").Type("Quay 1").Enter().Enter());
        Assert.Equal(["name", "docker", "street"], answers!.Names);
    }

    [Fact]
    public void A_problem_at_the_end_opens_its_page()
    {
        UI.Test(() => new Form("x").Page("One").Text("a", "First").ValidateAsyncField().Page("Two").Text("b", "Second").Ask(),
            keys => keys.Type("a").Enter().Type("x").Enter().Type("b").Enter().Enter().See("● One").See("is taken").Backspace().Enter().See("● Two").Enter().Enter());
    }

    [Fact]
    public void The_program_can_go_to_a_field_of_another_page()
    {
        Form form = Project().FocusOn("street");
        Assert.Contains("● Place", form.ToText());
        Assert.Equal("Street", form.FocusedField!.Inner.Name);
    }

    [Fact]
    public void A_pipe_gives_only_the_answers_that_are_needed()
    {
        FormAnswers? answers = null;
        PipeTests.With("shop\nno\nRiva 1\n", () => answers = Project().Ask());
        Assert.Equal(["name", "docker", "street"], answers!.Names);
        PipeTests.With("shop\nyes\nnginx\n8080\nRiva 1\nnext question\n", () =>
        {
            answers = Project().Ask();
            Assert.Equal("next question", UI.Ask("Other"));
        });
        Assert.Equal(8080, answers.Number("port"));
        PipeTests.With("Austria\nGraz\n", () => answers = Address().Ask());
        Assert.Equal("Graz", answers.Text("city"));
    }

    [Fact]
    public void Pages_work_in_a_dialog()
    {
        string? button = null;
        Form form = Project();
        UI.Test(() => button = new Dialog("Setup").Show(form).Button("Save").Button("Cancel").Ask(),
            keys => keys.Type("shop").Enter().Enter().See("Street").Type("Quay").Enter().Enter());
        Assert.Equal("Save", button);
    }

    [Theory]
    [InlineData(80)]
    [InlineData(40)]
    [InlineData(24)]
    [InlineData(12)]
    [InlineData(5)]
    public void Pages_fit_into_every_width(int width)
    {
        foreach (string line in Project().ToText(width).Split('\n')) Assert.True(CharacterWidth.Width(line) <= width, line);
    }

    [Fact]
    public void A_screen_reader_hears_the_page()
    {
        UI.Plain = true;
        try
        {
            Shown.Is("""
                New project
                Page 1 of 2: Basics
                Name: shop
                Docker? No
                """, Project().Type("shop"));
            UI.Test(() => Assert.False(Project().TryAsk(out _)), keys => keys.Type("shop").Enter().Type("y").Enter().See("Page 2 of 3: Docker").Escape());
        }
        finally
        {
            UI.Plain = false;
        }
    }

    [Fact]
    public void A_wrong_type_names_the_field_and_not_the_answer()
    {
        FormAnswers? answers = null;
        UI.Test(() => answers = new Form("x").Text("host", "Host").Password("key", "Key").Ask(), keys => keys.Type("db1").Enter().Type("secret").Enter().Enter());
        foreach (Action read in new Action[] { () => answers!.Number("host"), () => answers!.Yes("host"), () => answers!.Get<DateOnly>("host"), () => answers!.Items<string>("host") })
            Assert.Contains("\"host\"", Assert.Throws<InvalidCastException>(read).Message);
        Assert.DoesNotContain("secret", Assert.Throws<InvalidCastException>(() => answers!.Number("key")).Message);
    }
}

file static class FormExtensions
{
    /// <summary>One more field whose check is slow.</summary>
    public static Form ValidateAsyncField(this Form form) => form.Question("slow", new TextBox("Slow").Validate(_ => null).ValidateAsync(async text =>
    {
        await Task.Yield();
        return text.Length == 0 ? null : "is taken";
    }));
}
