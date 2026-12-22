using System.Text;

namespace Consolette.Rendering;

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
