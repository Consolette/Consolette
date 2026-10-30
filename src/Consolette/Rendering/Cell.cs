using System.Text;
using Consolette.Style;

namespace Consolette.Rendering;

/// <summary>
/// One terminal cell: a rune and the style it is drawn with.
/// Wide characters occupy two cells; the second cell is marked with <see cref="Cell.IsContinuation"/>
/// and is never written to the terminal.
/// </summary>
public struct Cell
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
}