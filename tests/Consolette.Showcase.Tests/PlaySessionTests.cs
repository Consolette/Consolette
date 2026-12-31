using System.Text.Json;
using Consolette.Playground;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>What a web page uses: only texts go in and come out.</summary>
public class PlaySessionTests
{
    private static PlaySession Typed(string component, params string[] keys)
    {
        PlaySession play = Playbook.Open(component);
        foreach (string key in keys) play.Press(key);
        return play;
    }

    [Fact]
    public void A_question_takes_keys_and_gives_its_answer()
    {
        PlaySession play = Typed("Select", "ArrowDown", "ArrowDown");
        Assert.True(play.TakesKeys);
        Assert.False(play.IsDone);
        Assert.Null(play.Answer);
        Assert.Contains("❯ Durham", play.ToText());

        play.Press("Enter");
        Assert.True(play.IsDone);
        Assert.Equal("\"Durham\"", play.Answer);
        Assert.False(play.Press("ArrowDown")); // nobody asks any more

        play.Restart();
        Assert.False(play.IsDone);
        Assert.Contains("❯ London", play.ToText());
    }

    [Theory]
    [InlineData("TextBox", "a b Enter", "\"ab\"")]
    [InlineData("NumberBox", "4 2 Enter", "42")]
    [InlineData("Confirm", "y", "true")]
    [InlineData("Toggle", "Space Enter", "true")]
    [InlineData("MultiSelect", "Space ArrowDown Space Enter", "[\"Tests\", \"Docker\"]")]
    [InlineData("SearchBox", "g r a Enter", "\"Graz\"")]
    [InlineData("DatePicker", "ArrowRight Enter", "2027-01-12")]
    [InlineData("TimePicker", "ArrowUp Enter", "11:15:00")]
    [InlineData("Slider", "ArrowRight Enter", "61")]
    [InlineData("Rating", "4 Enter", "4")]
    [InlineData("FilePicker", "ArrowDown Enter", "\"photos/cat.png\"")]
    [InlineData("DataGrid", "ArrowDown Enter", "new(\"api-2\", \"London\", 93.1)")]
    [InlineData("Dialog", "ArrowRight Enter", "\"Discard\"")]
    [InlineData("Form", "A n n Tab 3 0 Tab Tab Enter", "name: \"Ann\", age: 30, role: \"Developer\"")]
    public void Every_kind_of_answer_reads_like_code(string component, string keys, string answer)
    {
        PlaySession play = Typed(component, keys.Split(' '));
        Assert.Equal(answer, play.Answer);
    }

    [Fact]
    public void A_dashboard_moves_and_takes_keys_at_the_same_time()
    {
        PlaySession play = Playbook.Open("monitor");
        Assert.True(play is { TakesKeys: true, Moves: true, IsDone: false, Knobs.Count: 0, Code: "", Problem: null });
        string Now() => play.ToText(100, 34);
        string first = Now();
        Assert.Equal(34, play.Html(100, 34).Split('\n').Length);
        Assert.False(play.Pass(0.4)); // the page draws only when there is something new
        Assert.False(play.Pass(0.4));
        Assert.Equal(first, Now());
        Assert.True(play.Pass(0.4));
        Assert.NotEqual(first, Now());

        // Somebody was in another tab for an hour. It goes on with the next moment.
        PlaySession other = Playbook.Open("monitor");
        Assert.Equal(first, other.ToText(100, 34));
        Assert.True(other.Pass(3600));
        Assert.Equal(Now(), other.ToText(100, 34));

        play.Press("ArrowDown");
        Assert.Contains("❯ database", Now());
        play.Press("p");
        Assert.Contains("● paused", Now());
    }

    [Fact]
    public void The_list_of_components_has_no_dashboards()
    {
        foreach (string name in new[] { "monitor", "commits", "traffic", "uptime" })
        {
            Assert.NotEmpty(Playbook.Open(name).ToText(80, 30));
            Assert.DoesNotContain(name, Playbook.Components);
        }

        Assert.Throws<ArgumentException>(() => Playbook.Open("nothing"));
    }

