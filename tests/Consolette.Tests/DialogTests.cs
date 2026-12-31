using Xunit;

namespace Consolette.Tests;

public sealed class DialogTests
{
    private static Dialog Delete() => new Dialog("Delete 3 files?").Show("They cannot be restored.").Button("Delete", Tone.Error).Button("Keep");

    private static string Answer(Func<Dialog> dialog, Action<UiKeys> keys)
    {
        string answer = "";
        UI.Test(() => answer = dialog().Ask(), keys);
        return answer;
    }

    [Fact]
    public void It_is_a_box_with_buttons() => Shown.Is("""
        ╭─ Save the changes? ─────────────────╮
        │                                     │
        │  notes.md was changed.              │
        │                                     │
        │  ▐ Save ▌    Discard      Cancel    │
        ╰─────────────────────────────────────╯
          ←→ move   Enter save   Esc cancel
        """, new Dialog("Save the changes?").Show("notes.md was changed.").Button("Save").Button("Discard", Tone.Error).Button("Cancel"));

    [Fact]
    public void One_line_of_code_asks_yes_or_no()
    {
        var answers = new List<bool>();
        Recording all = UI.Test(() =>
        {
            for (int i = 0; i < 4; i++) answers.Add(UI.Dialog($"Question {i}?", "Text"));
        }, keys => keys.Enter().Right().Enter().Escape().Type("y"));
        Assert.Equal([true, false, false, true], answers);
        Assert.Equal("✓ Question 0?  Yes\n✓ Question 1?  No\n✓ Question 2?  No\n✓ Question 3?  Yes", all.Text);
    }

    [Fact]
    public void Enter_never_deletes_by_accident()
    {
        Assert.Equal("Keep", Answer(Delete, keys => keys.Enter()));
        Assert.Equal("Keep", Answer(Delete, keys => keys.Escape()));
        Assert.Equal("Delete", Answer(Delete, keys => keys.Left().Enter()));
        Assert.Equal("Delete", Answer(Delete, keys => keys.Type("d")));
        Assert.Equal("Delete", Answer(() => Delete().Default("Delete"), keys => keys.Enter()));
    }

    [Fact]
    public void Cancel_says_which_button_belongs_to_Esc()
    {
        Dialog Save() => new Dialog("Save?").Button("Save").Button("Cancel").Button("Discard", Tone.Error).Cancel("Cancel");
        Assert.Equal("Cancel", Answer(Save, keys => keys.Escape()));
        Assert.Equal("Save", Answer(Save, keys => keys.Enter()));
        Assert.Equal("Discard", Answer(Save, keys => keys.Tab(2).Enter()));
    }

    [Fact]
    public void Without_a_button_there_is_OK()
    {
        Assert.Contains("▐ OK ▌", new Dialog("Done").ToText(60));
        Assert.Equal("OK", Answer(() => new Dialog("Done"), keys => keys.Escape()));
    }

    [Fact]
    public void In_a_full_screen_it_lies_on_the_picture_and_gives_it_back()
    {
        List<string> looks = Screen.Looks(screen =>
        {
            Assert.True(UI.Dialog("Go on?", "It takes a minute."));
            screen.ReadKey();
        }, (keys, look) => keys.Look(look).Enter().Look(look).Enter());
        Assert.Equal("""
            ╭─ Below ────────────────────────────────────────╮
            │ 0123456789 0123456789 0123456789               │
            │ 0123456789 0123456789 0123456789               │
            │ 012345╭─ Go on? ───────────────────────╮       │
            │ 012345│                                │       │
            │ 012345│  It takes a minute.            │       │
            │ 012345│                                │       │
            │ 012345│               ▐ Yes ▌    No    │       │
            │ 012345╰────────────────────────────────╯       │
            │ 0123456789 0123456789 0123456789               │
            │ … 3 more rows                                  │
            ╰────────────────────────────────────────────────╯
            """, looks[0], ignoreLineEndingDifferences: true);
        Assert.DoesNotContain("Go on?", looks[1]);
        Assert.Contains("│ 0123456789 0123456789 0123456789", looks[1]);
    }

