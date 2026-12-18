using System.Globalization;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>
/// Everything that a program can add to the library, made the way a user makes it: this project sees only the public types.
/// </summary>
public sealed class OwnExtensionTests
{
    private static void Is(string expected, UiComponent component, int width = 60) =>
        Assert.Equal(expected.ReplaceLineEndings("\n"), component.ToText(width).ReplaceLineEndings("\n").TrimEnd('\n'));

    // ------------------------------------------------------------------ a component made of others

    private sealed class ServerCard(string name, double cpu) : UiPart
    {
        protected override UiComponent Build() => Width < 20
            ? UI.Line(name).Accent($" {cpu}%")
            : new Pane(UI.Line("CPU ").Accent($"{cpu}%")).Title(name);
    }

    private sealed class Clock : UiPart
    {
        public int Time { get; set; }

        protected override UiComponent Build() => UI.Line($"{Time} o'clock").Muted(ThemeManager.Current.Name);
    }

    private sealed class Nothing : UiPart
    {
        protected override UiComponent Build() => null!;
    }

    private sealed class Endless : UiPart
    {
        protected override UiComponent Build() => new Pane(new Endless());
    }

    [Fact]
    public void A_part_stands_everywhere_and_knows_its_width()
    {
        Is("""
            ╭─ api-1 ─╮
            │ CPU 72% │
            ╰─────────╯
            """, new ServerCard("api-1", 72));
        Is("api-1 72%", new ServerCard("api-1", 72), 19);
        Is("""
            ╭─ London ────╮
            │ api-1 72%   │
            │ Name  db    │
            │ Load  db 3% │
            ╰─────────────╯
            """, new Pane(new ServerCard("api-1", 72), new Table("Name", "Load").Row("db", new ServerCard("db", 3)).Style(TableStyles.Square)).Title("London"), 20);
        Assert.Contains("db 3%", new Tree("Servers").Leaf(new ServerCard("db", 3)).ToText(18));
        Assert.Contains("api-1", new ServerCard("api-1", 72).ToHtml());
    }

    [Fact]
    public void A_part_shows_the_values_and_the_theme_of_now()
    {
        var clock = new Clock();
        using (ThemeManager.Use(UiThemes.Nord)) Is("0 o'clockNord", clock);
        clock.Time = 7;
        using (ThemeManager.Use(UiThemes.Paper)) Is("7 o'clockPaper", clock);
    }

    [Fact]
    public void A_mistake_in_a_part_says_which_one_it_is()
    {
        Assert.Contains("Nothing", Assert.Throws<InvalidOperationException>(() => new Nothing().ToText()).Message);
        Assert.ThrowsAny<Exception>(() => new Endless().ToText()); // and not the end of the program
    }

    // ------------------------------------------------------------------ a component that draws itself

    private sealed class Drawing(Action<Pen> draw, string words = "") : UiDrawing
    {
        protected override void Draw(Pen pen) => draw(pen);

        protected override string Words => words;
    }

    [Fact]
    public void Lines_and_boxes_that_meet_get_the_right_corners() => Is("""
        ╭───────┬───────╮
        │ a     │ b     │
        ┢━━━━━━━┷━━━━━━━┪
        ┃               ┃
        ┗━━━━━━━━━━━━━━━┛
        """, new Drawing(pen => pen.Box(0, 0, 9, 3).Box(8, 0, 9, 3).Box(0, 2, 17, 3, Tone.Accent, PaneStyles.Heavy).Text(2, 1, "a").Text(10, 1, "b")));

    [Fact]
    public void The_size_is_what_was_drawn()
    {
        var drawing = new Drawing(pen => pen.Text(3, 2, "end"));
        Assert.Equal((6, 3), drawing.Measure(60));
        Assert.Equal(0, new Drawing(_ => { }).Measure(60).Height);
        Is("""
            ╭────────╮
            │        │
            │        │
            │    end │
            ╰────────╯
            """, new Pane(drawing));
    }

