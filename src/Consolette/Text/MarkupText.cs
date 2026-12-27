using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Text;

namespace Consolette;

/// <summary>
/// Collects <c>$"&lt;b&gt;{name}&lt;/&gt; is ready"</c>: the tags of the text count, a value never does. A name such as
/// "&lt;red&gt;" is shown literally, so nothing has to be escaped.
/// </summary>
[InterpolatedStringHandler]
[EditorBrowsable(EditorBrowsableState.Never)] // the compiler makes it, nobody writes this name
public sealed class MarkupText(int literalLength, int formattedCount)
{
    private readonly StringBuilder _text = new(literalLength + formattedCount * 12);
    private readonly List<Markup.Literal> _values = new(formattedCount);

    /// <summary>Used by the compiler: the text between the values.</summary>
    public void AppendLiteral(string text) => _text.Append(RowKit.Clean(text));

    /// <summary>
    /// Used by the compiler: a value in the text. Tags in it stay normal text, and a color or a tone is a tag. As in every text of C#
    /// null is nothing: <c>$"main{(isDefault ? " (default)" : null)}"</c>.
    /// </summary>
    public void AppendFormatted<T>(T value)
    {
        if (value is null) return;
        if (value is UiComponent { AsText: { } line }) Append(line, 0);
        else Append(RowKit.Text(value), LookOf(value));
    }

    /// <summary>Used by the compiler: a value with a format.</summary>
    public void AppendFormatted<T>(T value, string? format)
    {
        if (value is not null) Append(RowKit.Text(value, format), null);
    }

    /// <summary>Used by the compiler: a value with a width and a format.</summary>
    public void AppendFormatted<T>(T value, int alignment, string? format = null)
    {
        if (value is UiComponent { AsText: { } line })
        {
            Append(line, alignment);
            return;
        }

        string text = value is null ? string.Empty : RowKit.Text(value, format);
        string space = RowKit.Space(Math.Abs(alignment) - CharacterWidth.Width(text));
        Append(alignment < 0 ? text + space : space + text, null);
    }

    /// <summary>A color, a tone and a style can stand in a tag: <c>$"&lt;{color}&gt;hot&lt;/&gt;"</c>. A text never does.</summary>
    private static Markup.Paint? LookOf<T>(T value) => value switch
    {
        UiColor color => new Markup.Paint(Tone.Default, color, null),
        Tone tone => new Markup.Paint(tone, default, null),
        UiStyle style => new Markup.Paint(Tone.Default, style, null),
        _ => null,
    };

    /// <summary>A styled text keeps its colors, and it is as long as it is.</summary>
    private void Append(StyledLine line, int alignment)
    {
        string text = line.PlainText, space = RowKit.Space(Math.Abs(alignment) - CharacterWidth.Width(text));
        if (alignment > 0) Append(space, null);
        int start = _text.Length;
        _text.Append(text);
        if (_text.Length > start) _values.Add(new Markup.Literal(start, _text.Length, null, line.IsPlain ? null : line.Parts));
        if (alignment < 0) Append(space, null);
    }

    private void Append(string value, Markup.Paint? look)
    {
        int start = _text.Length;
        _text.Append(RowKit.Clean(value));
        if (_text.Length > start) _values.Add(new Markup.Literal(start, _text.Length, look));
    }

    /// <summary>Reads the tags.</summary>
    internal List<Markup.Piece> Pieces() => Markup.Parse(_text.ToString(), _values);
}
