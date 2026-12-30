namespace Consolette;

/// <summary>
/// An immutable text style: colors, effects and a link. Build it by chaining:
/// <c>UiStyle.Plain.Color("orange").Bold().On("#202020")</c>. A color alone is a style too.
/// The default value is "terminal default colors, no effects".
/// </summary>
public readonly struct UiStyle : IEquatable<UiStyle>
{
    /// <summary>Terminal default, no effects.</summary>
    public static readonly UiStyle Plain;

    // Styles are copied with every piece of text, so a style is only one number and the link. A color needs 26 bits.
    private const int ColorBits = 26;
    private const ulong ColorMask = (1UL << ColorBits) - 1;

    private readonly ulong _look; // the text color, above it the background, above it the effects
    private readonly LinkTarget? _link;

    private UiStyle(ulong look, LinkTarget? link) => (_look, _link) = (look, link);

    internal UiStyle(UiColor foreground, UiColor background, StyleFlags flags, LinkTarget? link)
        : this(foreground.Packed | (ulong)background.Packed << ColorBits | Bits(flags), link)
    {
    }

    // There is room for twelve, and a cell has room for ten.
    [Flags]
    internal enum StyleFlags : ushort
    {
        None = 0,
        Bold = 1,
        Dim = 2,
        Italic = 4,
        Underline = 8,
        Overline = 16,
        Reverse = 32,
        Strike = 64,
        Blink = 128,

        /// <summary>Not a look but a mark: the user types here, see <see cref="Rendering.Caret"/>.</summary>
        Caret = 256,

        /// <summary>With <see cref="Caret"/>: the terminal has its own cursor here, so the character looks as it does without one.</summary>
        CaretTaken = 512,
    }

    /// <summary>A color alone is a style: <c>UiStyle warm = UiColor.Orange;</c></summary>
    public static implicit operator UiStyle(UiColor color) => default(UiStyle).Color(color);

    /// <summary>Returns a copy with this text color. A color name or "#ff8800" works too.</summary>
    public UiStyle Color(UiColor color) => new(_look & ~ColorMask | color.Packed, _link);

    /// <summary>Returns a copy with this background color.</summary>
    public UiStyle On(UiColor color) => new(_look & ~(ColorMask << ColorBits) | (ulong)color.Packed << ColorBits, _link);

    /// <summary>Returns a bold copy, or with false one that is not bold.</summary>
    public UiStyle Bold(bool on = true) => SetFlag(StyleFlags.Bold, on);

    /// <summary>Returns a faint copy.</summary>
    public UiStyle Dim(bool on = true) => SetFlag(StyleFlags.Dim, on);

    /// <summary>Returns an italic copy.</summary>
    public UiStyle Italic(bool on = true) => SetFlag(StyleFlags.Italic, on);

    /// <summary>Returns an underlined copy.</summary>
    public UiStyle Underline(bool on = true) => SetFlag(StyleFlags.Underline, on);

    /// <summary>Returns a struck-out copy.</summary>
    public UiStyle Strike(bool on = true) => SetFlag(StyleFlags.Strike, on);

    /// <summary>Returns a copy with text and background color swapped.</summary>
    public UiStyle Reverse(bool on = true) => SetFlag(StyleFlags.Reverse, on);

    /// <summary>
    /// Returns a copy that opens this address or this file on a click, in terminals that support links. A program can make as
    /// many as it wants: an address needs memory only as long as a style or a picture has it.
    /// </summary>
    public UiStyle Link(string? address) => new(_look, LinkTarget.To(address));

    /// <summary>The address that a click opens, or null.</summary>
    public string? LinkAddress => _link?.Address;

    /// <summary>The link itself, or null.</summary>
    internal LinkTarget? Target => _link;

    /// <summary>The effects as one number.</summary>
    internal StyleFlags Flags => (StyleFlags)(_look >> 2 * ColorBits);

    /// <summary>The same look with another link, or with a place to click.</summary>
    internal UiStyle WithTarget(LinkTarget? link) => new(_look, link);

    /// <summary>The same look without the link.</summary>
    internal UiStyle WithoutLink => new(_look, null);

    /// <summary>This style on top of another one: what this style does not set comes from <paramref name="under"/>.</summary>
    public UiStyle Over(UiStyle under)
    {
        ulong look = _look | under._look & ~(ColorMask << ColorBits | ColorMask); // the effects of both
        if ((_look & ColorMask) == 0) look |= under._look & ColorMask;
        if ((_look & ColorMask << ColorBits) == 0) look |= under._look & ColorMask << ColorBits;
        return new UiStyle(look, _link ?? under._link);
    }

    /// <summary>Foreground color, or <see cref="UiColor.None"/> for terminal default.</summary>
    public UiColor Foreground => UiColor.FromPacked((uint)(_look & ColorMask));

    /// <summary>Background color, or <see cref="UiColor.None"/> for terminal default.</summary>
    public UiColor Background => UiColor.FromPacked((uint)(_look >> ColorBits & ColorMask));

    /// <summary>Whether text is bold.</summary>
    public bool IsBold => Has(StyleFlags.Bold);

    /// <summary>Whether text is dim (faint).</summary>
    public bool IsDim => Has(StyleFlags.Dim);

    /// <summary>Whether text is italic.</summary>
    public bool IsItalic => Has(StyleFlags.Italic);

    /// <summary>Whether text is underlined.</summary>
    public bool IsUnderline => Has(StyleFlags.Underline);

    /// <summary>Whether text has an overline.</summary>
    public bool IsOverline => Has(StyleFlags.Overline);

    /// <summary>Whether foreground and background are swapped.</summary>
    public bool IsReverse => Has(StyleFlags.Reverse);

    /// <summary>Whether text is struck out.</summary>
    public bool IsStrike => Has(StyleFlags.Strike);

    /// <summary>Whether text blinks.</summary>
    public bool IsBlink => Has(StyleFlags.Blink);

    /// <summary>Whether the cursor of the user stands here.</summary>
    internal bool IsCaret => Has(StyleFlags.Caret);

    /// <summary>Whether the terminal draws the cursor here itself.</summary>
    internal bool IsCaretTaken => Has(StyleFlags.CaretTaken);

    /// <summary>Returns a copy with overline turned on or off.</summary>
    public UiStyle Overline(bool on = true) => SetFlag(StyleFlags.Overline, on);

    /// <summary>Returns a copy with blinking turned on or off.</summary>
    public UiStyle Blink(bool on = true) => SetFlag(StyleFlags.Blink, on);

    /// <summary>Returns a copy with or without the mark for the cursor of the user.</summary>
    internal UiStyle WithCaret(bool caret, bool taken = false) => SetFlag(StyleFlags.Caret, caret).SetFlag(StyleFlags.CaretTaken, taken);

    private static ulong Bits(StyleFlags flags) => (ulong)flags << 2 * ColorBits;

    private bool Has(StyleFlags flag) => (_look & Bits(flag)) != 0;

    private UiStyle SetFlag(StyleFlags flag, bool on) => new(on ? _look | Bits(flag) : _look & ~Bits(flag), _link);

    /// <summary>
    /// Maps both colors to <paramref name="mode"/>. Bold is dropped in None mode;
    /// colors in unsupported modes are down-converted by <see cref="UiColor.Adapt"/>.
    /// </summary>
    public UiStyle Adapt(ColorMode mode)
    {
        if (mode == ColorMode.None)
            return new UiStyle(UiColor.None, UiColor.None, Flags & ~StyleFlags.Bold, null);

        return new UiStyle(Foreground.Adapt(mode), Background.Adapt(mode), Flags, _link);
    }

    /// <summary>Whether this style has no color and no effects (plain terminal default).</summary>
    public bool IsEmpty => _look == 0 && _link is null;

    /// <inheritdoc/>
    public bool Equals(UiStyle other) => _look == other._look && ReferenceEquals(_link, other._link);

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is UiStyle other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => (int)((_look * 0x9E3779B97F4A7C15) >> 32) ^ (_link?.Number ?? 0);

    /// <summary>True when both are the same.</summary>
    public static bool operator ==(UiStyle left, UiStyle right) => left.Equals(right);

    /// <summary>True when they are different.</summary>
    public static bool operator !=(UiStyle left, UiStyle right) => !left.Equals(right);
}
