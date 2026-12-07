using System.Globalization;
using System.Text;

namespace Consolette;

/// <summary>
/// The letters of a <see cref="Banner"/>: one of the two built-in fonts from <see cref="BannerFonts"/>, or your own
/// FIGlet font file (.flf) with <see cref="Load"/>.
/// </summary>
public sealed class BannerFont
{
    internal BannerFont(string name, int height, FigletFont? figlet = null) => (Name, Height, Figlet) = (name, height, figlet);

    /// <summary>The name of the font.</summary>
    public string Name { get; }

    /// <summary>The rows of a capital letter in the normal look.</summary>
    public int Height { get; }

    internal FigletFont? Figlet { get; }

    /// <summary>Reads a FIGlet font file.</summary>
    public static BannerFont Load(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        byte[] bytes = File.ReadAllBytes(path);
        string text;
        try
        {
            text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
        }
        catch (DecoderFallbackException)
        {
            text = Encoding.Latin1.GetString(bytes); // most of these files are older than UTF-8
        }

        return Read(text, Path.GetFileNameWithoutExtension(path));
    }

    /// <summary>Reads a FIGlet font from a text.</summary>
    public static BannerFont Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return Read(text, "Custom");
    }

    private static BannerFont Read(string text, string name)
    {
        FigletFont font = FigletFont.Parse(text);
        return new BannerFont(name, font.Height, font);
    }
}

/// <summary>The built-in fonts of a <see cref="Banner"/>. Without a choice the banner takes the largest one that fits.</summary>
public static class BannerFonts
{
    /// <summary>Letters of five rows.</summary>
    public static BannerFont Big { get; } = new("Big", 5);

    /// <summary>Letters of three rows.</summary>
    public static BannerFont Small { get; } = new("Small", 3);

    /// <summary>Every built-in font.</summary>
    public static IReadOnlyList<BannerFont> All { get; } = [Big, Small];
}

/// <summary>A font that was read from a FIGlet file: how its letters look and how they move together.</summary>
internal sealed class FigletFont
{
    public enum JoinKind
    {
        /// <summary>Every letter keeps its whole width.</summary>
        Full,

        /// <summary>Letters move until they touch.</summary>
        Close,

        /// <summary>Letters share one column when the rules of the font allow it.</summary>
        Merged,
    }

    public readonly record struct Join(JoinKind Kind, int Rules);

    private readonly Dictionary<int, string[]> _letters = [];
    private readonly Join _own;

    private FigletFont(int height, int baseline, char hardBlank, Join own) => (Height, Baseline, HardBlank, _own) = (height, baseline, hardBlank, own);

    public int Height { get; }
    public int Baseline { get; }
    public char HardBlank { get; }

    public string[]? Find(int character) => _letters.GetValueOrDefault(character);

    public Join JoinFor(BannerSpacing spacing) => spacing switch
    {
        BannerSpacing.Wide => new Join(JoinKind.Full, 0),
        BannerSpacing.Close => new Join(JoinKind.Close, 0),
        BannerSpacing.Merged => new Join(JoinKind.Merged, _own.Rules),
        _ => _own,
    };

