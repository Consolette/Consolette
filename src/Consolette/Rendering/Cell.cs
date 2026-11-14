using System.Text;
using Consolette.Style;

namespace Consolette.Rendering;

/// <summary>
/// One terminal cell: a rune and the style it is drawn with.
/// Wide characters occupy two cells; the second cell is marked with <see cref="Cell.IsContinuation"/>
/// and is never written to the terminal.
/// </summary>
public struct Cell : IEquatable<Cell>
{
    public Rune Rune;
    public UiStyle Style;
    public bool IsContinuation;

    public static Cell Empty => default;

    public readonly bool IsEmpty => Rune.Value == 0 && Style.IsEmpty && !IsContinuation;

    public void Clear()
    {
        Rune = default;
        Style = UiStyle.Plain;
        IsContinuation = false;
    }

    public readonly bool Equals(Cell other) =>
        Rune.Value == other.Rune.Value &&
        Style.Equals(other.Style) &&
        IsContinuation == other.IsContinuation;

    public override bool Equals(object? obj) => obj is Cell other && Equals(other);

    public override readonly int GetHashCode() => HashCode.Combine(Rune.Value, Style, IsContinuation);
}