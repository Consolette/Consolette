using System.Globalization;

namespace Consolette;

/// <summary>How colors are encoded in a <see cref="UiColor"/>.</summary>
public enum ColorKind : byte
{
    /// <summary>No color: what the terminal has.</summary>
    None = 0,

    /// <summary>One of the 16 basic colors of the terminal.</summary>
    Ansi16 = 1,

    /// <summary>One of the 256 fixed colors.</summary>
    Ansi256 = 2,

    /// <summary>Any color from red, green and blue.</summary>
    Rgb = 3,
}

/// <summary>
/// A terminal color: one of the 16 ANSI colors, a 256-color palette entry, or a 24-bit RGB value.
/// <see cref="None"/> means "terminal default".
/// </summary>
public readonly struct UiColor : IEquatable<UiColor>
{
    // The kind in the highest byte, then red, green and blue, or the number in the palette in the lowest byte. One number
    // makes cells small and quick to compare.
    private readonly uint _packed;

    private UiColor(uint packed) => _packed = packed;

    private UiColor(ColorKind kind, byte index) => _packed = (uint)kind << 24 | index;

    private UiColor(byte r, byte g, byte b) => _packed = (uint)ColorKind.Rgb << 24 | (uint)r << 16 | (uint)g << 8 | b;

    /// <summary>The kind and the color in 26 bits. 0 is <see cref="None"/>.</summary>
    internal uint Packed => _packed;

    internal static UiColor FromPacked(uint packed) => new(packed);

    /// <summary>Terminal default color.</summary>
    public static UiColor None => default;

    /// <summary>A color from the base 16-color ANSI palette (0-15).</summary>
    public static UiColor Ansi16(byte index)
    {
        if (index > 15) throw new ArgumentOutOfRangeException(nameof(index), index, "ANSI color index must be 0-15.");
        return new UiColor(ColorKind.Ansi16, index);
    }

    /// <summary>A color from the 256-color palette (0-255). Values 0-15 match the ANSI palette.</summary>
    public static UiColor Ansi256(byte index)
    {
        return new UiColor(ColorKind.Ansi256, index);
    }

    /// <summary>A 24-bit true color.</summary>
    public static UiColor Rgb(byte r, byte g, byte b) => new(r, g, b);

    /// <summary>Whether both are the same color.</summary>
    public static bool operator ==(UiColor left, UiColor right) => left.Equals(right);

    /// <summary>Inequality operator.</summary>
    public static bool operator !=(UiColor left, UiColor right) => !left.Equals(right);

    /// <summary>A 24-bit true color from <paramref name="hex"/> (RRGGBB, #RRGGBB or the short #RGB).</summary>
    public static UiColor FromHex(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);
        return TryHex(hex.StartsWith('#') ? hex[1..] : hex, out UiColor color)
            ? color
            : throw new FormatException($"'{hex}' is not a valid color. Expected RRGGBB or #RRGGBB.");
    }

    /// <summary>A color from a name ("orange"), a hex value ("#ff8800", "#f80") or a palette number ("208").</summary>
    public static UiColor Parse(string text) => TryParse(text, out UiColor color)
        ? color
        : throw new FormatException($"'{text}' is not a color. Use a name such as \"orange\", a value such as \"#ff8800\" or a number from 0 to 255.");

    /// <summary>Like <see cref="Parse"/>, but returns false instead of throwing.</summary>
    public static bool TryParse(string? text, out UiColor color)
    {
        color = None;
        if (string.IsNullOrWhiteSpace(text)) return false;
        text = text.Trim();
        if (text[0] == '#') return TryHex(text[1..], out color);
        if (byte.TryParse(text, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out byte index))
        {
            color = index < 16 ? Ansi16(index) : Ansi256(index);
            return true;
        }

        return NamedColors.TryGetValue(text, out color);
    }

    /// <summary>A color name or "#ff8800" can stand wherever a color is expected.</summary>
    public static implicit operator UiColor(string text) => Parse(text);

    private static bool TryHex(string hex, out UiColor color)
    {
        color = None;
        if (hex.Length == 3) hex = $"{hex[0]}{hex[0]}{hex[1]}{hex[1]}{hex[2]}{hex[2]}";
        if (hex.Length != 6 || !int.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out int value)) return false;
        color = Rgb((byte)(value >> 16), (byte)(value >> 8), (byte)value);
        return true;
    }

    /// <summary>The red, green and blue parts, also for palette colors (with their usual values).</summary>
    internal (byte R, byte G, byte B) ToRgb() => Kind == ColorKind.Rgb ? (R, G, B) : RgbOf(Index);

    /// <summary>
    /// A color between this one and <paramref name="other"/>: 0 is this color, 1 the other. The way between them
    /// goes through colors that look evenly spaced to the eye, so the middle never gets gray or muddy.
    /// </summary>
    public UiColor Mix(UiColor other, double amount)
    {
        if (Kind == ColorKind.None || other.Kind == ColorKind.None) return amount < 0.5 ? this : other;
        return OkLab.Mix(ToRgb(), other.ToRgb(), Math.Clamp(amount, 0, 1));
    }

    /// <summary>How this color is encoded.</summary>
    public ColorKind Kind => (ColorKind)(_packed >> 24);

    /// <summary>The palette index when <see cref="Kind"/> is Ansi16 or Ansi256.</summary>
    public byte Index => Kind == ColorKind.Rgb ? (byte)0 : (byte)_packed;

    /// <summary>The red component when <see cref="Kind"/> is Rgb.</summary>
    public byte R => (byte)(_packed >> 16);

    /// <summary>The green component when <see cref="Kind"/> is Rgb.</summary>
    public byte G => (byte)(_packed >> 8);

    /// <summary>The blue component when <see cref="Kind"/> is Rgb.</summary>
    public byte B => Kind == ColorKind.Rgb ? (byte)_packed : (byte)0;

    /// <summary>
    /// Maps this color to <paramref name="mode"/>, returning a color usable in that mode.
    /// Rgb maps to the closest Ansi256 or Ansi16 entry; Ansi256 maps to Ansi16; Ansi16 stays.
    /// </summary>
    public UiColor Adapt(ColorMode mode)
    {
        return mode switch
        {
            ColorMode.None => None,
            ColorMode.Ansi16 => ToAnsi16(),
            ColorMode.Ansi256 => Kind == ColorKind.Rgb ? ToAnsi256() : this,
            ColorMode.TrueColor => this,
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };
    }

    private UiColor ToAnsi16()
    {
        return Kind switch
        {
            ColorKind.None => None,
            ColorKind.Ansi16 => this,
            ColorKind.Ansi256 => new UiColor(ColorKind.Ansi16, (byte)(Ansi256ToAnsi16[Index])),
            ColorKind.Rgb => new UiColor(ColorKind.Ansi16, (byte)NearestAnsi16(R, G, B)),
            _ => None,
        };
    }

    private UiColor ToAnsi256()
    {
        return Kind switch
        {
            ColorKind.None => None,
            ColorKind.Ansi16 => this,
            ColorKind.Ansi256 => this,
            ColorKind.Rgb => new UiColor(ColorKind.Ansi256, (byte)NearestAnsi256(R, G, B)),
            _ => None,
        };
    }

    /// <inheritdoc/>
    public bool Equals(UiColor other) => _packed == other._packed;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is UiColor other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => (int)_packed;

    /// <summary>The color as text, for example <c>#ff8800</c>.</summary>
    public override string ToString() => Kind switch
    {
        ColorKind.None => "none",
        ColorKind.Ansi16 => $"ansi16:{Index}",
        ColorKind.Ansi256 => $"ansi256:{Index}",
        ColorKind.Rgb => $"#{R:x2}{G:x2}{B:x2}",
        _ => "?",
    };

    // The names that Parse knows. The most used ones also exist as properties.
    private static readonly Dictionary<string, UiColor> NamedColors = new(StringComparer.OrdinalIgnoreCase)
    {
        ["black"] = Rgb(0x1b, 0x1f, 0x24),
        ["white"] = Rgb(0xff, 0xff, 0xff),
        ["gray"] = Rgb(0x8b, 0x94, 0x9e),
        ["grey"] = Rgb(0x8b, 0x94, 0x9e),
        ["silver"] = Rgb(0xc9, 0xd1, 0xd9),
        ["red"] = Rgb(0xf8, 0x51, 0x49),
        ["crimson"] = Rgb(0xdc, 0x26, 0x4c),
        ["coral"] = Rgb(0xff, 0x7f, 0x6b),
        ["orange"] = Rgb(0xff, 0x9e, 0x3d),
        ["amber"] = Rgb(0xff, 0xbf, 0x3f),
        ["gold"] = Rgb(0xff, 0xd3, 0x3d),
        ["yellow"] = Rgb(0xf5, 0xe0, 0x50),
        ["lime"] = Rgb(0xa8, 0xe0, 0x3f),
        ["green"] = Rgb(0x3f, 0xb9, 0x50),
        ["mint"] = Rgb(0x7e, 0xe7, 0xb5),
        ["teal"] = Rgb(0x2d, 0xb8, 0xa8),
        ["cyan"] = Rgb(0x39, 0xc5, 0xe0),
        ["sky"] = Rgb(0x6c, 0xb6, 0xff),
        ["blue"] = Rgb(0x4c, 0x8d, 0xff),
        ["navy"] = Rgb(0x2a, 0x4b, 0x9b),
        ["indigo"] = Rgb(0x7c, 0x7c, 0xff),
        ["violet"] = Rgb(0xa3, 0x71, 0xf7),
        ["purple"] = Rgb(0xb0, 0x5c, 0xe6),
        ["lavender"] = Rgb(0xc9, 0xb6, 0xff),
        ["magenta"] = Rgb(0xe8, 0x5c, 0xd8),
        ["pink"] = Rgb(0xff, 0x7e, 0xb6),
        ["rose"] = Rgb(0xff, 0x5c, 0x8a),
        ["peach"] = Rgb(0xff, 0xb8, 0x96),
        ["brown"] = Rgb(0xa8, 0x76, 0x4e),
        ["olive"] = Rgb(0x9a, 0x9a, 0x3c),
    };

    /// <summary>Every color name that <see cref="Parse"/> knows.</summary>
    public static IReadOnlyCollection<string> Names => NamedColors.Keys;

    /// <summary>The color "black".</summary>
    public static UiColor Black => NamedColors["black"];

    /// <summary>The color "white".</summary>
    public static UiColor White => NamedColors["white"];

    /// <summary>The color "gray".</summary>
    public static UiColor Gray => NamedColors["gray"];

    /// <summary>The color "red".</summary>
    public static UiColor Red => NamedColors["red"];

    /// <summary>The color "coral".</summary>
    public static UiColor Coral => NamedColors["coral"];

    /// <summary>The color "orange".</summary>
    public static UiColor Orange => NamedColors["orange"];

    /// <summary>The color "amber".</summary>
    public static UiColor Amber => NamedColors["amber"];

    /// <summary>The color "gold".</summary>
    public static UiColor Gold => NamedColors["gold"];

    /// <summary>The color "yellow".</summary>
    public static UiColor Yellow => NamedColors["yellow"];

    /// <summary>The color "lime".</summary>
    public static UiColor Lime => NamedColors["lime"];

    /// <summary>The color "green".</summary>
    public static UiColor Green => NamedColors["green"];

    /// <summary>The color "mint".</summary>
    public static UiColor Mint => NamedColors["mint"];

    /// <summary>The color "teal".</summary>
    public static UiColor Teal => NamedColors["teal"];

    /// <summary>The color "cyan".</summary>
    public static UiColor Cyan => NamedColors["cyan"];

    /// <summary>The color "sky".</summary>
    public static UiColor Sky => NamedColors["sky"];

    /// <summary>The color "blue".</summary>
    public static UiColor Blue => NamedColors["blue"];

    /// <summary>The color "indigo".</summary>
    public static UiColor Indigo => NamedColors["indigo"];

    /// <summary>The color "violet".</summary>
    public static UiColor Violet => NamedColors["violet"];

    /// <summary>The color "purple".</summary>
    public static UiColor Purple => NamedColors["purple"];

    /// <summary>The color "magenta".</summary>
    public static UiColor Magenta => NamedColors["magenta"];

    /// <summary>The color "pink".</summary>
    public static UiColor Pink => NamedColors["pink"];

    /// <summary>The color "rose".</summary>
    public static UiColor Rose => NamedColors["rose"];

    /// <summary>The color "brown".</summary>
    public static UiColor Brown => NamedColors["brown"];

    /// <summary>The closest color of the cube (16-231) or, when it is closer, of the 24 grays (232-255).</summary>
    private static int NearestAnsi256(byte r, byte g, byte b)
    {
        int cube = 16 + Ansi256Cube(r, g, b), gray = 232 + Math.Min((Math.Max(r + g + b, 24) - 9) / 30, 23);
        return Distance(gray) < Distance(cube) ? gray : cube;

        int Distance(int index)
        {
            var (pr, pg, pb) = RgbOf(index);
            return (r - pr) * (r - pr) + (g - pg) * (g - pg) + (b - pb) * (b - pb);
        }
    }

    // 6x6x6 color cube, indices 16-231 of the xterm palette.
    private static int Ansi256Cube(byte r, byte g, byte b)
    {
        // xterm 6x6x6 cube levels are 0, 95, 135, 175, 215, 255.
        static int Level(byte v) => v switch
        {
            < 48 => 0,
            < 115 => 1,
            < 155 => 2,
            < 195 => 3,
            < 235 => 4,
            _ => 5,
        };

        return 36 * Level(r) + 6 * Level(g) + Level(b);
    }

    // Nearest entry of the base palette, computed with squared Euclidean distance over
    // approximate palette RGB values.
    private static readonly (byte R, byte G, byte B)[] AnsiPalette =
    [
        (0, 0, 0), (128, 0, 0), (0, 128, 0), (128, 128, 0),
        (0, 0, 128), (128, 0, 128), (0, 128, 128), (192, 192, 192),
        (128, 128, 128), (255, 0, 0), (0, 255, 0), (255, 255, 0),
        (0, 0, 255), (255, 0, 255), (0, 255, 255), (255, 255, 255),
    ];

    // Mapping of the 240 extended palette entries to the nearest base color (approximation:
    // grays and darks -> black/gray, saturated colors -> matching base hue).
    private static readonly byte[] Ansi256ToAnsi16 = BuildExtendedMapping();

    private static byte[] BuildExtendedMapping()
    {
        var map = new byte[256];
        for (int i = 0; i < 256; i++)
        {
            map[i] = i < 16 ? (byte)i : (byte)NearestAnsi16(Palette256R(i), Palette256G(i), Palette256B(i));
        }

        return map;
    }

    private static int NearestAnsi16(byte r, byte g, byte b)
    {
        int best = 0;
        int bestDist = int.MaxValue;
        for (int i = 0; i < 16; i++)
        {
            var (pr, pg, pb) = AnsiPalette[i];
            int dr = r - pr, dg = g - pg, db = b - pb;
            int dist = dr * dr + dg * dg + db * db;
            if (dist < bestDist)
            {
                bestDist = dist;
                best = i;
            }
        }

        return best;
    }

    // Approximate RGB of xterm palette entries 0-255 (grayscale ramp + cube; close enough for mapping).
    private static byte Palette256R(int i) => RgbOf(i).R;
    private static byte Palette256G(int i) => RgbOf(i).G;
    private static byte Palette256B(int i) => RgbOf(i).B;

    private static (byte R, byte G, byte B) RgbOf(int i)
    {
        if (i < 16) return AnsiPalette[i];
        if (i < 232)
        {
            int c = i - 16;
            static byte L(int v) => (byte)(v == 0 ? 0 : v == 1 ? 95 : 135 + (v - 2) * 40);
            return (L(c / 36), L((c / 6) % 6), L(c % 6));
        }

        byte gray = (byte)(8 + (i - 232) * 10);
        return (gray, gray, gray);
    }
}