    [Fact]
    public void While_a_bar_moves_it_takes_its_place_until_the_answer()
    {
        bool ok = false;
        Recording all = UI.Test(() => UI.Progress("Copy", 2, task =>
        {
            task.Advance();
            ok = UI.Dialog("Overwrite?", "The file is there already.");
            task.Advance();
        }), keys => keys.See("The file is there").Enter(), 60);
        Assert.True(ok);
        Assert.StartsWith("✓ Overwrite?  Yes\n✓ Copy", all.Text);
        Assert.Equal(2, all.Text.Split('\n').Length);
    }

    [Fact]
    public void Two_dialogs_lie_on_each_other()
    {
        List<string> looks = Screen.Looks(screen =>
        {
            // The second question comes from a check of the first one.
            var name = new Dialog("First").Show("One").Button("Next").Button("Stop").Validate(_ => UI.Dialog("Second", "Two") ? null : "Not yet");
            Assert.Equal("Next", name.Ask());
        }, (keys, look) => keys.Look(look).Enter().Look(look).Escape().Look(look).Enter().Enter(), height: 16);
        Assert.Contains("Second", looks[1]);
        Assert.Contains("Not yet", looks[2]);
        Assert.DoesNotContain("Second", looks[2]);
    }

    [Fact]
    public void A_form_in_it_is_checked_for_the_good_button_only()
    {
        Form Fields() => new Form().Text("name", "Name", x => x.Required()).Number("port", "Port", x => x.Default(80));
        Form form = Fields();
        Dialog Server() => new Dialog("New server").Show(form).Button("Add").Button("Cancel");

        // Enter goes to the next field and then to the button. Without a name the button sends the user back.
        Assert.Equal("Add", Answer(Server, keys => keys.Tab(2).Enter().See("✗").Type("web").Enter().Enter().Enter()));
        Assert.Equal("web", form.Answer!.Text("name"));
        Assert.Equal(80, form.Answer!.Number("port"));

        form = Fields();
        Assert.Equal("Cancel", Answer(Server, keys => keys.Escape()));
        Assert.Null(form.Answer);
        form = Fields();
        Assert.Equal("Cancel", Answer(Server, keys => keys.Tab(3).Enter()));
    }

    [Fact]
    public void Letters_belong_to_the_form_and_not_to_the_buttons()
    {
        var form = new Form().Text("name", "Name");
        Assert.Equal("Add", Answer(() => new Dialog("New").Show(form).Button("Add").Button("Cancel"), keys => keys.Type("ca").Enter().Enter()));
        Assert.Equal("ca", form.Answer!.Text("name"));
    }

    [Fact]
    public void Long_content_scrolls_and_the_buttons_stay()
    {
        string text = string.Join('\n', Enumerable.Range(1, 40).Select(i => $"line {i}"));
        var looks = new List<string>();
        UI.Test(() => UI.Dialog("Read this", text), keys => keys.Look(x => looks.Add(x.Text)).Down(3).Look(x => looks.Add(x.Text)).Press(ConsoleKey.End).Look(x => looks.Add(x.Text)).Enter(), 50, 14);
        Assert.Contains("line 1 ", looks[0]);
        Assert.Contains("more", looks[0]);
        Assert.DoesNotContain("line 1 ", looks[1]);
        Assert.Contains("line 4 ", looks[1]);
        Assert.Contains("line 40", looks[2]);
        Assert.All(looks, look => Assert.Contains("▐ Yes ▌", look));
        Assert.All(looks, look => Assert.InRange(look.Split('\n').Length, 1, 14));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(4, 3)]
    [InlineData(9, 5)]
    [InlineData(16, 8)]
    [InlineData(24, 7)]
    [InlineData(200, 60)]
    public void It_works_in_every_window(int width, int height)
    {
        foreach (DialogStyle style in DialogStyles.All)
        {
            string answer = "";
            UI.Test(() => answer = Delete().Style(style).Ask(), keys => keys.Look(x => Assert.True(x.Height <= height, $"{x.Height} rows of {height}")).Left().Up().Enter(), width, height);
            Assert.Equal("Delete", answer);
            UI.Test(() => UI.FullScreen(screen =>
            {
                screen.Show(Screen.Below);
                answer = Delete().Style(style).Ask();
            }), keys => keys.Look(x => Assert.True(x.Height <= height, $"{x.Height} rows of {height}")).Enter(), width, height);
            Assert.Equal("Keep", answer);
        }
    }