    [Fact]
    public void Nothing_is_drawn_outside_and_no_half_character_stays()
    {
        Is(" x語  語", new Drawing(pen => pen.Text(0, 0, "語語語語").Text(1, 0, "x").Text(4, 0, " ")));
        Is("b", new Drawing(pen => pen.Text(-1, 0, "ab").Text(0, -1, "no").Text(500, 0, "no")));
        Is("a語…", new Drawing(pen => pen.Text(0, 0, "a語語語")), 5);
        Is("ab\ncd", new Drawing(pen => pen.Text(0, 0, "ab\ncd")));
        var wild = new Drawing(pen => pen.Box(-3, -3, 9999, 9999).Fill(-5, -5, 20, 9).Across(-9, 1, int.MaxValue).Down(1, -9, 30).Paint(-1, -1, 9, 9, Tone.Error)
            .Box(2, 2, 0, -1).Part(-4, -4, -4).Text(0, 0, "x"));
        for (int width = 1; width < 30; width++) Assert.InRange(wild.Measure(width).Width, 0, width);
    }

    [Fact]
    public void A_part_of_the_pen_ends_at_its_own_edge() => Is("""
        ╭──────┬──────╮
        │ long…│ long…│
        ╰──────┴──────╯
        """, new Drawing(pen =>
        {
            pen.Box(0, 0, 8, 3).Box(7, 0, 8, 3);
            pen.Part(1, 1, 6).Text(1, 0, "long text");
            pen.Part(8, 1, 6).Text(1, 0, "long text");
        }));

    [Fact]
    public void Components_areas_and_colors_stand_in_a_drawing()
    {
        var drawing = new Drawing(pen => pen.Fill(0, 0, 4, 1, '■', Tone.Success).Paint(0, 1, 6, 1, "#008080").Text(0, 1, "a", UiColor.White).Show(8, 0, new Badge("ok", "yes"), 20));
        Assert.StartsWith("■■■■", drawing.ToText(40));
        Assert.Contains("yes", drawing.ToText(40));
        string ansi = drawing.ToAnsi(40, ColorMode.TrueColor);
        Assert.Contains("48;2;0;128;128", ansi);
        using (ThemeManager.Use(UiThemes.Paper)) Assert.NotEqual(ansi, drawing.ToAnsi(40, ColorMode.TrueColor));
        Assert.Throws<ArgumentException>(() => new Drawing(pen => pen.Fill(0, 0, 4, 1, '語')).ToText());
    }

    [Fact]
    public void A_drawing_has_a_form_for_ascii_and_one_in_words()
    {
        var drawing = new Drawing(pen => pen.Box(0, 0, 8, 3).Text(2, 1, "Load"), "Load: high");
        using (ThemeManager.Use(UiThemes.Aurora.WithAsciiGlyphs())) Is("+------+\n| Load |\n+------+", drawing);
        UI.Plain = true;
        try
        {
            Is("Load: high", drawing);
            Is("Load", new Drawing(pen => pen.Box(0, 0, 8, 3).Text(2, 1, "Load")));
        }
        finally
        {
            UI.Plain = false;
        }
    }

    // ------------------------------------------------------------------ a question

    private sealed class PinBox() : CustomPrompt<string>("PIN")
    {
        private string _typed = "";

        protected override bool Key(ConsoleKeyInfo key)
        {
            if (key.Key == ConsoleKey.Backspace && _typed != "") _typed = _typed[..^1];
            else if (char.IsAsciiDigit(key.KeyChar) && _typed.Length < 4) _typed += key.KeyChar;
            else return false;
            return true;
        }

        protected override UiComponent Draw() => new string('●', _typed.Length) + new string('○', 4 - _typed.Length);

        protected override string? Check(out string pin) => (pin = _typed).Length == 4 ? null : "Please type 4 digits";

        protected override StyledLine Show(string pin) => "••••";

        protected override string Words => "Type 4 digits.";
    }

    private sealed class Volume() : CustomPrompt<int>("Volume")
    {
        private int _value;

        protected override void Start(int value) => _value = value;

        protected override bool Key(ConsoleKeyInfo key)
        {
            if (key.KeyChar == 'm')
            {
                _value = 1;
                AnswerNow();
                return true;
            }

            int step = key.Key switch { ConsoleKey.LeftArrow => -1, ConsoleKey.RightArrow => 1, _ => 0 };
            _value = Math.Clamp(_value + step, 0, 10);
            return step != 0;
        }

        protected override UiComponent Draw() => new string('▮', _value) + new string('▯', 10 - _value);

        protected override string? Check(out int answer) => (answer = _value) > 0 ? null : "Please choose more than nothing";
    }

    /// <summary>Takes every key and shows several rows.</summary>
    private sealed class Letters() : CustomPrompt<int>("Letters")
    {
        private int _count;

