
namespace Consolette.Rendering;

/// <summary>
/// The complete SGR escape sequence (CSI ... m) for a style in a color mode,
/// including the leading ESC and trailing 'm'. Instances are created per style/mode
/// pair and reused; the reset sequence is shared.
/// </summary>
public sealed class StyleSequence
{
    internal static readonly StyleSequence Reset = new("\x1b[0m");

    private readonly string _sequence;
    private readonly byte[] _utf8;

    private StyleSequence(string sequence)
    {
        _sequence = sequence;
        _utf8 = System.Text.Encoding.UTF8.GetBytes(sequence);
    }

    /// <summary>The full escape sequence including ESC and trailing 'm'.</summary>
    public string Sequence => _sequence;

    internal ReadOnlySpan<byte> Utf8 => _utf8;

    /// <summary>Returns the sequence for a style in a color mode (never null).</summary>
    public static StyleSequence For(UiStyle style, ColorMode mode)
    {
        style = style.WithoutLink; // a link has codes of its own
        if (style.IsEmpty) return Reset;
        uint hash = (uint)style.GetHashCode();
        ref Entry? place = ref Recent[((hash ^ hash >> 15) + (uint)mode) % (uint)Recent.Length];
        Entry? entry = place;
        if (entry is null || entry.Mode != mode || entry.Style != style)
            place = entry = new Entry(style, mode, new StyleSequence(Build(style.Adapt(mode))));
        return entry.Sequence;
    }

    // A screen uses a few styles again and again. An entry never changes, so threads can share the list without a lock.
    private sealed record Entry(UiStyle Style, ColorMode Mode, StyleSequence Sequence);
    private static readonly Entry?[] Recent = new Entry?[512];

    private static string Build(UiStyle style)
    {
        Span<byte> buffer = stackalloc byte[64];
        // Always start with '0' (reset): a new sequence switches off whatever
        // style the terminal currently has. `ESC[0;1;37m` = bold white, never
        // dim+bold leftovers from an earlier cell.
        int pos = 0;
        buffer[pos++] = (byte)'0';


        pos = WriteFlag(buffer, pos, style.IsBold, "1");
        pos = WriteFlag(buffer, pos, style.IsDim, "2");
        pos = WriteFlag(buffer, pos, style.IsItalic, "3");
        pos = WriteFlag(buffer, pos, style.IsUnderline, "4");
        pos = WriteFlag(buffer, pos, style.IsOverline, "53");
        pos = WriteFlag(buffer, pos, style.IsReverse, "7");
        pos = WriteFlag(buffer, pos, style.IsStrike, "9");
        pos = WriteFlag(buffer, pos, style.IsBlink, "5");

        if (style.Foreground.Kind != ColorKind.None)
            pos = AppendColor(buffer, pos, style.Foreground, foreground: true);
        if (style.Background.Kind != ColorKind.None)
            pos = AppendColor(buffer, pos, style.Background, foreground: false);

        return "\x1b[" + System.Text.Encoding.ASCII.GetString(buffer[..pos]) + "m";
    }

    private static int AppendColor(Span<byte> buffer, int pos, UiColor color, bool foreground)
    {
        if (pos > 0) buffer[pos++] = (byte)';';
        switch (color.Kind)
        {
            case ColorKind.Ansi16:
            {
                int i = color.Index;
                int code = foreground
                    ? (i < 8 ? 30 + i : 90 + i - 8)
                    : (i < 8 ? 40 + i : 100 + i - 8);
                return WriteNumber(buffer, pos, code);
            }
            case ColorKind.Ansi256:
                pos = WriteAscii(buffer, pos, foreground ? "38;5;" : "48;5;");
                return WriteNumber(buffer, pos, color.Index);
            case ColorKind.Rgb:
                pos = WriteAscii(buffer, pos, foreground ? "38;2;" : "48;2;");
                pos = WriteNumber(buffer, pos, color.R);
                buffer[pos++] = (byte)';';
                pos = WriteNumber(buffer, pos, color.G);
                buffer[pos++] = (byte)';';
                return WriteNumber(buffer, pos, color.B);
            default:
                return pos;
        }
    }

    private static int WriteFlag(Span<byte> buffer, int pos, bool on, string code)
    {
        if (!on) return pos;
        if (pos > 0) buffer[pos++] = (byte)';';
        for (int i = 0; i < code.Length; i++) buffer[pos + i] = (byte)code[i];
        return pos + code.Length;
    }

    private static int WriteAscii(Span<byte> buffer, int pos, string value)
    {
        for (int i = 0; i < value.Length; i++) buffer[pos + i] = (byte)value[i];
        return pos + value.Length;
    }

    private static int WriteNumber(Span<byte> buffer, int pos, int value)
    {
        if (value >= 100) buffer[pos++] = (byte)('0' + value / 100);
        if (value >= 10) buffer[pos++] = (byte)('0' + (value / 10) % 10);
        buffer[pos++] = (byte)('0' + value % 10);
        return pos;
    }
}
