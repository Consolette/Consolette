namespace Consolette.Style;

/// <summary>How colors are encoded in a <see cref="UiColor"/>.</summary>
public enum ColorKind : byte
{
    None = 0,
    Ansi16 = 1,
    Ansi256 = 2,
    Rgb = 3,
}

/// <summary>
/// A terminal color: one of the 16 ANSI colors, a 256-color palette entry, or a 24-bit RGB value.
/// <see cref="None"/> means "terminal default".
/// </summary>
public readonly struct UiColor : IEquatable<UiColor>
{
    private readonly ColorKind _kind;
    private readonly byte _index;   // ANSI16 (0-15) or ANSI256 (0-255)
    private readonly byte _r;
    private readonly byte _g;
    private readonly byte _b;

    private UiColor(ColorKind kind, byte index, byte r = 0, byte g = 0, byte b = 0)
    {
        _kind = kind;
        _index = index;
        _r = r;
        _g = g;
        _b = b;
    }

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
    public static UiColor Rgb(byte r, byte g, byte b) => new(ColorKind.Rgb, 0, r, g, b);

    /// <summary>Equality operator .</summary>
    public static bool operator ==(UiColor left, UiColor right) => left.Equals(right);

    /// <summary>Inequality operator.</summary>
    public static bool operator !=(UiColor left, UiColor right) => !left.Equals(right);

    /// <summary>A 24-bit true color from <paramref name="hex"/> (RRGGBB or #RRGGBB).</summary>
    public static UiColor FromHex(string hex)
    {
        ArgumentNullException.ThrowIfNull(hex);
        if (hex.StartsWith('#')) hex = hex[1..];
        if (hex.Length != 6) throw new FormatException($"'{hex}' is not a valid color. Expected RRGGBB or #RRGGBB.");
        try
        {
            byte r = Convert.ToByte(hex[..2], 16);
            byte g = Convert.ToByte(hex[2..4], 16);
            byte b = Convert.ToByte(hex[4..6], 16);
            return Rgb(r, g, b);
        }
        catch (FormatException e)
        {
            throw new FormatException($"'{hex}' is not a valid color. Expected RRGGBB or #RRGGBB.", e);
        }
    }

    /// <summary>How this color is encoded.</summary>
    public ColorKind Kind => _kind;

    /// <summary>The palette index when <see cref="Kind"/> is Ansi16 or Ansi256.</summary>
    public byte Index => _index;

    /// <summary>The red component when <see cref="Kind"/> is Rgb.</summary>
    public byte R => _r;

    /// <summary>The green component when <see cref="Kind"/> is Rgb.</summary>
    public byte G => _g;

    /// <summary>The blue component when <see cref="Kind"/> is Rgb.</summary>
    public byte B => _b;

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
            ColorMode.Ansi256 => _kind == ColorKind.Rgb ? ToAnsi256() : this,
            ColorMode.TrueColor => this,
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };
    }

    private UiColor ToAnsi16()
    {
        return _kind switch
        {
            ColorKind.None => None,
            ColorKind.Ansi16 => this,
            ColorKind.Ansi256 => new UiColor(ColorKind.Ansi16, (byte)(Ansi256ToAnsi16[_index])),
            ColorKind.Rgb => new UiColor(ColorKind.Ansi16, (byte)NearestAnsi16(_r, _g, _b)),
            _ => None,
        };
    }

    private UiColor ToAnsi256()
    {
        return _kind switch
        {
            ColorKind.None => None,
            ColorKind.Ansi16 => this,
            ColorKind.Ansi256 => this,
            ColorKind.Rgb => new UiColor(ColorKind.Ansi256, (byte)(16 + Ansi256Cube(_r, _g, _b))),
            _ => None,
        };
    }

    public bool Equals(UiColor other) =>
        _kind == other._kind && _index == other._index && _r == other._r && _g == other._g && _b == other._b;

    public override bool Equals(object? obj) => obj is UiColor other && Equals(other);

    public override int GetHashCode() => HashCode.Combine((int)_kind, _index, _r, _g, _b);

    public override string ToString() => _kind switch
    {
        ColorKind.None => "none",
        ColorKind.Ansi16 => $"ansi16:{_index}",
        ColorKind.Ansi256 => $"ansi256:{_index}",
        ColorKind.Rgb => $"#{_r:x2}{_g:x2}{_b:x2}",
        _ => "?",
    };

    // 6x6x6 color cube, indices 16-232 of the xterm palette.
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