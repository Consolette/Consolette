using System.Globalization;
using System.Text;

namespace Consolette;

/// <summary>
/// Computes how many terminal columns a character or a grapheme cluster occupies.
/// Handles East Asian wide characters (width 2), combining marks (width 0),
/// emoji including ZWJ sequences (width 2) and variation selectors.
/// </summary>
public static class CharacterWidth
{
    // Sorted, non-overlapping half-open ranges [start, end) of characters with display width 2.
    private static readonly (int Start, int End)[] WideRanges =
    [
        (0x1100, 0x1160),   // Hangul Jamo initial consonants
        (0x231A, 0x231C),   // watch, hourglass
        (0x2329, 0x232B),   // angle brackets
        // Emoji among the older symbols that are always shown in color: ⏩ ⏰ ☔ ⚡ ✅ ❌ ⭐ and others.
        (0x23E9, 0x23ED), (0x23F0, 0x23F1), (0x23F3, 0x23F4), (0x25FD, 0x25FF), (0x2614, 0x2616),
        (0x2648, 0x2654), (0x267F, 0x2680), (0x2693, 0x2694), (0x26A1, 0x26A2), (0x26AA, 0x26AC),
        (0x26BD, 0x26BF), (0x26C4, 0x26C6), (0x26CE, 0x26CF), (0x26D4, 0x26D5), (0x26EA, 0x26EB), (0x26F2, 0x26F4),
        (0x26F5, 0x26F6), (0x26FA, 0x26FB), (0x26FD, 0x26FE), (0x2705, 0x2706), (0x270A, 0x270C), (0x2728, 0x2729),
        (0x274C, 0x274D), (0x274E, 0x274F), (0x2753, 0x2756), (0x2757, 0x2758), (0x2795, 0x2798), (0x27B0, 0x27B1),
        (0x27BF, 0x27C0), (0x2B1B, 0x2B1D), (0x2B50, 0x2B51), (0x2B55, 0x2B56),
        (0x2E80, 0x303F),   // CJK radicals, kangxi, symbols punctuation (excludes 0x3040)
        (0x3041, 0x33FF),   // Hiragana .. CJK compatibility
        (0x3400, 0x4DBF),   // CJK ext A
        (0x4E00, 0xA48C),   // CJK unified .. Yi radicals (excludes narrow Yi syllables gap is fine)
        (0xA960, 0xA97C),   // Hangul Jamo extended-A
        (0xAC00, 0xD7A4),   // Hangul syllables
        (0xF900, 0xFAFF),   // CJK compatibility ideographs
        (0xFE10, 0xFE1A),   // vertical forms
        (0xFE30, 0xFE53),   // CJK compatibility forms (small form variants)
        (0xFE54, 0xFE67),   // small form variants (narrow, but harmless as 2 in compat context)
        (0xFF00, 0xFF61),   // fullwidth forms
        (0xFFE0, 0xFFE7),   // fullwidth signs
        (0x16FE0, 0x16FE4), // Tangut etc.
        (0x17000, 0x18CDFF),// Tangut, Nushu
        (0x1B000, 0x1B2FF), // Kana supplements
        (0x1F004, 0x1F005),
        (0x1F0CF, 0x1F0D0),
        (0x1F18E, 0x1F190),
        (0x1F191, 0x1F19B),
        (0x1F1E6, 0x1F200), // regional indicators
        (0x1F202, 0x1F250),
        (0x1F260, 0x1F266),
        (0x1F300, 0x1F650), // misc symbols, pictographs, emoticons
        (0x1F680, 0x1F6FF), // transport and map symbols
        (0x1F774, 0x1F77F),
        (0x1F7D5, 0x1F7FF),
        (0x1F900, 0x1FAFF), // supplemental symbols, extended-A
        (0x20000, 0x3FFFD), // CJK ext B..
    ];

