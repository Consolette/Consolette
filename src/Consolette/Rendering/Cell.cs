using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// One terminal cell: a rune and the style it is drawn with.
/// Wide characters occupy two cells; the second cell is marked with <see cref="Cell.IsContinuation"/>
/// and is never written to the terminal.
/// </summary>
public struct Cell : IEquatable<Cell>
{
    // A picture has thousands of cells and is compared with the one before it, so a cell is small and has only numbers: no
    // object that the memory management would have to follow. The buffer holds the links of its cells.
    private const int EffectBits = 10;

#pragma warning disable CA1051 // Fields and not properties: buffers of cells are filled in the hottest loops.
    /// <summary>The character, 0 for none.</summary>
    public Rune Rune;

    private UiColor _front, _back;
    private uint _marks; // the effects, and above them the number of the link

    /// <summary>The second half of a wide character. It is never written.</summary>
    public bool IsContinuation;
#pragma warning restore CA1051

    private byte _clusterHigh;
    private ushort _clusterLow;

    /// <summary>The colors and marks of the character.</summary>
    public UiStyle Style
    {
        readonly get => new(_front, _back, (UiStyle.StyleFlags)(_marks & ((1 << EffectBits) - 1)), LinkTarget.Of(LinkNumber));
        set => (_front, _back, _marks) = (value.Foreground, value.Background, (uint)value.Flags | (uint)(value.Target?.Number ?? 0) << EffectBits);
    }

    /// <summary>The number of the link, or 0.</summary>
    internal readonly int LinkNumber => (int)(_marks >> EffectBits);

    /// <summary>What follows the rune when one character is made of several code points, see <see cref="Clusters"/>. Else 0.</summary>
    internal int Cluster
    {
        readonly get => _clusterHigh << 16 | _clusterLow;
        set => (_clusterHigh, _clusterLow) = ((byte)(value >> 16), (ushort)value);
    }

    internal readonly UiColor Background => _back;

    internal readonly bool IsCaret => (_marks & (uint)UiStyle.StyleFlags.Caret) != 0;

    /// <summary>True when a blank with this style can be seen: it has a background or a line.</summary>
    internal readonly bool ShowsBlank =>
        _back.Kind != ColorKind.None || (_marks & (uint)(UiStyle.StyleFlags.Reverse | UiStyle.StyleFlags.Underline)) != 0;

    /// <summary>True when both cells have the same style. Quicker than two times <see cref="Style"/>.</summary>
    internal readonly bool HasStyleOf(in Cell other) => _marks == other._marks && _front == other._front && _back == other._back;

    /// <summary>What the cell shows: one character with all its marks. Empty for the second half of a wide one.</summary>
    public readonly string Text =>
        IsContinuation ? string.Empty : Cluster != 0 ? Clusters.Text(Rune, Cluster) : Rune.Value == 0 ? " " : Rune.ToString();

    /// <summary>Adds what the cell shows to a text.</summary>
    internal readonly void AppendTo(StringBuilder text)
    {
        if (IsContinuation) return;
        if (Cluster == 0 && Rune.IsBmp) text.Append(Rune.Value == 0 ? ' ' : (char)Rune.Value);
        else text.Append(Text);
    }

    /// <summary>A cell that shows nothing.</summary>
    public static Cell Empty => default;

    /// <summary>True when nothing was drawn here.</summary>
    public readonly bool IsEmpty => Rune.Value == 0 && !IsContinuation && (_front.Packed | _back.Packed | _marks) == 0;

    /// <summary>Makes the cell empty again.</summary>
    public void Clear() => this = default;

    /// <summary>Takes the link away. The text and its colors stay.</summary>
    internal void Unlink() => _marks &= (1 << EffectBits) - 1;

    /// <summary>
    /// True when this cell of a page looks as that one was drawn. Where a drawing had no color or no background, it can have got the one of the page.
    /// </summary>
    internal readonly bool ShowsSameAs(in Cell drawn)
    {
        bool isBlank = (Rune.Value | drawn.Rune.Value | ' ') == ' ';
        return (isBlank || Rune.Value == drawn.Rune.Value) && Cluster == drawn.Cluster && IsContinuation == drawn.IsContinuation &&
            (isBlank || _front == drawn._front || drawn._front.Kind == ColorKind.None) && (_back == drawn._back || drawn._back.Kind == ColorKind.None) &&
            ((_marks ^ drawn._marks) & ((1 << EffectBits) - 1)) == 0;
    }

    /// <summary>True when both cells look the same.</summary>
    public readonly bool Equals(Cell other) =>
        Rune.Value == other.Rune.Value &&
        Cluster == other.Cluster &&
        HasStyleOf(other) &&
        IsContinuation == other.IsContinuation;

    /// <inheritdoc/>
    public override readonly bool Equals(object? obj) => obj is Cell other && Equals(other);

    /// <summary>True when both are the same.</summary>
    public static bool operator ==(Cell left, Cell right) => left.Equals(right);

    /// <summary>True when they are different.</summary>
    public static bool operator !=(Cell left, Cell right) => !left.Equals(right);

    /// <inheritdoc/>
    public override readonly int GetHashCode() => HashCode.Combine(Rune.Value, _front.Packed, _back.Packed, _marks, IsContinuation);
}