    /// <summary>The file: one row that describes the font, a comment, then the letters in a fixed order.</summary>
    public static FigletFont Parse(string text)
    {
        string[] lines = text.TrimStart('\uFEFF').ReplaceLineEndings("\n").Split('\n');
        string[] head = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (head.Length < 6 || head[0].Length < 6 || !head[0].StartsWith("flf2", StringComparison.Ordinal))
            throw new FormatException("This is not a FIGlet font: the first line must start with \"flf2a\".");
        int height = Number(head[1], "height"), baseline = Number(head[2], "base line"), old = Number(head[4], "layout"), comment = Number(head[5], "comment");
        if (height is < 1 or > 200) throw new FormatException($"This FIGlet font has a height of {height}. It must be from 1 to 200.");
        // The newer number, when it is there, says more than the old one.
        int layout = head.Length > 7 && int.TryParse(head[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out int full) ? full : old < 0 ? 0 : old == 0 ? 64 : old + 128;
        var own = new Join((layout & 128) != 0 ? JoinKind.Merged : (layout & 64) != 0 ? JoinKind.Close : JoinKind.Full, layout & 63);
        var font = new FigletFont(height, Math.Clamp(baseline, 1, height), head[0][5], own);

        int line = 1 + Math.Max(0, comment);
        char end = line < lines.Length && lines[line].TrimEnd() is { Length: > 0 } row ? row[^1] : '@';
        // Every font has the ASCII characters, most have these seven after them.
        for (int code = 32; code < 127; code++)
        {
            if (line + height > lines.Length) throw new FormatException($"This FIGlet font ends before the letter \"{(char)code}\".");
            font._letters[code] = Letter(lines, ref line, height);
        }

        foreach (int code in "ÄÖÜäöüß")
        {
            if (line + height > lines.Length || IsTag(lines[line], end, out _)) break;
            string[] letter = Letter(lines, ref line, height);
            if (letter[0].Length > 0) font._letters[code] = letter;
        }

        // The rest has a row with the number of the character before it.
        while (line < lines.Length)
        {
            if (!IsTag(lines[line], end, out int code))
            {
                line++;
                continue;
            }

            line++;
            if (line + height > lines.Length) break;
            string[] letter = Letter(lines, ref line, height);
            if (code > 0) font._letters[code] = letter;
        }

        return font;
    }

    private static int Number(string text, string what) => int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number)
        ? number : throw new FormatException($"This is not a FIGlet font: the {what} in the first line is \"{text}\".");

    /// <summary>A row such as "0x010C  LATIN CAPITAL LETTER C WITH CARON", "196" or "-255 ...".</summary>
    private static bool IsTag(string line, char end, out int code)
    {
        code = 0;
        if (line.TrimEnd().EndsWith(end)) return false; // a row of a letter that starts with a digit
        string number = line.TrimStart().Split(' ', 2)[0];
        bool minus = number.StartsWith('-');
        if (minus) number = number[1..];
        if (number.Length == 0 || !char.IsAsciiDigit(number[0])) return false;
        try
        {
            code = number.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? Convert.ToInt32(number[2..], 16)
                : number.Length > 1 && number[0] == '0' ? Convert.ToInt32(number, 8) : int.Parse(number, NumberStyles.None, CultureInfo.InvariantCulture);
        }
        catch (Exception e) when (e is FormatException or OverflowException or ArgumentException)
        {
            return false;
        }

        if (minus) code = -code;
        return true;
    }

    private static string[] Letter(string[] lines, ref int line, int height)
    {
        var rows = new string[height];
        for (int i = 0; i < height; i++, line++)
        {
            string row = lines[line].TrimEnd();
            // The last character is the end mark. The last row of a letter has it twice.
            rows[i] = row.Length == 0 ? row : row.TrimEnd(row[^1]);
        }

        int width = rows.Max(r => r.Length);
        for (int i = 0; i < height; i++) rows[i] = rows[i].PadRight(width);
        return rows;
    }

    /// <summary>The character for two that share a column, or null when they must stay apart.</summary>
    public char? Merge(char left, char right, Join join)
    {
        if (left == ' ') return right;
        if (right == ' ') return left;
        if (join.Kind != JoinKind.Merged) return null;
        if (join.Rules == 0) return right == HardBlank ? left : right;
        if (left == HardBlank || right == HardBlank) return left == right && (join.Rules & 32) != 0 ? left : null;
        if ((join.Rules & 1) != 0 && left == right) return left;
        const string Weak = "|/\\[]{}()<>";
        if ((join.Rules & 2) != 0)
        {
            if (left == '_' && Weak.Contains(right)) return right;
            if (right == '_' && Weak.Contains(left)) return left;
        }

        int a = Weak.IndexOf(left), b = Weak.IndexOf(right);
        if (a < 0 || b < 0) return null;
        if ((join.Rules & 4) != 0)
        {
            // | is the weakest, then the pairs one after another.
            int leftRank = (a + 1) / 2, rightRank = (b + 1) / 2;
            if (leftRank != rightRank) return leftRank > rightRank ? left : right;
        }

        if ((join.Rules & 8) != 0 && a != b && (a + 1) / 2 == (b + 1) / 2 && a is >= 3 and <= 8) return '|';
        if ((join.Rules & 16) != 0)
        {
            if (left == '/' && right == '\\') return '|';
            if (left == '\\' && right == '/') return 'Y';
            if (left == '>' && right == '<') return 'X';
        }

        return null;
    }
}
