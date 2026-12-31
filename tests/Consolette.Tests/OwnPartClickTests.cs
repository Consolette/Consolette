using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>A part that a program has written itself gets clicks like every part of the library.</summary>
public sealed class OwnPartClickTests
{
    /// <summary>A lamp that a click or the space bar switches. It has heard what is in the list.</summary>
    private interface ILamp : IKeyTaker
    {
        List<string> Heard { get; }

        bool IKeyTaker.TakeKey(ConsoleKeyInfo key)
        {
            if (key.Key is not (ConsoleKey.UpArrow or ConsoleKey.DownArrow or ConsoleKey.Spacebar)) return false;
            Heard.Add(key.Key.ToString());
            return true;
        }

        bool IKeyTaker.TakeClick(UiClick click)
        {
            Heard.Add($"{(HasFocus ? "click" : "click without focus")}{(click.IsDouble ? " again" : "")}");
            return true;
        }
    }

    /// <summary>Made of other components.</summary>
    private sealed class Made : UiPart, ILamp
    {
        public List<string> Heard { get; } = [];
        public bool HasFocus { get; set; }

        protected override UiComponent Build() => new Stack("lamp", HasFocus ? "here" : "away");
    }

    /// <summary>Drawn with a pen.</summary>
    private sealed class Drawn : UiDrawing, ILamp
    {
        public List<string> Heard { get; } = [];
        public bool HasFocus { get; set; }

        protected override void Draw(Pen pen) => pen.Text(0, 0, "lamp").Text(0, 1, HasFocus ? "here" : "away");
    }

    /// <summary>Written cell by cell.</summary>
    private sealed class Written : UiComponent, ILamp
    {
        public List<string> Heard { get; } = [];
        public bool HasFocus { get; set; }

        public override (int Width, int Height) Measure(int availableWidth) => (Math.Min(4, availableWidth), 2);

        public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
        {
            buffer.WriteText(x, y, "lamp", UiStyle.Plain);
            buffer.WriteText(x, y + 1, HasFocus ? "here" : "away", UiStyle.Plain);
            return 2;
        }
    }

    /// <summary>A part with a list in it.</summary>
    private sealed class Chooser(Select<string> towns) : UiPart, ILamp
    {
        public List<string> Heard { get; } = [];
        public bool HasFocus { get; set; }

        protected override UiComponent Build() => new Stack("lamp", towns);
    }

    private static ILamp New(string kind) => kind switch { "made" => new Made(), "drawn" => new Drawn(), _ => new Written() };

    private static Select<string> Towns() => new Select<string>("Town").Items("Leeds", "London", "Durham");

    private static void Try(Func<UiComponent> draw, Action<UiKeys> keys, int width = 60, int height = 16) =>
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Run(draw, own => own.On("F12", "leave", own.Close).ShowKeys(false));
        }), keys, width, height);

    public static TheoryData<string, string> Lamps()
    {
        var all = new TheoryData<string, string>();
        foreach (string kind in new[] { "made", "drawn", "written" })
        {
            foreach (string place in new[] { "stack", "pane", "columns", "grid", "split", "scrolled" }) all.Add(kind, place);
        }

        return all;
    }

    [Theory]
    [MemberData(nameof(Lamps))]
    public void A_click_gives_it_the_focus_and_is_told(string kind, string place)
    {
        ILamp lamp = New(kind);
        Select<string> towns = Towns();
        var own = (UiComponent)lamp;
        UiComponent page = place switch
        {
            "pane" => new Stack(towns, new Pane(own)),
            "columns" => new Columns(new Pane(towns), own),
            "grid" => new Grid().Row(towns, own),
            "split" => Split.Columns("left", "right").Show("left", towns).Show("right", own),
            "scrolled" => new Stack(towns, own).Scroll(),
            _ => new Stack(towns, own),
        };
        Try(() => page, keys => keys
            .See("away").Click("lamp").See("here").Look(_ => Assert.Equal(["click"], lamp.Heard)).Click("lamp").Look(_ => Assert.Equal(["click", "click again"], lamp.Heard))
            .Click("London").See("away").Look(_ => Assert.Equal((2, "London"), (lamp.Heard.Count, towns.SelectedItem))).Press(ConsoleKey.F12));
    }

    [Theory]
    [InlineData("made")]
    [InlineData("drawn")]
    [InlineData("written")]
    public void The_wheel_gives_it_the_arrows(string kind)
    {
        ILamp lamp = New(kind);
        Try(() => new Stack((UiComponent)lamp, Towns()), keys => keys.Wheel(1, 0, 1).Look(_ => Assert.Equal("DownArrow", lamp.Heard[^1])).Wheel(1, 1, -1).Look(_ => Assert.Equal("UpArrow", lamp.Heard[^1]))
            .Press(ConsoleKey.F12));
    }

    [Fact]
    public void A_list_in_it_keeps_its_own_clicks()
    {
        Select<string> towns = Towns();
        var lamp = new Chooser(towns);
        Try(() => new Stack(lamp, "below"), keys => keys
            .Click("London").Look(_ => Assert.Equal("London", towns.SelectedItem)).Click("lamp").Look(_ => Assert.Equal(["click"], lamp.Heard)).Look(_ => Assert.Equal("London", towns.SelectedItem))
            .Click("below").Press(ConsoleKey.F12));
        Assert.Equal(["click"], lamp.Heard);
    }

    [Fact]
    public void Without_a_mouse_it_is_drawn_as_always()
    {
        foreach (string kind in new[] { "made", "drawn", "written" })
        {
            var own = (UiComponent)New(kind);
            Assert.Equal("lamp\naway", string.Join('\n', own.ToText(20).Split('\n').Select(row => row.TrimEnd())));
            Assert.All(own.RowsFor(20).SelectMany(row => row), piece => Assert.Null(piece.Style.Target));
        }
    }
}