        protected override bool Key(ConsoleKeyInfo key) => ++_count > 0;

        protected override UiComponent Draw() => new Pane($"{_count}{(IsFocused ? "|" : "")}");

        protected override string? Check(out int answer)
        {
            answer = _count;
            return null;
        }
    }

    [Fact]
    public void A_question_looks_like_the_ones_of_the_library()
    {
        Is("""
            ? PIN  ○○○○
              On the card
              Enter take
            """, new PinBox().Help("On the card"));
        Is("""
            ? Letters
              ╭────╮
              │ 0| │
              ╰────╯
              Enter take
            """, new Letters());
        foreach (PromptStyle style in PromptStyles.All)
        {
            foreach (int width in new[] { 60, 20, 5, 1 }) Assert.InRange(new Letters().Style(style).Measure(width).Width, 1, width);
            Assert.Contains(style == PromptStyles.Ascii ? "oooo" : "○○○○", new PinBox().Style(style).ToText(60));
        }
    }

    [Fact]
    public void Wrong_answers_are_refused_and_the_answer_stays()
    {
        string pin = "";
        Recording shown = UI.Test(
            () => pin = new PinBox().Validate(p => p != "1234", "Too easy").Ask(),
            keys => keys.Type("12x").Enter().See("Please type 4 digits").Type("34").Enter().See("Too easy").Press(ConsoleKey.Backspace, 4).Type("7306").Enter());
        Assert.Equal("7306", pin);
        Assert.Contains("PIN  ••••", shown.Text);
        Assert.DoesNotContain("7306", shown.Text);
    }

    [Fact]
    public void Default_cancel_time_limit_and_async_come_from_the_library()
    {
        int volume = 0;
        UI.Test(() => volume = new Volume().Default(4).Ask(), keys => keys.Enter());
        Assert.Equal(4, volume);
        UI.Test(() => volume = new Volume().Default(4).Ask(), keys => keys.Press(ConsoleKey.RightArrow, 2).Enter());
        Assert.Equal(6, volume);
        UI.Test(() => volume = new Volume().Default(4).Ask(), keys => keys.Type("m"));
        Assert.Equal(1, volume);

        bool answered = true;
        UI.Test(() => answered = new Volume().TryAsk(out _), keys => keys.Press(ConsoleKey.Escape));
        Assert.False(answered);

        UI.Test(() => volume = new Volume().Default(3).Timeout(TimeSpan.Zero).Ask());
        Assert.Equal(3, volume);

        UI.Test(() => Wait(new Volume().Default(5).AskAsync()), keys => keys.Enter());
        Assert.Equal(5, volume);

        void Wait(Task<int> asked) => volume = asked.GetAwaiter().GetResult();
    }

    [Fact]
    public void The_same_question_can_be_asked_again()
    {
        var question = new Volume().Default(2);
        int first = 0, second = 0;
        UI.Test(() => (first, second) = (question.Ask(), question.Ask()), keys => keys.Press(ConsoleKey.RightArrow).Enter().Enter());
        Assert.Equal((3, 2), (first, second));
    }

    [Fact]
    public void A_form_has_own_questions_as_fields()
    {
        FormAnswers? result = null;
        UI.Test(
            () => result = new Form("Card").Question("keys", new Letters()).Question("pin", new PinBox()).Question("volume", new Volume().Default(3)).Ask(),
            keys => keys.Type("ab").Press(ConsoleKey.Tab).Type("7306").Press(ConsoleKey.Tab).Press(ConsoleKey.RightArrow).Enter().Enter());
        Assert.NotNull(result);
        Assert.Equal((2, "7306", 4), (result.Get<int>("keys"), result.Get<string>("pin"), result.Get<int>("volume")));
    }

    [Fact]
    public void In_a_pipe_a_line_is_the_answer()
    {
        Assert.Equal(("7306", 7), Piped("7306\n7\n", () => (new PinBox().Ask(), new Volume().Ask())));
        Assert.Equal(4, Piped("\n", () => new Volume().Default(4).Ask()));
        Assert.Contains("Please type 4 digits", Assert.Throws<InvalidOperationException>(() => Piped("73\n", () => new PinBox().Ask())).Message);
        Assert.Throws<InvalidOperationException>(() => Piped("x\n", () => new PinBox().Ask()));
        Assert.Throws<InvalidOperationException>(() => Piped("loud\n", () => new Volume().Ask()));

        static T Piped<T>(string lines, Func<T> ask)
        {
            (TextReader input, UiOutput output) = (Console.In, UI.Output);
            Console.SetIn(new StringReader(lines));
            UI.Prompts.Input = PromptInput.Lines;
            UI.Output = UiOutput.Record();
            try
            {
                return ask();
            }
            finally
            {
                Console.SetIn(input);
                UI.Prompts.Input = PromptInput.Auto;
                UI.Output = output;
            }
        }
    }

