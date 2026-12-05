using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette;

/// <summary>
/// A line of styled text that you build with fluent calls: .Text(), .Accent(), .Success(), etc.
/// Implements IUiComponent so it can be used in containers. Wraps between words when the window
/// is narrow; every word keeps its color. Two runs that touch without a space form one word and
/// are never broken apart.
/// </summary>
public sealed class StyledLine : IUiComponent
{
    private readonly List<(string Text, UiStyle Style)> _runs = [];
    private UiTheme _theme = ThemeManager.Current;

    internal StyledLine(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.TextStyle));
        }
    }

    /// <summary>Adds plain text with the default style.</summary>
    public StyledLine Text(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.TextStyle));
        }

        return this;
    }

    /// <summary>Adds text in the theme's accent color.</summary>
    public StyledLine Accent(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.AccentStyle));
        }

        return this;
    }

    /// <summary>Adds text in the theme's success color (green).</summary>
    public StyledLine Success(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.SuccessStyle));
        }

        return this;
    }

    /// <summary>Adds text in the theme's warning color (yellow).</summary>
    public StyledLine Warning(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.WarningStyle));
        }

        return this;
    }

    /// <summary>Adds text in the theme's error color (red).</summary>
    public StyledLine Error(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.ErrorStyle));
        }

        return this;
    }

    /// <summary>Adds text in the theme's muted color (dim).</summary>
    public StyledLine Muted(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.MutedStyle));
        }

        return this;
    }

    /// <summary>Adds text in bold.</summary>
    public StyledLine Bold(string text)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, _theme.TextStyle.WithBold()));
        }

        return this;
    }

    /// <summary>Adds text with a custom style.</summary>
    public StyledLine Styled(string text, UiStyle style)
    {
        if (!string.IsNullOrEmpty(text))
        {
            _runs.Add((text, style));
        }

        return this;
    }

    /// <summary>The full text without styling.</summary>
    public string PlainText => string.Concat(_runs.Select(r => r.Text));

    internal List<List<TextSegment>> Layout(int width) => TextLayout.Wrap(_runs.Select(r => new TextSegment(r.Text, r.Style)), width);

    /// <summary>Measures the size the line wants: it wraps between words at the available width.</summary>
    public (int Width, int Height) Measure(int availableWidth) => TextLayout.SizeOf(Layout(availableWidth));

    /// <summary>Renders the line into the buffer at (x, y), wrapping between words.</summary>
    public int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return TextLayout.Draw(buffer, x, y, Layout(width), height);
    }

    /// <summary>Prints the line at the current position through the one UI.Print path and returns the rows used.</summary>
    public int Print()
    {
        UI.Print(this);
        (int w, _) = TerminalDetection.GetSize();
        var (_, h) = Measure(Math.Max(1, w));
        return h;
    }
}