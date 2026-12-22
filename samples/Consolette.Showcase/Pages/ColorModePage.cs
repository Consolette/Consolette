using Consolette.Rendering;

namespace Consolette.Showcase;

/// <summary>The same picture in every kind of terminal, from 16 million colors to none.</summary>
public sealed class ColorModePage : ShowcasePage
{
    private static readonly (string Name, string About, ColorMode Mode)[] Modes =
    [
        ("True color", "24 bit, nearly every terminal of today", ColorMode.TrueColor),
        ("256 colors", "older terminals and some remote connections", ColorMode.Ansi256),
        ("16 colors", "the colors that the user has set in the terminal", ColorMode.Ansi16),
        ("No colors", "NO_COLOR is set, or the output goes to a file", ColorMode.None),
    ];

    public override string Name => "colors";
    public override string Title => "Colors";
    public override string Description => "Every color changes to the nearest one that the terminal can show.";

    public override UiComponent Draw(int width, int height) =>
        new Split("page", "foot").Style(SplitStyles.None)
            .Area("foot", foot => foot.Size(1))
            .Show("page", Page(width - 2, height - 1).Pad(1, 0))
            .Show("foot", Keys(width, ("Esc", "back"), ("t", "theme"), (":", "go to"), ("q", "quit")))
            .Height(height);

    public override UiComponent Preview(int width, int height) => Page(width, height);

    private static Stack Page(int width, int height)
    {
        ColorMode yours = UI.Output.Colors;
        var page = new Stack(UI.Line().Accent("Colors").Muted("  You never have to ask which ones the terminal knows."));
        bool roomy = height >= 1 + Modes.Length * 6;
        foreach ((string name, string about, ColorMode mode) in Modes)
        {
            if (roomy) page.Add("");
            var title = UI.Line().Bold(name).Muted("  " + about);
            if (mode == yours) title.Success("  ● yours");
            page.Add(title.Shorten()).Add(In(mode, width));
        }

        return page;
    }

    /// <summary>The picture, with the colors that this kind of terminal has.</summary>
    private static BufferView In(ColorMode mode, int width)
    {
        ScreenBuffer picture = BufferView.Draw(new Stack(
            new Rainbow(),
            UI.Line().Success("✓ saved   ").Warning("! slow   ").Error("✗ failed   ").Info("i new   ").Accent("accent").Shorten(),
            new ProgressBar("Load", 72).Style(ProgressBarStyles.Gradient)), width);
        for (int y = 0; y < picture.Height; y++)
        {
            for (int x = 0; x < picture.Width; x++)
            {
                Cell cell = picture.ReadCell(x, y);
                if (!cell.IsContinuation) picture.WriteCell(x, y, cell.Rune, cell.Style.Adapt(mode));
            }
        }

        return new BufferView(picture);
    }

    /// <summary>All colors in one row.</summary>
    private sealed class Rainbow : UiComponent
    {
        public override (int Width, int Height) Measure(int availableWidth) => (availableWidth, 1);

        public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
        {
            for (int i = 0; i < width; i++) buffer.WriteCell(x + i, y, '█', UiStyle.Plain.Color(Hue(i * 360.0 / width)));
            return 1;
        }

        private static UiColor Hue(double degrees)
        {
            return UiColor.Rgb(Part(0), Part(120), Part(240));
            byte Part(double middle)
            {
                double away = Math.Abs((degrees - middle + 540) % 360 - 180);
                return (byte)(255 * Math.Clamp(2 - away / 60, 0, 1));
            }
        }
    }
}