    [Fact]
    public void In_plain_mode_a_question_says_how_to_answer()
    {
        UI.Plain = true;
        try
        {
            string text = new PinBox().ToText(60);
            Assert.Contains("Type 4 digits.", text);
            Assert.DoesNotContain("○", text);
        }
        finally
        {
            UI.Plain = false;
        }
    }

    // ------------------------------------------------------------------ looks, spinners, columns

    [Fact]
    public void Three_texts_make_a_frame()
    {
        Is("""
            ◆═ Harbor ═◆
            ║ 12 ships ║
            ◆══════════◆
            """, new Pane("12 ships").Title("Harbor").Style(PaneStyle.From("◆═◆", "║ ║", "◆═◆")));
        Is("┃ note", new Pane("note").Style(PaneStyle.From("   ", "┃  ", "   ")));
        Assert.Throws<ArgumentException>(() => PaneStyle.From("--", "| |", "---"));
        Assert.Throws<ArgumentException>(() => PaneStyle.From("語-語", "| |", "---"));
    }

    [Fact]
    public void Pictures_make_a_spinner()
    {
        var spinner = new Spinner("Tide").Style(SpinnerStyle.From("≈≈", "~≈"));
        Is("≈≈ Tide", spinner);
        Assert.Throws<ArgumentException>(() => SpinnerStyle.From());
        Assert.Throws<ArgumentException>(() => new SpinnerStyle { Frames = [] }); // said at once, not in the middle of the work
    }

    [Fact]
    public void A_progress_column_shows_any_component()
    {
        Recording shown = UI.Test(() => UI.Progress(p =>
        {
            p.Columns(c => c.Name().Show(task => UI.Line().Accent($"[{task.Progress:0} boxes]"), columns: 10));
            p.Add("Unloading", 40).Value(12);
        }));
        Assert.Contains("Unloading", shown.Text);
        Assert.Contains("[12 boxes]", shown.Text);
    }

    // ------------------------------------------------------------------ themes

    [Fact]
    public void Every_color_makes_a_theme_that_can_be_read()
    {
        UiColor[] accents = ["#000000", "#ffffff", "#ff0000", "#ffff00", "#00ff00", "#0000ff", "#808080", "#e4572e", "#7dd3fc", "#4c1d95"];
        UiColor[] backgrounds = ["#14161c", "#fbfbfd", "#10203a", "#ffffff", "#000000", "#f5e6c8", "#3a3a3a"];
        foreach (UiColor accent in accents)
        {
            foreach (UiColor background in backgrounds)
            {
                UiTheme theme = UiTheme.From(accent, background);
                Assert.True(UiTheme.Contrast(theme.Text, background) >= 7, $"text of {accent} on {background}");
                foreach (UiColor color in new[] { theme.Accent, theme.Secondary, theme.Muted, theme.Success, theme.Warning, theme.Error, theme.Info })
                    Assert.True(UiTheme.Contrast(color, background) >= 4.5, $"{color} of {accent} on {background}: {UiTheme.Contrast(color, background)}");
            }
        }
    }

    [Fact]
    public void Every_theme_can_be_saved_and_loaded()
    {
        string path = Path.Combine(Path.GetTempPath(), $"consolette-{Guid.NewGuid():N}", "theme.json");
        try
        {
            foreach (UiTheme theme in UiThemes.All.Append(UiThemes.Nord.WithAsciiGlyphs()).Append(UiTheme.From("#e4572e") with { Name = "Harbor" }))
            {
                theme.Save(path);
                UiTheme loaded = UiTheme.Load(path);
                Assert.Equal(theme.ToJson(), loaded.ToJson());
                Assert.Equal((theme.Name, theme.IsLight, theme.Background, theme.Accent, theme.Error), (loaded.Name, loaded.IsLight, loaded.Background, loaded.Accent, loaded.Error));
                Assert.Equal(theme.Series, loaded.Series);
                using (ThemeManager.Use(theme)) path = Same(path, new Pane(new ProgressBar("Copy", 40)).Title("Job"), loaded);
            }
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(path)!, recursive: true);
        }