    [Fact]
    public void In_a_narrow_window_the_buttons_stand_below_each_other() => Shown.Is("""
        ┏━━━━━━━━━━━━━━━━┓
        ┃                ┃
        ┃  Delete 3      ┃
        ┃  files?        ┃
        ┃                ┃
        ┃  They cannot   ┃
        ┃  be restored.  ┃
        ┃                ┃
        ┃    Delete      ┃
        ┃  ❯ Keep        ┃
        ┗━━━━━━━━━━━━━━━━┛
        """, new Dialog("Delete 3 files?").Show("They cannot be restored.").Button("Delete", Tone.Error).Button("Keep").ShowKeys(false).Style(DialogStyles.Danger with { Sign = "!" }), 18);

    [Fact]
    public void A_pipe_gets_a_normal_question()
    {
        string log = PipeTests.With("keep\nD\nyes\n\n", () =>
        {
            Assert.Equal("Keep", Delete().Ask());
            Assert.Equal("Delete", Delete().Ask());
            Assert.True(UI.Dialog("Go on?", "Text"));
            Assert.Equal("Keep", Delete().Default("Keep").Ask());
        });
        Assert.DoesNotContain("╭", log);
        Assert.Contains("✓ Delete 3 files?  Keep\n", log);
        Assert.Contains("✓ Go on?  Yes\n", log);
    }

    [Fact]
    public void A_pipe_answers_the_form_and_then_the_dialog()
    {
        var form = new Form().Text("name", "Name").Number("port", "Port");
        string log = PipeTests.With("web\n80\nadd\n", () => Assert.Equal("Add", new Dialog("New server").Show(form).Button("Add").Button("Cancel").Ask()));
        Assert.Equal("web", form.Answer!.Text("name"));
        Assert.Equal(80, form.Answer!.Number("port"));
        Assert.Contains("New server", log);
    }

    [Fact]
    public void A_slow_check_of_the_form_keeps_the_dialog_open()
    {
        var form = new Form().Question("user", new TextBox("User").ValidateAsync(async name =>
        {
            await Task.Delay(20);
            return name == "ann" ? "This name is taken" : null;
        }));
        Assert.Equal("Add", Answer(() => new Dialog("New").Show(form).Button("Add").Button("Cancel"), keys => keys
            .Type("ann").Enter().Enter().See("This name is taken").Type("2").Enter().Enter()));
        Assert.Equal("ann2", form.Answer!.Text("user"));
    }