    /// <summary>Display width in terminal columns of a string, computed per grapheme cluster.</summary>
    public static int Width(string text)
    {
        if (string.IsNullOrEmpty(text)) return 0;

        // Fast path: one column for every character.
        if (IsSimple(text)) return text.Length;

        int total = 0;
        for (int i = 0; i < text.Length; i += NextCluster(text.AsSpan(i), out int width), total += width)
        {
        }

        return total;
    }

    /// <summary>
    /// The number of <c>char</c>s of the first visible character of the text, with its accents, joiners and
    /// variation selectors, and its width in columns.
    /// </summary>
    internal static int NextCluster(ReadOnlySpan<char> text, out int width)
    {
        Rune.DecodeFromUtf16(text, out Rune first, out int used);
        width = Width(first);
        if (used >= text.Length || text[used] < 0x300) return used;
        int length = StringInfo.GetNextTextElementLength(text);
        if (length <= used) return used;

        // One picture made of several emoji takes two columns. Letters with marks keep the width of the letters.
        bool picture = false;
        int sum = 0;
        foreach (Rune rune in text[..length].EnumerateRunes())
        {
            sum += Width(rune);
            picture |= rune.Value is 0xFE0F or 0x20E3 or (>= 0x1F1E6 and <= 0x1F1FF) or (>= 0x1F3FB and <= 0x1F3FF)
                || (rune.Value == 0x200D && first.Value >= 0x2000);
        }

        width = picture ? 2 : sum;
        return length;
    }

    /// <summary>
    /// Fills <paramref name="dest"/> with the display width of every string in
    /// <paramref name="texts"/>, without per-string allocations for ASCII input.
    /// </summary>
    public static void Widths(ReadOnlySpan<string> texts, Span<int> dest)
    {
        for (int i = 0; i < texts.Length && i < dest.Length; i++)
        {
            dest[i] = Width(texts[i]);
        }
    }

    /// <summary>
    /// True when every character takes one column and stands alone: letters of Europe, lines, blocks and most signs. A text with
    /// marks that join the character before them is not simple, so it takes the slow way.
    /// </summary>
    internal static bool IsSimple(ReadOnlySpan<char> text)
    {
        int other = text.IndexOfAnyExceptInRange(' ', '~');
        if (other < 0) return true;
        foreach (char c in text[other..])
        {
            if ((SimpleCharacters[c >> 6] >> (c & 63) & 1) == 0) return false;
        }

        return true;
    }

    // One bit for every character of the first plane.
    private static readonly ulong[] SimpleCharacters = MakeSimpleCharacters();

    private static ulong[] MakeSimpleCharacters()
    {
        ReadOnlySpan<(int First, int Last)> blocks =
        [
            (0x20, 0x7E), (0xA1, 0xAC), (0xAE, 0x2FF),    // Latin
            (0x370, 0x482), (0x48A, 0x52F),               // Greek, Cyrillic
            (0x2010, 0x2027), (0x2030, 0x205E), (0x2070, 0x209C), (0x20A0, 0x20C0), // punctuation, small numbers, money
            (0x2100, 0x27BF), (0x2800, 0x28FF), (0x2900, 0x2BFF), // arrows, lines, blocks, signs, dots
            (0xE0A0, 0xE0D7),                             // signs of a prompt
        ];
        var bits = new ulong[1024];
        foreach ((int first, int last) in blocks)
        {
            for (int c = first; c <= last; c++)
            {
                if (!IsWide(c) && !IsZeroWidth(c)) bits[c >> 6] |= 1UL << (c & 63);
            }
        }

        return bits;
    }

    /// <summary>Width of a single rune in terminal columns: 0, 1 or 2.</summary>
    public static int Width(Rune rune)
    {
        int cp = rune.Value;

        if (cp == 0) return 1;
        if (cp < 32 || (cp >= 0x7F && cp < 0xA0)) return 0; // control characters
        if (IsZeroWidth(cp)) return 0;
        if (IsWide(cp)) return 2;
        return 1;
    }

