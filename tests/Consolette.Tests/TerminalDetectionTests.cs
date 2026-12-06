using Consolette.Rendering;

namespace Consolette.Tests;

public class TerminalDetectionTests
{
    /// <summary>Runs a check with exactly these variables and puts the old ones back.</summary>
    private static ColorMode Detect(bool terminal, params (string Name, string? Value)[] variables)
    {
        string[] names = ["NO_COLOR", "FORCE_COLOR", "CLICOLOR", "CLICOLOR_FORCE", "COLORTERM", "TERM"];
        var before = names.ToDictionary(n => n, Environment.GetEnvironmentVariable);
        try
        {
            foreach (string name in names) Environment.SetEnvironmentVariable(name, name == "TERM" ? "xterm-256color" : null);
            foreach (var (name, value) in variables) Environment.SetEnvironmentVariable(name, value);
            return TerminalDetection.DetectColorMode(outputIsInteractive: terminal);
        }
        finally
        {
            foreach (var (name, value) in before) Environment.SetEnvironmentVariable(name, value);
        }
    }

    [Fact]
    public void GetSize_never_returns_zero()
    {
        var (w, h) = TerminalDetection.GetSize();
        Assert.True(w > 0);
        Assert.True(h > 0);
    }

    [Fact]
    public void NoColor_disables_colors() => Assert.Equal(ColorMode.None, Detect(true, ("NO_COLOR", "1"), ("COLORTERM", "truecolor")));

    [Fact]
    public void Redirected_output_has_no_color() => Assert.Equal(ColorMode.None, Detect(false, ("COLORTERM", "truecolor")));

    [Fact]
    public void Colorterm_truecolor_enables_true_color() => Assert.Equal(ColorMode.TrueColor, Detect(true, ("COLORTERM", "truecolor")));

    [Fact]
    public void Colors_can_be_forced_and_switched_off()
    {
        Assert.Equal(ColorMode.TrueColor, Detect(false, ("FORCE_COLOR", "3")));
        Assert.Equal(ColorMode.Ansi256, Detect(false, ("FORCE_COLOR", "2")));
        Assert.NotEqual(ColorMode.None, Detect(false, ("CLICOLOR_FORCE", "1")));
        Assert.Equal(ColorMode.None, Detect(true, ("FORCE_COLOR", "0"), ("COLORTERM", "truecolor")));
        Assert.Equal(ColorMode.None, Detect(true, ("CLICOLOR", "0"), ("COLORTERM", "truecolor")));
    }
}