    [Fact]
    public void A_dialog_can_be_used_again()
    {
        var form = new Form().Text("name", "Name");
        Dialog dialog = new Dialog("New").Show(form).Button("Add").Button("Cancel");
        Assert.Equal("Add", Answer(() => dialog, keys => keys.Type("one").Enter().Enter()));
        Assert.Equal("one", form.Answer!.Text("name"));
        Assert.Equal("Add", Answer(() => dialog, keys => keys.Type("two").Enter().Enter()));
        Assert.Equal("two", form.Answer!.Text("name"));
        Assert.Equal("Cancel", Answer(() => dialog, keys => keys.Escape()));
        Assert.Null(form.Answer);
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<DialogStyle>(typeof(DialogStyles), style => Delete().Style(style));

    [Fact]
    public void Wrong_values_say_what_is_wrong()
    {
        Assert.Throws<ArgumentException>(() => new Dialog("a").Button(" "));
        Assert.Throws<ArgumentException>(() => new Dialog("a").Show(new Form().Text("a", "A")).Show(new Form().Text("b", "B")));
        Assert.Throws<ArgumentNullException>(() => new Dialog("a").Style(null!));
    }

    private static Dialog Branches(int count, DialogStyle? style = null)
    {
        Dialog dialog = new Dialog("Which branch?").Style(style ?? DialogStyles.Window);
        for (int i = 1; i <= count; i++) dialog.Button($"{i:00} branch");
        return dialog;
    }

    [Theory]
    [InlineData(10, 3)]
    [InlineData(16, 6)]
    [InlineData(40, 10)]
    [InlineData(60, 16)]
    [InlineData(6, 1)]
    public void The_button_of_Enter_is_always_on_the_screen(int width, int height)
    {
        foreach (DialogStyle style in DialogStyles.All)
        {
            foreach (int down in new[] { 0, 1, 9, 19 })
            {
                string name = $"{down + 1:00} branch", answer = "", seen = "";
                UI.Test(() => UI.FullScreen(_ => answer = Branches(20, style).Ask()), keys => keys.Down(down).Look(x => seen = x.Text).Enter(), width, height);
                Assert.Equal(name, answer);
                Assert.Contains(name[..2], seen);
            }
        }
    }

    [Fact]
    public void Many_buttons_scroll_and_the_question_stays()
    {
        var looks = new List<string>();
        void Look(Recording window) => looks.Add(window.Text);
        UI.Test(() => Branches(12, DialogStyles.Choices).Ask(), keys => keys.Look(Look).Down(6).Look(Look).Press(ConsoleKey.RightArrow, 5).Look(Look).Enter(), 40, 10);
        Assert.All(looks, look => Assert.Contains("Which branch?", look));
        Assert.All(looks, look => Assert.InRange(look.Split('\n').Length, 1, 10));
        Assert.Contains("❯ 01 branch", looks[0]);
        Assert.DoesNotContain("12 branch", looks[0]);
        Assert.Contains("❯ 07 branch", looks[1]);
        Assert.Contains("❯ 12 branch", looks[2]);
        Assert.DoesNotContain("01 branch", looks[2]);
    }

    [Fact]
    public void A_long_text_and_many_buttons_share_a_low_window()
    {
        var looks = new List<string>();
        void Look(Recording window) => looks.Add(window.Text);
        string text = string.Join('\n', Enumerable.Range(1, 20).Select(i => $"line {i}"));
        UI.Test(() => Assert.Equal("03 branch", Branches(12).Show(text).Ask()), keys => keys.Look(Look).Down(2).Look(Look).Press(ConsoleKey.RightArrow, 2).Look(Look).Enter(), 40, 14);
        Assert.Contains("│  line 1  ", looks[0]);
        Assert.Contains("↓ 16 more", looks[0]);
        Assert.Contains("❯ 01 branch", looks[0]);
        Assert.DoesNotContain("│  line 2  ", looks[1]);
        Assert.Contains("│  line 3  ", looks[1]);
        Assert.Contains("❯ 03 branch", looks[2]);
        Assert.Contains("│  line 3  ", looks[2]);
    }

    [Fact]
    public void In_a_low_window_the_beginning_of_the_question_stays()
    {
        string seen = "";
        UI.Test(() => new Dialog("Save the changes?").Show("notes.md was changed.").Button("Save").Button("Discard").Button("Compare").Button("Cancel").Ask(),
            keys => keys.Look(x => seen = x.Text).Enter(), 10, 3);
        Assert.StartsWith("Save the", seen);
        Assert.Contains("❯ Save", seen);
    }

    [Fact]
    public void A_form_with_many_buttons_shows_the_field_with_the_cursor()
    {
        UI.Test(() =>
        {
            Dialog dialog = Branches(12).Show(new Form().Text("name", "Name").Text("user", "User").Text("mail", "Mail"));
            Assert.Equal("02 branch", dialog.Ask());
        }, keys => keys.See("Name").Type("a").Enter().Type("b").Enter().See("Mail").Type("c").Enter().See("❯ 01 branch").Down().See("❯ 02 branch").Enter(), 40, 10);
    }

    // ---------- a question in it works as if it was asked alone ----------

    [Fact]
    public void The_keys_that_a_program_has_added_to_a_list_work_in_it()
    {
        Select<string> towns = new Select<string>("Town").Items("Leeds", "London", "York").On("Ctrl+D", "delete", (list, town) => list.Remove(town));
        Assert.Equal("Save", Answer(() => new Dialog("Move").Show(towns).Button("Save").Button("Cancel"),
            keys => keys.See("Leeds").Press(ConsoleKey.D, with: ConsoleModifiers.Control).Look(window => Assert.DoesNotContain("Leeds", window.Text)).See("London").Enter().Enter()));
        Assert.Equal("London", towns.Answer);
    }

    [Fact]
    public void Enter_begins_a_new_line_in_a_text_in_it()
    {
        var note = new TextArea("Note");
        Assert.Equal("Save", Answer(() => new Dialog("New note").Show(note).Button("Save").Button("Cancel"), keys => keys.Type("one").Enter().Type("two").Tab().Enter()));
        Assert.Equal("one\ntwo", note.Answer);
    }

    [Fact]
    public void The_editor_of_the_user_opens_for_a_text_in_it()
    {
        TextArea note = new TextArea("Note").EditIn("no-such-editor-here");
        Answer(() => new Dialog("New note").Show(note).Button("Save").Button("Cancel"),
            keys => keys.Type("one").Press(ConsoleKey.O, with: ConsoleModifiers.Control).See("no-such-editor-here").Escape());
    }

    [Fact]
    public void A_search_in_it_goes_on_beside_the_keys()
    {
        SearchBox<string> search = new SearchBox<string>("Town").Source(async (text, stop) =>
        {
            await Task.Delay(20, stop);
            return new[] { "Leeds", "London", "York" }.Where(town => town.Contains(text, StringComparison.OrdinalIgnoreCase));
        });
        Assert.Equal("Save", Answer(() => new Dialog("Move").Show(search).Button("Save").Button("Cancel"), keys => keys.Type("lon").Enter().Enter()));
        Assert.Equal("London", search.Answer);
    }

    [Fact]
    public void Enter_opens_a_folder_in_it()
    {
        FilePicker picker = new FilePicker("Which?").From([new FileItem("photos/2026/beach.jpg", 3_100_000), new FileItem("photos/cat.png", 840_000)]);
        Assert.Equal("Open", Answer(() => new Dialog("Open a picture").Show(picker).Button("Open").Button("Cancel"), keys => keys.See("2026/").Enter().See("beach.jpg").Enter().Enter()));
        Assert.Equal("photos/2026/beach.jpg", picker.Answer);
    }

    [Fact]
    public void Folded_branches_open_in_it()
    {
        Select<string> places = new Select<string>("Place").Items("Kent").Children(place => place == "Kent" ? ["Dover", "Deal"] : []).OnlyLeaves().Folded();
        Assert.Equal("Save", Answer(() => new Dialog("Move").Show(places).Button("Save").Button("Cancel"), keys => keys.See("Kent").Right().See("Dover").Down().Enter().Enter()));
        Assert.Equal("Dover", places.Answer);
    }

    [Fact]
    public void One_button_takes_the_answers_and_Esc_cancels()
    {
        TextBox name = new TextBox("Name").Required();
        Dialog Rename() => new Dialog("Rename").Show(name).Button("Save");
        Assert.Equal("Save", Answer(Rename, keys => keys.See("Esc cancel").Enter().See("✗").Type("web").Enter().See("Enter save   Esc cancel").Enter()));
        Assert.Equal("web", name.Answer);
        Assert.Throws<OperationCanceledException>(() => Answer(Rename, keys => keys.Escape()));
        Assert.Null(name.Answer);

        // Without a form there is nothing to lose, so Esc presses the only button. A button that says that it is the way out stays one.
        Assert.Equal("OK", Answer(() => new Dialog("Saved"), keys => keys.Escape()));
        Assert.Equal("Close", Answer(() => new Dialog("Rename").Show(new TextBox("Name").Required()).Button("Close").Cancel("Close"), keys => keys.Escape()));
        Assert.Equal("Delete", Answer(() => new Dialog("Delete").Show(new TextBox("Why")).Button("Delete", Tone.Error), keys => keys.Enter().Enter()));
    }

    [Fact]
    public void A_form_can_be_asked_in_the_next_dialog_too()
    {
        Form form = new Form().Text("name", "Name").Confirm("mail", "Mail?");
        var answers = new List<string>();
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Show(() => UI.Line("page"));
            for (int i = 0; i < 2; i++) answers.Add(new Dialog("Person").Show(form).Button("Save").Button("Cancel").Ask() + " " + form.Answer!.Text("name") + " " + form.Answer.Yes("mail"));
        }), keys => keys.Type("Ann").Click("Save").See("Ann").Type("e").Click("Yes").Click("Save"));
        Assert.Equal(["Save Ann False", "Save Anne True"], answers);
    }

    [Fact]
    public void A_dialog_that_stays_in_a_window_takes_one_answer_after_the_other()
    {
        var name = new TextBox("Name");
        var answers = new List<string>();
        Dialog dialog = new Dialog("Person").Show(name).Button("Save").Button("Leave");
        dialog.OnAnswer(button => answers.Add($"{button} {name.Text}"));
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Run(() => dialog, (ScreenKeys own) => own.On("F12", "leave", own.Close));
        }), keys => keys.Type("Ann").Click("Save").Click("Ann").Press(ConsoleKey.End).Type("e").Click("Save").Press(ConsoleKey.F12));
        Assert.Equal(["Save Ann", "Save Anne"], answers);
    }
}
