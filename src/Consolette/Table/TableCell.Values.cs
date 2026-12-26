using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Consolette;

// What can stand in a row as it is: Row("api-1", 41.5, $"<b>{size:bytes}</>", new Badge("ok")). The compiler makes a cell of a text with
// $"…" and calls the methods below. All other types go through Row(params object?[]).
public sealed partial class TableCell
{
    private MarkupText? _draft;

    /// <summary>Used by the compiler for <c>$"…"</c>.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public TableCell(int literalLength, int formattedCount) => _draft = new MarkupText(literalLength, formattedCount);

    /// <summary>Used by the compiler: the text between the values. It has tags.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void AppendLiteral(string text) => _draft?.AppendLiteral(text);

    /// <summary>Used by the compiler: a value in the text. It is never read as a tag.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void AppendFormatted<T>(T value) => _draft?.AppendFormatted(value);

    /// <summary>Used by the compiler: a value with a format.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void AppendFormatted<T>(T value, string? format) => _draft?.AppendFormatted(value, format);

    /// <summary>Used by the compiler: a value with a width and a format.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void AppendFormatted<T>(T value, int alignment, string? format = null) => _draft?.AppendFormatted(value, alignment, format);

    /// <summary>The cell with everything of its <c>$"…"</c> in it. Every cell comes through here on its way into a table.</summary>
    internal TableCell Ready()
    {
        if (_draft is not { } draft) return this;
        _draft = null;
        Fill(new StyledLine(draft.Pieces()).AsValue, null);
        return this;
    }

    // C# wants every kind of number by its name, with and without "?".

    /// <summary>A cell with a text.</summary>
    public static implicit operator TableCell(string? text) => new((object?)text);

    /// <summary>A cell with a component.</summary>
    public static implicit operator TableCell(UiComponent? component) => new((object?)component);

    /// <summary>A cell with a number.</summary>
    public static implicit operator TableCell(sbyte number) => new((object?)number);

    /// <summary>A cell with a number, or an empty one.</summary>
    public static implicit operator TableCell(sbyte? number) => new((object?)number);

    /// <summary>A cell with a number.</summary>
    public static implicit operator TableCell(byte number) => new((object?)number);

    /// <summary>A cell with a number, or an empty one.</summary>
    public static implicit operator TableCell(byte? number) => new((object?)number);

    /// <summary>A cell with a number.</summary>
    public static implicit operator TableCell(short number) => new((object?)number);

    /// <summary>A cell with a number, or an empty one.</summary>
    public static implicit operator TableCell(short? number) => new((object?)number);

    /// <summary>A cell with a number.</summary>
    public static implicit operator TableCell(ushort number) => new((object?)number);

    /// <summary>A cell with a number, or an empty one.</summary>
    public static implicit operator TableCell(ushort? number) => new((object?)number);

    /// <summary>A cell with a number.</summary>
    public static implicit operator TableCell(int number) => new((object?)number);

    /// <summary>A cell with a number, or an empty one.</summary>
    public static implicit operator TableCell(int? number) => new((object?)number);

    /// <summary>A cell with a number.</summary>
    public static implicit operator TableCell(uint number) => new((object?)number);

    /// <summary>A cell with a number, or an empty one.</summary>
    public static implicit operator TableCell(uint? number) => new((object?)number);

    /// <summary>A cell with a number.</summary>
    public static implicit operator TableCell(long number) => new((object?)number);

    /// <summary>A cell with a number, or an empty one.</summary>
    public static implicit operator TableCell(long? number) => new((object?)number);

    /// <summary>A cell with a number.</summary>
    public static implicit operator TableCell(ulong number) => new((object?)number);

    /// <summary>A cell with a number, or an empty one.</summary>
    public static implicit operator TableCell(ulong? number) => new((object?)number);

    /// <summary>A cell with a number.</summary>
    public static implicit operator TableCell(float number) => new((object?)number);

    /// <summary>A cell with a number, or an empty one.</summary>
    public static implicit operator TableCell(float? number) => new((object?)number);

    /// <summary>A cell with a number.</summary>
    public static implicit operator TableCell(double number) => new((object?)number);

    /// <summary>A cell with a number, or an empty one.</summary>
    public static implicit operator TableCell(double? number) => new((object?)number);

    /// <summary>A cell with a number.</summary>
    public static implicit operator TableCell(decimal number) => new((object?)number);

    /// <summary>A cell with a number, or an empty one.</summary>
    public static implicit operator TableCell(decimal? number) => new((object?)number);

    /// <summary>A cell with one letter.</summary>
    public static implicit operator TableCell(char letter) => new((object?)letter);

    /// <summary>A cell with one letter, or an empty one.</summary>
    public static implicit operator TableCell(char? letter) => new((object?)letter);

    /// <summary>A cell with yes or no.</summary>
    public static implicit operator TableCell(bool? value) => new((object?)value);

    /// <summary>A cell with one value of an enum.</summary>
    public static implicit operator TableCell(Enum? value) => new((object?)value);

    /// <summary>A cell with a date and a time.</summary>
    public static implicit operator TableCell(DateTime? time) => new((object?)time);

    /// <summary>A cell with a date and a time.</summary>
    public static implicit operator TableCell(DateTimeOffset? time) => new((object?)time);

    /// <summary>A cell with a date.</summary>
    public static implicit operator TableCell(DateOnly? day) => new((object?)day);

    /// <summary>A cell with a time.</summary>
    public static implicit operator TableCell(TimeOnly? time) => new((object?)time);

    /// <summary>A cell with a duration.</summary>
    public static implicit operator TableCell(TimeSpan? time) => new((object?)time);

    /// <summary>A cell with an id.</summary>
    public static implicit operator TableCell(Guid? id) => new((object?)id);
}
