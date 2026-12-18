using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// One terminal cell: a rune and the style it is drawn with.
/// Wide characters occupy two cells; the second cell is marked with <see cref="Cell.IsContinuation"/>
/// and is never written to the terminal.
/// </summary>
public struct Cell : IEquatable<Cell>
{
#pragma warning disable CA1051 // Fields and not properties: buffers of cells are filled in the hottest loops.
    /// <summary>The character, 0 for none.</summary>
    public Rune Rune;

    /// <summary>The colors and marks of the character.</summary>
    public UiStyle Style;

    /// <summary>The second half of a wide character. It is never written.</summary>
    public bool IsContinuation;
#pragma warning restore CA1051

    /// <summary>The number of the text when one character is made of several code points, else 0.</summary>
    internal ushort Cluster;

    /// <summary>What the cell shows: one character with all its marks. Empty for the second half of a wide one.</summary>
    public readonly string Text =>
        IsContinuation ? string.Empty : Cluster != 0 ? Clusters.Text(Cluster) : Rune.Value == 0 ? " " : Rune.ToString();

    /// <summary>Adds what the cell shows to a text.</summary>
    internal readonly void AppendTo(System.Text.StringBuilder text)
    {
        if (IsContinuation) return;
        if (Cluster == 0 && Rune.IsBmp) text.Append(Rune.Value == 0 ? ' ' : (char)Rune.Value);
        else text.Append(Text);
    }

    /// <summary>A cell that shows nothing.</summary>
    public static Cell Empty => default;

    /// <summary>True when nothing was drawn here.</summary>
    public readonly bool IsEmpty => Rune.Value == 0 && Style.IsEmpty && !IsContinuation;

    /// <summary>Makes the cell empty again.</summary>
    public void Clear()
    {
        Rune = default;
        Style = UiStyle.Plain;
        IsContinuation = false;
        Cluster = 0;
    }

    /// <summary>True when both cells look the same.</summary>
    public readonly bool Equals(Cell other) =>
        Rune.Value == other.Rune.Value &&
        Cluster == other.Cluster &&
        Style.Equals(other.Style) &&
        IsContinuation == other.IsContinuation;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is Cell other && Equals(other);

    /// <summary>True when both are the same.</summary>
    public static bool operator ==(Cell left, Cell right) => left.Equals(right);

    /// <summary>True when they are different.</summary>
    public static bool operator !=(Cell left, Cell right) => !left.Equals(right);

    /// <inheritdoc/>
    public override readonly int GetHashCode() => HashCode.Combine(Rune.Value, Style, IsContinuation);
}

/// <summary>
/// The characters that are made of several code points: flags, emoji families, letters with separate accents.
/// A cell keeps only their number, so it stays small and quick to compare.
/// </summary>
internal static class Clusters
{
    private static readonly Dictionary<string, ushort> Numbers = new();
    private static readonly List<string> Texts = [string.Empty];
    private static readonly Lock Gate = new();

    /// <summary>The number of the text, or 0 when there are already too many.</summary>
    public static ushort Number(string text)
    {
        lock (Gate)
        {
            if (Numbers.TryGetValue(text, out ushort number)) return number;
            if (Texts.Count > ushort.MaxValue) return 0;
            number = (ushort)Texts.Count;
            Texts.Add(text);
            Numbers[text] = number;
            return number;
        }
    }

    public static string Text(ushort number)
    {
        lock (Gate) return Texts[number];
    }
}