        static string Same(string path, UiComponent component, UiTheme loaded)
        {
            string before = component.ToAnsi(40, ColorMode.TrueColor);
            using (ThemeManager.Use(loaded)) Assert.Equal(before, component.ToAnsi(40, ColorMode.TrueColor));
            return path;
        }
    }

    [Fact]
    public void One_color_is_enough_for_a_file()
    {
        Assert.Equal(UiTheme.From("#ff8800").ToJson(), UiTheme.FromJson("""{ "accent": "#ff8800" }""").ToJson());
        Assert.True(UiTheme.FromJson("""{ "accent": "teal", "background": "#ffffff" }""").IsLight);
        Assert.True(UiTheme.FromJson("""{ "accent": "teal", "light": true }""").IsLight);
        UiTheme own = UiTheme.FromJson("""
            {
              // starts with a theme of the library
              "from": "nord", "name": "Mine", "accent": "#ff8800", "series": ["red", 33, "#00ff00"],
            }
            """);
        Assert.Equal(("Mine", UiColor.Parse("#ff8800"), UiThemes.Nord.Error, 3), (own.Name, own.Accent, own.Error, own.Series.Count));
    }

    [Theory]
    [InlineData("{ }", "at least one color")]
    [InlineData("[1]", "object")]
    [InlineData("""{ "accent": "#ff8800", "acent": "red" }""", "Did you mean accent?")]
    [InlineData("""{ "accent": "reddish" }""", "reddish")]
    [InlineData("""{ "accent": true }""", "is not a color")]
    [InlineData("""{ "from": "Nrd" }""", "Did you mean Nord?")]
    [InlineData("""{ "accent": "red", "series": [] }""", "list of colors")]
    [InlineData("""{ "accent": "red", "light": "yes" }""", "true or false")]
    [InlineData("{\n \"accent\": }", "line 2")]
    public void A_mistake_in_a_theme_file_is_explained(string json, string words) =>
        Assert.Contains(words, Assert.Throws<FormatException>(() => UiTheme.FromJson(json)).Message);

    // ------------------------------------------------------------------ languages and methods

    [Fact]
    public void A_language_gets_colors_everywhere()
    {
        CodeLanguages.Add("tide .tid", l => l.Keywords("ship dock", "at").Constants("yes").Comments("#", "<<", ">>").Strings("'").Variables('$'));
        Assert.Contains("tide", CodeLanguages.All);
        Assert.Contains("tide", CodeBlock.Languages);
        const string Code = "ship 'Heron' at 14 # old";
        string colored = Ansi(new CodeBlock(Code, "tide"));
        Assert.NotEqual(Ansi(new CodeBlock(Code)), colored);
        Assert.Equal(colored, Ansi(new CodeBlock(Code, "harbor.tid")));
        Assert.NotEqual(Ansi(new Markdown($"```\n{Code}\n```")), Ansi(new Markdown($"```tide\n{Code}\n```")));

        CodeLanguages.Add("sharper", l => l.Like("csharp").Keywords("page"));
        Assert.Equal(Ansi(new CodeBlock("public int A; // x", "csharp").Title("t")), Ansi(new CodeBlock("public int A; // x", "sharper").Title("t")));
        Assert.Throws<ArgumentException>(() => CodeLanguages.Add("x", l => l.Like("json")));
        Assert.Throws<ArgumentException>(() => CodeLanguages.Add("x", l => l.Comments("#", "/*")));
        Assert.Throws<ArgumentException>(() => CodeLanguages.Add(" ", l => l.Keywords("a")));

        static string Ansi(UiComponent component) => component.ToAnsi(60, ColorMode.TrueColor);
    }

    [Fact]
    public void Your_component_becomes_a_method_of_UI() =>
        Assert.Contains("Balance 129 €", UI.Record(() => UI.Money("Balance", 129)).Text);
}

/// <summary>The way a program gives its components a short name.</summary>
public static class ShopUi
{
    extension(UI)
    {
        public static void Money(string name, decimal amount) =>
            UI.Line(name + " ").Styled(amount.ToString("0", CultureInfo.InvariantCulture) + " €", amount < 0 ? Tone.Error : Tone.Success).Print();
    }
}
