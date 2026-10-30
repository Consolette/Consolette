using Consolette.Rendering;

namespace Consolette.Tests;

public class TerminalDetectionTests
{
    [Fact]
    public void GetSize_never_returns_zero()
    {
        var (w, h) = TerminalDetection.GetSize();
        Assert.True(w > 0);
        Assert.True(h > 0);
    }

    [Fact]
    public void NoColor_disables_colors()
    {
        var previous = Environment.GetEnvironmentVariable("NO_COLOR");
        var previousForce = Environment.GetEnvironmentVariable("FORCE_COLOR");
        try
        {
            Environment.SetEnvironmentVariable("NO_COLOR", "1");
            Environment.SetEnvironmentVariable("FORCE_COLOR", null);
            Assert.Equal(Style.ColorMode.None, TerminalDetection.DetectColorMode(outputIsInteractive: true));
        }
        finally
        {
            Environment.SetEnvironmentVariable("NO_COLOR", previous);
            Environment.SetEnvironmentVariable("FORCE_COLOR", previousForce);
        }
    }

    [Fact]
    public void Redirected_output_has_no_color()
    {
        Assert.Equal(Style.ColorMode.None, TerminalDetection.DetectColorMode(outputIsInteractive: false));
    }

    [Fact]
    public void Colorterm_truecolor_enables_true_color()
    {
        var previous = Environment.GetEnvironmentVariable("COLORTERM");
        var previousNo = Environment.GetEnvironmentVariable("NO_COLOR");
        var previousForce = Environment.GetEnvironmentVariable("FORCE_COLOR");
        try
        {
            Environment.SetEnvironmentVariable("NO_COLOR", null);
            Environment.SetEnvironmentVariable("FORCE_COLOR", null);
            Environment.SetEnvironmentVariable("COLORTERM", "truecolor");
            Assert.Equal(Style.ColorMode.TrueColor, TerminalDetection.DetectColorMode(outputIsInteractive: true));
        }
        finally
        {
            Environment.SetEnvironmentVariable("COLORTERM", previous);
            Environment.SetEnvironmentVariable("NO_COLOR", previousNo);
            Environment.SetEnvironmentVariable("FORCE_COLOR", previousForce);
        }
    }
}