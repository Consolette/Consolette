namespace Consolette.Style;

/// <summary>
/// An immutable text style: foreground, background, bold, dim, italic, underline and overline.
/// The default value is "terminal default colors, no effects".
/// </summary>
public readonly struct UiStyle : IEquatable<UiStyle>
{
    /// <summary>Terminal default, no effects.</summary>
    public static readonly UiStyle Plain = default;

    private readonly UiColor _foreground;
    private readonly UiColor _background;
    private readonly StyleFlags _flags;

    private UiStyle(UiColor foreground, UiColor background, StyleFlags flags)
    {
        _foreground = foreground;
        _background = background;
        _flags = flags;
    }

    [Flags]
    internal enum StyleFlags : byte
    {
        None = 0,
        Bold = 1,
        Dim = 2,
        Italic = 4,
        Underline = 8,
        Overline = 16,
        Reverse = 32,
    }

    /// <summary>Foreground color, or <see cref="UiColor.None"/> for terminal default.</summary>
    public UiColor Foreground => _foreground;

    /// <summary>Background color, or <see cref="UiColor.None"/> for terminal default.</summary>
    public UiColor Background => _background;

    /// <summary>Whether text is bold.</summary>
    public bool IsBold => (_flags & StyleFlags.Bold) != 0;

    /// <summary>Whether text is dim (faint).</summary>
    public bool IsDim => (_flags & StyleFlags.Dim) != 0;

    /// <summary>Whether text is italic.</summary>
    public bool IsItalic => (_flags & StyleFlags.Italic) != 0;

    /// <summary>Whether text is underlined.</summary>
    public bool IsUnderline => (_flags & StyleFlags.Underline) != 0;

    /// <summary>Whether text has an overline.</summary>
    public bool IsOverline => (_flags & StyleFlags.Overline) != 0;

    /// <summary>Whether foreground and background are swapped.</summary>
    public bool IsReverse => (_flags & StyleFlags.Reverse) != 0;

    /// <summary>Returns a copy with a new foreground color.</summary>
    public UiStyle WithForeground(UiColor color) => new(color, _background, _flags);

    /// <summary>Returns a copy with a new background color.</summary>
    public UiStyle WithBackground(UiColor color) => new(_foreground, color, _flags);

    /// <summary>Returns a copy with bold turned on or off.</summary>
    public UiStyle WithBold(bool bold = true) => SetFlag(StyleFlags.Bold, bold);

    /// <summary>Returns a copy with dim turned on or off.</summary>
    public UiStyle WithDim(bool dim = true) => SetFlag(StyleFlags.Dim, dim);

    /// <summary>Returns a copy with italic turned on or off.</summary>
    public UiStyle WithItalic(bool italic = true) => SetFlag(StyleFlags.Italic, italic);

    /// <summary>Returns a copy with underline turned on or off.</summary>
    public UiStyle WithUnderline(bool underline = true) => SetFlag(StyleFlags.Underline, underline);

    /// <summary>Returns a copy with overline turned on or off.</summary>
    public UiStyle WithOverline(bool overline = true) => SetFlag(StyleFlags.Overline, overline);

    /// <summary>Returns a copy with reverse video turned on or off.</summary>
    public UiStyle WithReverse(bool reverse = true) => SetFlag(StyleFlags.Reverse, reverse);

    private UiStyle SetFlag(StyleFlags flag, bool on) =>
        new(_foreground, _background, on ? _flags | flag : _flags & ~flag);

    /// <summary>
    /// Maps both colors to <paramref name="mode"/>. Bold is dropped in None mode;
    /// colors in unsupported modes are down-converted by <see cref="UiColor.Adapt"/>.
    /// </summary>
    public UiStyle Adapt(ColorMode mode)
    {
        if (mode == ColorMode.None)
            return new UiStyle(UiColor.None, UiColor.None, _flags & ~StyleFlags.Bold);

        return new UiStyle(_foreground.Adapt(mode), _background.Adapt(mode), _flags);
    }

    /// <summary>Whether this style has no color and no effects (plain terminal default).</summary>
    public bool IsEmpty => _foreground.Kind == ColorKind.None
        && _background.Kind == ColorKind.None
        && _flags == StyleFlags.None;

    public bool Equals(UiStyle other) =>
        _foreground.Equals(other._foreground)
        && _background.Equals(other._background)
        && _flags == other._flags;

    public override bool Equals(object? obj) => obj is UiStyle other && Equals(other);

    public override int GetHashCode() => HashCode.Combine(_foreground, _background, (int)_flags);

    public static bool operator ==(UiStyle left, UiStyle right) => left.Equals(right);

    public static bool operator !=(UiStyle left, UiStyle right) => !left.Equals(right);
}