    /// <summary>A page asks thirty times in a second, and draws only when it hears "yes".</summary>
    [Fact]
    public void Time_that_passes_says_when_there_is_another_picture()
    {
        foreach (string component in Playbook.Components.Where(component => Playbook.Open(component).Moves))
        {
            PlaySession play = Playbook.Open(component);
            string before = play.Html(60, 20);
            int news = 0;
            for (int i = 0; i < 60; i++)
            {
                bool isNew = play.Pass(1 / 30.0);
                string now = play.Html(60, 20);
                if (!isNew) Assert.True(before == now, $"{component} has changed and did not say it");
                if (isNew) news++;
                before = now;
            }

            Assert.True(news > 0, $"{component} moves and never says it");
        }

        Assert.False(Playbook.Open("Table").Pass(10));
    }

    [Fact]
    public void Esc_leaves_a_question_without_an_answer()
    {
        PlaySession play = Typed("TextBox", "a", "Escape");
        Assert.True(play.IsDone);
        Assert.True(play.IsCancelled);
        Assert.Null(play.Answer);
    }

    /// <summary>A browser does not know what is marked in the program, so the page asks for it and puts it into the clipboard.</summary>
    [Theory]
    [InlineData("TextBox", "L e e d s Space b y Shift+ArrowLeft Shift+ArrowLeft Shift+ArrowLeft", " by")]
    [InlineData("TextBox", "L e e d s Ctrl+a Ctrl+a", "Leeds")]
    [InlineData("TextArea", "a Enter b Shift+ArrowLeft Shift+ArrowLeft", "\nb")]
    [InlineData("Form", "A n n Shift+Home", "Ann")]
    public void What_is_marked_can_be_copied(string component, string keys, string marked)
    {
        PlaySession play = Typed(component, keys.Split(' '));
        Assert.Contains("Ctrl+C copy", play.ToText());
        Assert.Equal(marked, play.Copy());
        Assert.DoesNotContain("Ctrl+C copy", play.ToText()); // the mark is gone
        Assert.DoesNotContain("clipboard", play.ToText());
        Assert.Null(play.Copy()); // so the next one copies nothing, and it does not end the question
        Assert.False(play.IsDone);
    }

    /// <summary>"Ctrl+D" is the usual way to write it. It means no Shift, as in every menu.</summary>
    [Theory]
    [InlineData("Ctrl+D", ConsoleModifiers.Control, '\u0004')]
    [InlineData("Ctrl+d", ConsoleModifiers.Control, '\u0004')]
    [InlineData("Ctrl+Shift+D", ConsoleModifiers.Control | ConsoleModifiers.Shift, '\u0004')]
    [InlineData("Alt+D", ConsoleModifiers.Alt, 'd')]
    [InlineData("Alt+Shift+d", ConsoleModifiers.Alt | ConsoleModifiers.Shift, 'D')]
    [InlineData("D", ConsoleModifiers.Shift, 'D')]
    [InlineData("d", ConsoleModifiers.None, 'd')]
    public void The_name_of_a_key_says_which_keys_are_held(string name, ConsoleModifiers with, char typed)
    {
        ConsoleKeyInfo key = KeyNames.Parse(name);
        Assert.Equal((ConsoleKey.D, with, typed), (key.Key, key.Modifiers, key.KeyChar));
    }

    [Fact]
    public void What_was_copied_can_be_put_in()
    {
        PlaySession play = Typed("TextArea", "Enter", "a", "Enter", "b", "Shift+ArrowLeft", "Shift+ArrowLeft", "Shift+ArrowLeft");
        Assert.Equal("a\nb", play.Copy());
        foreach (string key in new[] { "ArrowDown", "End", "Ctrl+v", "Ctrl+d" }) play.Press(key);
        Assert.EndsWith("\\na\\nba\\nb\"", play.Answer);
    }