    /// <summary>
    /// Width of a grapheme cluster starting at <paramref name="start"/> in <paramref name="runes"/>.
    /// Returns the number of terminal columns the cluster occupies and how many runes it contains
    /// via <paramref name="runeCount"/>.
    /// </summary>
    public static int ClusterWidth(ReadOnlySpan<Rune> runes, out int runeCount)
    {
        runeCount = 0;
        if (runes.Length == 0) return 0;

        int baseWidth = 0;
        bool emojiForced = false;
        int i = 0;

        while (i < runes.Length)
        {
            int cp = runes[i].Value;

            if (IsZeroWidth(cp))
            {
                // Variation selector-16 upgrades the previous base to emoji presentation (width 2).
                if (cp is 0xFE0F && baseWidth == 1) emojiForced = true;
                runeCount++;
                i++;
                continue;
            }

            if (i == 0)
            {
                baseWidth = Width(runes[i]);
                runeCount++;
                i++;
                continue;
            }

            // ZWJ sequence: consume the joiner and the next base as part of this cluster.
            if (cp == 0x200D && runeCount > 0)
            {
                runeCount++;
                i++;
                if (i < runes.Length)
                {
                    runeCount++;
                    i++;
                }

                continue;
            }

            // Extenders (combining marks, VS, tags, keycap) join the cluster.
            if (IsExtender(cp) && !IsRegional(cp))
            {
                runeCount++;
                i++;
                continue;
            }

            // Two regional indicators form one flag cluster; a lone one stands alone.
            if (IsRegional(cp) && runeCount == 1 && IsRegional(runes[0].Value))
            {
                runeCount++;
                i++;
                continue;
            }

            break; // next cluster starts here
        }

        if (emojiForced) baseWidth = Math.Max(baseWidth, 2);
        return baseWidth;
    }

    private static bool IsZeroWidth(int cp)
    {
        if (cp is 0x00AD or 0x200B or 0x200E or 0x200F) return true;
        // ZWJ and ZWNJ are Cf (Format) but must stay visible to cluster logic.
        if (cp is 0x200D or 0x200C) return false;
        if (cp is >= 0xFE00 and <= 0xFE0F) return true;      // variation selectors
        if (cp is >= 0xFE20 and <= 0xFE2F) return true;      // combining half marks
        if (cp is >= 0x1160 and <= 0x11FF) return true;      // Hangul vowels and final consonants join the first letter
        if (cp is >= 0xE0100 and <= 0xE01EF) return true;    // variation selectors supplement

        // Combining marks (Mn/Me) from the built-in Unicode tables — no ICU needed.
        if (cp <= 0xFFFF)
        {
            UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory((char)cp);
            return category is UnicodeCategory.NonSpacingMark or UnicodeCategory.EnclosingMark or UnicodeCategory.Format;
        }

        return false;
    }

    private static bool IsExtender(int cp)
    {
        if (IsZeroWidth(cp)) return true;
        if (cp is >= 0xE0020 and <= 0xE007F) return true;   // variation selectors supplement
        if (cp is >= 0x1F3FB and <= 0x1F3FF) return true;   // skin tone modifiers
        if (cp is >= 0x1F1E6 and <= 0x1F1FF) return true;   // regional indicators
        if (cp is 0x20E3 or 0x200D or 0x200C) return true;  // keycap, ZWJ, ZWNJ
        return false;
    }

    private static bool IsRegional(int cp) => cp is >= 0x1F1E6 and <= 0x1F1FF;

    private static bool IsWide(int cp)
    {
        int lo = 0, hi = WideRanges.Length - 1;
        while (lo <= hi)
        {
            int mid = (lo + hi) / 2;
            var (start, end) = WideRanges[mid];
            if (cp < start) hi = mid - 1;
            else if (cp >= end) lo = mid + 1;
            else return true;
        }

        return false;
    }
}
