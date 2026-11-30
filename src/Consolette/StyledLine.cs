using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette;

/// <summary>
/// A line of styled text that you build with fluent calls: .Text(), .Accent(), .Success(), etc.
/// Implements IUiComponent so it can be used in containers. Wraps between words when the window
/// is narrow; every word keeps its color.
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

    /// <summary>Measures the size: as wide as the text, one row when it fits, more when it wraps.</summary>
    public (int Width, int Height) Measure(int availableWidth)
    {
        int totalWidth = _runs.Sum(r => CharacterWidth.Width(r.Text));
        int width = Math.Min(totalWidth, availableWidth);
        int height = 1;
        if (totalWidth > availableWidth)
        {
            // Estimate wrapped rows
            height = Math.Max(1, (totalWidth + availableWidth - 1) / availableWidth);
        }

        return (width, height);
    }

    /// <summary>Renders the line into the buffer at (x, y), wrapping between words.</summary>
    public int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        if (_runs.Count == 0) return 0;

        // Build the runs list for StyledText.WriteWrapped
        var runs = _runs.Select(r => new TextRun(r.Text, r.Style)).ToList();

        // Write with wrapping
        int rows = StyledText.WriteWrapped(buffer, x, y, runs, width);
        return Math.Min(rows, height);
    }

    /// <summary>Prints the line at the current position and returns the rows used.</summary>
    public int Print()
    {
        (int width, int height) = TerminalDetection.GetSize();
        int bufferWidth = Math.Max(1, width);
        var buffer = ScreenBuffer.Create(bufferWidth, Math.Max(height, 10));
        int used = RenderComponent(buffer, 0, 0, bufferWidth, buffer.Height);
        if (used > 0)
        {
            UI.PrintBuffer(buffer);
        }

        return used;
    }
}