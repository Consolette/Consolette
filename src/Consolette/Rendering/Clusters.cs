using System.Collections.Concurrent;
using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// The characters that are made of several code points: flags, emoji families, letters with separate accents. A cell keeps the
/// first one and a small number for the rest, so it stays small and quick to compare. One more code point is its own number:
/// that is enough for flags, accents and colors of a skin. Only longer ones, such as families, stand in a list. A language has
/// some thousands of them, so the list stops growing by itself.
/// </summary>
internal static class Clusters
{
    private const int InList = 1 << 23, Most = 1 << 23; // a cell has 24 bits

    private static readonly ConcurrentDictionary<string, int> Numbers = new();
    private static readonly ConcurrentDictionary<string, int>.AlternateLookup<ReadOnlySpan<char>> Known = Numbers.GetAlternateLookup<ReadOnlySpan<char>>();
    private static readonly Lock Gate = new();
    private static volatile string[] _texts = new string[64]; // others read it without the lock
    private static int _count;

    /// <summary>The number of what stands behind the first code point. <paramref name="rest"/> is not empty.</summary>
    public static int Number(ReadOnlySpan<char> rest)
    {
        if (Rune.DecodeFromUtf16(rest, out Rune second, out int used) == System.Buffers.OperationStatus.Done && used == rest.Length) return second.Value;
        return Known.TryGetValue(rest, out int number) ? number : Add(rest.ToString());
    }

    /// <summary>The whole character.</summary>
    public static string Text(Rune first, int number)
    {
        Span<char> text = stackalloc char[4];
        int length = first.EncodeToUtf16(text);
        if ((number & InList) != 0) return string.Concat(text[..length], _texts[number & ~InList]);
        return new string(text[..(length + new Rune(number).EncodeToUtf16(text[length..]))]);
    }

    private static int Add(string rest)
    {
        lock (Gate)
        {
            if (Numbers.TryGetValue(rest, out int number)) return number;
            if (_count == Most) return 0;
            if (_count == _texts.Length)
            {
                string[] more = new string[_count * 2];
                _texts.CopyTo(more, 0);
                _texts = more;
            }

            _texts[_count] = rest;
            return Numbers[rest] = InList | _count++;
        }
    }
}