    [Fact]
    public void What_is_marked_can_be_cut()
    {
        PlaySession play = Typed("TextBox", "L", "e", "e", "d", "s", "1", "2", "Shift+ArrowLeft", "Shift+ArrowLeft");
        Assert.Equal("12", play.Copy(cuts: true));
        play.Press("Enter");
        Assert.Equal("\"Leeds\"", play.Answer);
        Assert.Null(play.Copy()); // nobody asks any more
    }

    [Theory]
    [InlineData("TextBox", "a b")]
    [InlineData("TextBox", "a b ArrowLeft")]
    [InlineData("PasswordBox", "a b Shift+ArrowLeft")] // a secret stays in its field
    [InlineData("Select", "ArrowDown")]
    [InlineData("Confirm", "")]
    [InlineData("Rule", "")]
    [InlineData("Progress", "")]
    [InlineData("monitor", "ArrowDown")]
    public void Without_a_mark_nothing_is_copied_and_nothing_happens(string component, string keys)
    {
        PlaySession play = Typed(component, keys.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        string before = play.ToText();
        Assert.Null(play.Copy());
        Assert.Null(play.Copy(cuts: true));
        Assert.False(play.IsCancelled);
        Assert.Equal(before, play.ToText());
    }

    [Fact]
    public void A_program_goes_on_with_every_key()
    {
        PlaySession play = Typed("Guide", "s", "h", "o", "p", "Enter");
        Assert.Contains("◆ Kind", play.ToText());
        play.Press("ArrowDown");
        play.Press("Enter");
        Assert.True(play.IsDone);
        Assert.Contains("The Console project shop is ready", play.ToText());

        play = Typed("Palette", "s", "a", "v", "Enter");
        Assert.Contains("Saved", play.ToText());

        play = Typed("Pager", "PageDown");
        Assert.DoesNotContain("09:01", play.ToText());
        play.Press("q");
        Assert.True(play.IsDone);
    }

    [Fact]
    public void No_key_starts_another_program()
    {
        string? before = Environment.GetEnvironmentVariable("VISUAL");
        Environment.SetEnvironmentVariable("VISUAL", "an-editor-that-is-not-there");
        try
        {
            PlaySession play = Typed("TextArea", "Ctrl+O", "F4", "a");
            Assert.DoesNotContain("editor", play.ToText());
            Assert.DoesNotContain("EditIn", play.Code);
        }
        finally
        {
            Environment.SetEnvironmentVariable("VISUAL", before);
        }
    }

    [Fact]
    public void A_mistake_in_a_command_line_is_in_the_picture()
    {
        PlaySession play = Playbook.Open("App");
        Assert.Contains("3 x pear", play.ToText());
        play.Set("Command line", "add pear -n 900");
        Assert.Contains("✗", play.ToText());
        Assert.Contains("Help: shop add --help", play.ToText());
        Assert.EndsWith(".Run([\"add\", \"pear\", \"-n\", \"900\"]);", play.Code);
    }

    [Fact]
    public void Tabs_and_sections_react_to_keys()
    {
        PlaySession play = Typed("TabBar", "ArrowRight");
        Assert.Contains("CPU", play.ToText());
        Assert.False(play.IsDone);
        Assert.Contains("Nothing for the first month.", Typed("Section", "ArrowDown", "Enter").ToText());
    }

    [Fact]
    public void What_moves_goes_on_with_the_time_and_starts_again()
    {
        PlaySession play = Playbook.Open("Progress");
        Assert.True(play.Moves);
        Assert.False(play.TakesKeys);
        string first = play.ToText();
        play.Pass(1.2);
        Assert.NotEqual(first, play.ToText());
        Assert.DoesNotContain("100%", play.ToText());
        Assert.False(play.IsDone);

        play.Pass(100);
        Assert.Contains("video.mp4", play.ToText());
        Assert.True(play.IsDone);

        play.Restart();
        Assert.Equal(first, play.ToText());
        Assert.False(play.IsDone);
    }

    [Theory]
    [InlineData("Progress")]
    [InlineData("Spinner")]
    [InlineData("TaskList")]
    public void What_moves_never_changes_its_height(string component)
    {
        PlaySession play = Playbook.Open(component);
        int height = play.Picture(60).Measure(60).Height;
        for (int i = 0; i < 60; i++)
        {
            play.Pass(0.1);
            Assert.Equal(height, play.Picture(60).Measure(60).Height);
        }
    }

    [Fact]
    public void Knobs_are_plain_data()
    {
        PlaySession play = Playbook.Open("Gauge");
        play.Set("Value", "900");
        using JsonDocument json = JsonDocument.Parse(play.KnobsJson());
        JsonElement style = json.RootElement[0], value = json.RootElement[2];
        Assert.Equal("Style", style.GetProperty("name").GetString());
        Assert.Equal("choice", style.GetProperty("kind").GetString());
        Assert.Contains("Segments", style.GetProperty("choices").EnumerateArray().Select(choice => choice.GetString()));
        Assert.Equal("200", value.GetProperty("value").GetString()); // the nearest number in the limits
        Assert.Equal("72", value.GetProperty("start").GetString());
        Assert.Equal(200, value.GetProperty("largest").GetInt32());

        play.Reset();
        Assert.Equal("72", play["Value"]);
    }

    [Fact]
    public void Wrong_names_and_values_say_what_is_right()
    {
        PlaySession play = Playbook.Open("table");
        Assert.Contains("There are: Style, Data", Assert.Throws<ArgumentException>(() => play.Set("Color", "red")).Message);
        Assert.Contains("Airy, Rounded", Assert.Throws<ArgumentException>(() => play.Set("Style", "red")).Message);
        Assert.Contains("on or off", Assert.Throws<ArgumentException>(() => play.Set("Sorted", "red")).Message);
        Assert.Contains("from 1 to 6", Assert.Throws<ArgumentException>(() => play.Set("Rows", "red")).Message);
        Assert.Throws<ArgumentException>(() => Playbook.Open("Rainbow"));
        Assert.Throws<ArgumentException>(() => play.Press("Hyper+X"));
    }

    [Fact]
    public void A_text_that_does_not_fit_is_said_and_does_not_break_the_page()
    {
        PlaySession play = Playbook.Open("QrCode");
        play.Set("Repairs", "Highest");
        play.Set("Text", new string('š', 400));
        if (play.ToText(200) is var shown && play.Problem is not null) Assert.Contains(play.Problem.Split(' ')[0], shown);
        play.Set("Text", "short");
        Assert.NotEmpty(play.Html());
        Assert.Null(play.Problem);
    }

    [Fact]
    public void The_theme_belongs_to_the_session()
    {
        PlaySession play = Playbook.Open("Callout"), other = Playbook.Open("Callout");
        UiTheme before = UI.Theme;
        play.Theme = "Nord";
        Assert.NotEqual(other.Html(60), play.Html(60));
        Assert.NotEqual(other.CodeHtml(60), play.CodeHtml(60));
        Assert.Same(before, UI.Theme);
    }

    [Fact]
    public void Numbers_go_up_and_down_and_back_to_auto()
    {
        PlaySession play = Playbook.Open("Table");
        play.Move("Rows", 1);
        Assert.Equal("1", play["Rows"]);
        play.Move("Rows", 3);
        Assert.Equal("4", play["Rows"]);
        play.Move("Rows", -4);
        Assert.Equal("auto", play["Rows"]);
        play.Move("Rows", -1);
        Assert.Equal("auto", play["Rows"]);
        play.Move("Style", -1); // a choice goes around
        Assert.Equal(play.Knobs[0].Choices[^1], play["Style"]);
    }
}
