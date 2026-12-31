using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>An answer of the terminal takes time, and one that does not know a question can show it as text. So a program pays only for what it looks at.</summary>
public sealed class TerminalAskTests : IDisposable
{
    private readonly bool? _state = TerminalQuestion.WantsState;
    private readonly List<string> _asked = [];
    private readonly Variables _variables = new(("TERM", "xterm-256color"));

    public TerminalAskTests()
    {
        TerminalQuestion.Test = question =>
        {
            _asked.Add(question);
            return "\e]11;rgb:ff/ff/ff\a\e]7501;?1\e\\\e_Gi=31;OK\e\\\e[6;20;10t\e[?62;4c"u8.ToArray();
        };
        TerminalQuestion.WantsState = null;
        AutoTheme.Forget();
        PictureSheet.Forget();
    }

    public void Dispose()
    {
        (TerminalQuestion.Test, TerminalQuestion.WantsState) = (null, _state);
        AutoTheme.Forget();
        PictureSheet.Forget();
        _variables.Dispose();
    }

    /// <summary>What a program finds out, and how often the terminal was asked for it.</summary>
    private int Asks<T>(Func<TerminalInfo, T> look, T expected)
    {
        UI.WriteTo(new Screen(), () =>
        {
            TerminalInfo terminal = UI.Terminal;
            Assert.Equal(expected, look(terminal));
            Assert.Equal(expected, look(terminal));
        });
        return _asked.Count;
    }

    [Fact]
    public void The_size_and_the_colors_are_known_without_a_question()
    {
        Assert.Equal(0, Asks(terminal => terminal.Size, (60, 20)));
        Assert.Equal(0, Asks(terminal => terminal.IsInteractive, true));
        Assert.Equal(0, Asks(terminal => terminal.Colors, ColorMode.TrueColor));
        Assert.Equal(0, Asks(terminal => (terminal.BuildServer, terminal.Agent), (null, null)));
    }

    [Fact]
    public void The_background_and_the_pictures_are_asked_for_at_the_first_look()
    {
        Assert.Equal(1, Asks(terminal => terminal.IsLight, true));
        Assert.Equal(1, Asks(terminal => terminal.Background, UiColor.Rgb(255, 255, 255)));
        Assert.DoesNotContain("_G", _asked[0], StringComparison.Ordinal);
        Assert.Equal(2, Asks(terminal => terminal.Pictures, PictureMode.Kitty));
        Assert.Contains("_G", _asked[1], StringComparison.Ordinal);
    }

    [Fact]
    public void Printed_it_shows_everything()
    {
        UI.WriteTo(new Screen(), () => Assert.Contains("real pixels  kitty", UI.Terminal.ToText(60), StringComparison.Ordinal));
        Assert.Equal(2, _asked.Count);
    }

    /// <summary>A terminal that draws pictures with real pixels.</summary>
    private sealed class Screen : UiOutput
    {
        public override bool IsInteractive => true;

        public override ColorMode Colors => ColorMode.TrueColor;

        public override (int Width, int Height) Size => (60, 20);

        internal override bool ShowsPixels => true;

        internal override void WriteText(string text)
        {
        }

        internal override void WriteBytes(ReadOnlySpan<byte> bytes)
        {
        }
    }
}
