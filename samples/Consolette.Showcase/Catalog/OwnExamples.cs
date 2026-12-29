namespace Consolette.Showcase.Catalog;

/// <summary>What a program can add to the library: components, questions, looks, themes and methods of its own.</summary>
public static class OwnExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Your own", "Made of other components", "One class with one method. It can stand everywhere, and everything can stand in it.",
            () => new Columns(new ServerCard("api-1", 72), new ServerCard("db-1", 12)),
            code: """
                new Columns(new ServerCard("api-1", 72), new ServerCard("db-1", 12)).Print();

                public sealed class ServerCard(string name, double cpu) : UiPart
                {
                    protected override UiComponent Build() =>
                        new Pane(new Gauge("CPU", cpu), UI.Line().Muted(cpu > 50 ? "busy" : "quiet")).Title(name);
                }
                """),
        Example.Of("Your own", "Drawn with a pen", "Say where the texts, boxes and areas are. The size comes from what you draw, and boxes that meet share their lines.",
            () => new WaterLevel("North tank", 0.62),
            code: """
                new WaterLevel("North tank", 0.62).Print();

                public sealed class WaterLevel(string name, double part) : UiDrawing
                {
                    protected override void Draw(Pen pen)
                    {
                        int rows = (int)Math.Round(part * 6);
                        pen.Box(0, 0, 16, 8).Fill(1, 7 - rows, 14, rows, '≈', new Gradient("#7dd3fc", "#2563eb"));
                        pen.Across(15, 7 - rows, 4).Text(20, 7 - rows, UI.Line($"{part:0%} ").Muted(name));
                    }

                    protected override string Words => $"{name}: {part:0%} full";
                }
                """),
        Example.Of("Your own", "A plan of a floor", "A pen for one part counts from the corner of that part. Any component can stand in the drawing.",
            () => new Floor(),
            code: """
                new Floor().Print();

                public sealed class Floor : UiDrawing
                {
                    protected override void Draw(Pen pen)
                    {
                        Room(pen.Part(0, 0, 15), "Kitchen", 3, Tone.Success);
                        Room(pen.Part(14, 0, 22), "Office", 3, Tone.Warning);
                        Room(pen.Part(0, 4, 36), "Workshop", 2, Tone.Accent);
                        pen.Show(12, 5, new ProgressBar("Work", 40), 22);
                    }

                    static void Room(Pen pen, string name, int rows, Tone tone) =>
                        pen.Box(0, 0, pen.Width, rows + 2).Text(2, 1, name, tone);
                }
                """),
        Example.Of("Your own", "A question", "Three methods: what a key does, how it looks, what the answer is. Checks, help, forms and time limits work without more code.",
            () => new PinBox().Help("It is on the back of the card"),
            code: """
                string pin = new PinBox().Help("It is on the back of the card").Ask();

                public sealed class PinBox() : CustomPrompt<string>("PIN")
                {
                    string _typed = "";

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
                """),
        Example.Of("Your own", "A question with a drawing", "The answer has the type that you want, and the picture can be a drawing of your own.",
            () => new DayOff().Default(DayOfWeek.Wednesday),
            code: """
                DayOfWeek day = new DayOff().Default(DayOfWeek.Wednesday).Ask();

                public sealed class DayOff() : CustomPrompt<DayOfWeek>("Which day is free?")
                {
                    int _day;

                    protected override void Start(DayOfWeek day) => _day = (int)day;

                    protected override bool Key(ConsoleKeyInfo key)
                    {
                        int step = key.Key switch { ConsoleKey.LeftArrow => 6, ConsoleKey.RightArrow => 1, _ => 0 };
                        _day = (_day + step) % 7;
                        return step > 0;
                    }

                    protected override UiComponent Draw() => new Week(_day);

                    protected override string? Check(out DayOfWeek day) => (day = (DayOfWeek)_day) == DayOfWeek.Friday ? "Not on Friday, please" : null;

                    protected override IReadOnlyList<(string Key, string What)> Keys => [("←→", "change")];

                    protected override string Words => "Type a day, for example Monday.";
                }

                public sealed class Week(int day) : UiDrawing
                {
                    protected override void Draw(Pen pen)
                    {
                        for (int i = 0; i < 7; i++) pen.Box(i * 5, 0, 6, 3).Text(i * 5 + 2, 1, $"{(DayOfWeek)i}"[..2], Tone.Muted);
                        pen.Box(day * 5, 0, 6, 3, Tone.Accent, PaneStyles.Heavy).Text(day * 5 + 2, 1, $"{(DayOfWeek)day}"[..2], Tone.Accent);
                    }
                }
                """),
        Example.Of("Your own", "A frame", "Three texts say how the frame looks: its first row, a row in the middle and its last row.",
            () => new Columns(
                new Pane("Winter sale").Title("Shop").Style(PaneStyle.From("*~*", "| |", "*~*")),
                new Pane("12 ships").Title("Harbor").Style(PaneStyle.From("◆═◆", "║ ║", "◆═◆") with { BorderTone = Tone.Info }),
                new Pane("Only a note").Style(PaneStyle.From("   ", "┃  ", "   ")))),
        new()
        {
            Component = "Your own", Name = "A theme from one color", Theme = UiTheme.From("#e4572e", "#10203a") with { Name = "Harbor" },
            Description = "All other colors are made from yours and from the background, and every text can be read. Save writes the theme into a file, Load reads it.",
            Build = _ => new Stack(Lines.Heading("Harbor"), Lines.Ok("Two ships arrived"), Lines.Warn("The wind gets stronger"), new ProgressBar("Unloading", 64)),
            Code = """
                UI.Theme = UiTheme.From("#e4572e", "#10203a") with { Name = "Harbor" };
                UI.Heading("Harbor");
                UI.Ok("Two ships arrived");
                UI.Warn("The wind gets stronger");
                new ProgressBar("Unloading", 64).Print();
                UI.Theme.Save("harbor.json"); // later: UI.Theme = UiTheme.Load("harbor.json");
                """,
        },
        Example.Of("Your own", "A spinner", "Every text is one picture of the movement. As a style you can use it at every place.",
            () => new Spinner("Waiting for the tide").Style(SpinnerStyle.From("≈≈≈≈", "≈~≈≈", "≈≈~≈", "≈≈≈~") with { Interval = 250 })).Moves(4, 250),
        Example.Of("Your own", "A method of UI", "With an extension block your component is used like the ones of the library.",
            () => UI.Line("Balance ").Styled("129 €", Tone.Success),
            code: """
                UI.Money("Balance", 129);

                public static class ShopUi
                {
                    extension(UI)
                    {
                        public static void Money(string name, decimal amount) =>
                            UI.Line(name + " ").Styled($"{amount:0} €", amount < 0 ? Tone.Error : Tone.Success).Print();
                    }
                }
                """),
        Example.Of("Your own", "A language for code", "Name its words and its signs for comments. Strings and numbers get their colors without a word from you.",
            Harbor,
            code: """
                CodeLanguages.Add("harbor", l => l.Keywords("ship dock at").Constants("yes no").Comments("#"));

                new CodeBlock("ship \"Heron\" at 14 # the old one\n  dock north\n  fuel yes", "harbor").Print();
                """),
    ];

    private static CodeBlock Harbor()
    {
        CodeLanguages.Add("harbor", l => l.Keywords("ship dock at").Constants("yes no").Comments("#"));
        return new CodeBlock("ship \"Heron\" at 14 # the old one\n  dock north\n  fuel yes", "harbor");
    }

    private sealed class ServerCard(string name, double cpu) : UiPart
    {
        protected override UiComponent Build() =>
            new Pane(new Gauge("CPU", cpu), UI.Line().Muted(cpu > 50 ? "busy" : "quiet")).Title(name);
    }

    private sealed class WaterLevel(string name, double part) : UiDrawing
    {
        protected override void Draw(Pen pen)
        {
            int rows = (int)Math.Round(part * 6);
            pen.Box(0, 0, 16, 8).Fill(1, 7 - rows, 14, rows, '≈', new Gradient("#7dd3fc", "#2563eb"));
            pen.Across(15, 7 - rows, 4).Text(20, 7 - rows, UI.Line($"{part:0%} ").Muted(name));
        }

        protected override string Words => $"{name}: {part:0%} full";
    }

    private sealed class Floor : UiDrawing
    {
        protected override void Draw(Pen pen)
        {
            Room(pen.Part(0, 0, 15), "Kitchen", 3, Tone.Success);
            Room(pen.Part(14, 0, 22), "Office", 3, Tone.Warning);
            Room(pen.Part(0, 4, 36), "Workshop", 2, Tone.Accent);
            pen.Show(12, 5, new ProgressBar("Work", 40), 22);
        }

        private static void Room(Pen pen, string name, int rows, Tone tone) =>
            pen.Box(0, 0, pen.Width, rows + 2).Text(2, 1, name, tone);
    }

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

    private sealed class DayOff() : CustomPrompt<DayOfWeek>("Which day is free?")
    {
        private int _day;

        protected override void Start(DayOfWeek day) => _day = (int)day;

        protected override bool Key(ConsoleKeyInfo key)
        {
            int step = key.Key switch { ConsoleKey.LeftArrow => 6, ConsoleKey.RightArrow => 1, _ => 0 };
            _day = (_day + step) % 7;
            return step > 0;
        }

        protected override UiComponent Draw() => new Week(_day);

        protected override string? Check(out DayOfWeek day) => (day = (DayOfWeek)_day) == DayOfWeek.Friday ? "Not on Friday, please" : null;

        protected override IReadOnlyList<(string Key, string What)> Keys => [("←→", "change")];

        protected override string Words => "Type a day, for example Monday.";
    }

    private sealed class Week(int day) : UiDrawing
    {
        protected override void Draw(Pen pen)
        {
            for (int i = 0; i < 7; i++) pen.Box(i * 5, 0, 6, 3).Text(i * 5 + 2, 1, $"{(DayOfWeek)i}"[..2], Tone.Muted);
            pen.Box(day * 5, 0, 6, 3, Tone.Accent, PaneStyles.Heavy).Text(day * 5 + 2, 1, $"{(DayOfWeek)day}"[..2], Tone.Accent);
        }
    }
}
