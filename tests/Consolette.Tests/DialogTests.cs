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
}
