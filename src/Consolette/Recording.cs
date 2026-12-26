using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;
using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The output of a program, kept as a picture: <c>UI.Record(() => Report()).Save("report.svg")</c>. It is a component, so it
/// can stand in a pane or beside something else.
/// </summary>
public sealed class Recording : UiComponent
{
    private readonly ScreenBuffer _picture;

    internal Recording(ScreenBuffer picture) => _picture = picture;

    internal ScreenBuffer Picture => _picture;

    /// <summary>The columns of the recorded window.</summary>
    public int Width => _picture.Width;

    /// <summary>The recorded rows.</summary>
    public int Height => _picture.Height;

    /// <summary>The plain text, without spaces at the end of the rows.</summary>
    public string Text => ToText();

    /// <summary>The last picture of a program that ran in <see cref="UI.FullScreen(Action{UiScreen})"/>, or null.</summary>
    public Recording? FullScreen { get; internal init; }

    /// <summary>The recording as plain text.</summary>
    public string ToText() => ToText(Width);

    /// <summary>The recording as text with color codes.</summary>
    public string ToAnsi() => ToAnsi(Width);

    /// <summary>The recording as HTML.</summary>
    public string ToHtml() => ToHtml(Width);

    /// <summary>The recording as an SVG picture. A title adds a title bar.</summary>
    public string ToSvg(StyledLine? title = null) => ToSvg(Width, title);

    /// <summary>Saves the recording as .svg, .html, .md, .txt or .ansi. The ending of the file says which one.</summary>
    public void Save(string path, StyledLine? title = null) => Save(path, Width, title);

    /// <summary>True when the text is somewhere in the recording.</summary>
    public bool Contains(string text) => Text.Contains(text, StringComparison.Ordinal);

    /// <summary>The plain text.</summary>
    public override string ToString() => Text;

    /// <inheritdoc/>
    public override (int Width, int Height) Measure(int availableWidth) => (Math.Min(Width, Math.Max(1, availableWidth)), Height);

    /// <inheritdoc/>
    public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        int rows = Math.Min(Math.Min(Height, height), buffer.Height - y);
        buffer.Copy(_picture, x, y, 0, rows, width);
        return Math.Max(0, rows);
    }
}
