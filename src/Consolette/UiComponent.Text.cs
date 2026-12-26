using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Consolette;

// $"…" can stand wherever a component is expected: new Stack($"Free <b>{size:bytes}</>", table). The compiler makes the
// component of it, so this class is not abstract, and it calls the methods below, also for a StyledLine.
[InterpolatedStringHandler]
public partial class UiComponent
{
    private StyledLine? _line;

    /// <summary>For a component of your own. <see cref="UiPart"/> and <see cref="UiDrawing"/> are easier.</summary>
    protected UiComponent()
    {
    }

    /// <summary>Used by the compiler for <c>$"…"</c>.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public UiComponent(int literalLength, int formattedCount) => Draft = new MarkupText(literalLength, formattedCount);

    /// <summary>The parts of $"…", or null for every other component.</summary>
    internal MarkupText? Draft { get; }

    /// <summary>The component as a text in one style or more, or null when it is something else.</summary>
    internal virtual StyledLine? AsText => Draft is null ? null : _line ??= new StyledLine(Draft.Pieces());

    /// <summary>Used by the compiler: the text between the values. It has tags.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void AppendLiteral(string text) => Draft?.AppendLiteral(text);

    /// <summary>Used by the compiler: a value in the text. It is never read as a tag; a color or a tone is one.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void AppendFormatted<T>(T value) => Draft?.AppendFormatted(value);

    /// <summary>Used by the compiler: a value with a format.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void AppendFormatted<T>(T value, string? format) => Draft?.AppendFormatted(value, format);

    /// <summary>Used by the compiler: a value with a width and a format.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void AppendFormatted<T>(T value, int alignment, string? format = null) => Draft?.AppendFormatted(value, alignment, format);
}
