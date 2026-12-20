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

    private readonly UiColor _foreground;
    private readonly UiColor _background;
    private readonly StyleFlags _flags;
    private readonly ushort _link;

    private UiStyle(UiColor foreground, UiColor background, StyleFlags flags, ushort link)
    {
        _foreground = foreground;
        _background = background;
        _flags = flags;
        _link = link;
    }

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
    }

    /// <summary>A color alone is a style: <c>UiStyle warm = UiColor.Orange;</c></summary>
    public static implicit operator UiStyle(UiColor color) => default(UiStyle).Color(color);

    /// <summary>Returns a copy with this text color. A color name or "#ff8800" works too.</summary>
    public UiStyle Color(UiColor color) => new(color, _background, _flags, _link);

    /// <summary>Returns a copy with this background color.</summary>
    public UiStyle On(UiColor color) => new(_foreground, color, _flags, _link);

    /// <summary>Returns a bold copy.</summary>
    public UiStyle Bold() => SetFlag(StyleFlags.Bold, true);

    /// <summary>Returns a faint copy.</summary>
    public UiStyle Dim() => SetFlag(StyleFlags.Dim, true);

    /// <summary>Returns an italic copy.</summary>
    public UiStyle Italic() => SetFlag(StyleFlags.Italic, true);

    /// <summary>Returns an underlined copy.</summary>
    public UiStyle Underline() => SetFlag(StyleFlags.Underline, true);

    /// <summary>Returns a struck-out copy.</summary>
    public UiStyle Strike() => SetFlag(StyleFlags.Strike, true);

    /// <summary>Returns a copy with text and background color swapped.</summary>
    public UiStyle Reverse() => SetFlag(StyleFlags.Reverse, true);

    /// <summary>
    /// Returns a copy that opens this address or this file on a click, in terminals that support links. A program can have
    /// 65,535 different addresses; a text with a later one has no link.
    /// </summary>
    public UiStyle Link(string? address) => new(_foreground, _background, _flags, StyleLinks.IdOf(address));

    /// <summary>The address that a click opens, or null.</summary>
    public string? LinkAddress => StyleLinks.AddressOf(_link);

    internal ushort LinkId => _link;

    /// <summary>The same look without the link.</summary>
    internal UiStyle WithoutLink => new(_foreground, _background, _flags, 0);

    /// <summary>This style on top of another one: what this style does not set comes from <paramref name="under"/>.</summary>
    public UiStyle Over(UiStyle under) => new(
        _foreground.Kind == ColorKind.None ? under._foreground : _foreground,
        _background.Kind == ColorKind.None ? under._background : _background,
        _flags | under._flags,
        _link == 0 ? under._link : _link);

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

    /// <summary>Whether text is struck out.</summary>
    public bool IsStrike => (_flags & StyleFlags.Strike) != 0;

    /// <summary>Whether text blinks.</summary>
    public bool IsBlink => (_flags & StyleFlags.Blink) != 0;

    /// <summary>Whether the cursor of the user stands here.</summary>
    internal bool IsCaret => (_flags & StyleFlags.Caret) != 0;

    /// <summary>Returns a copy with a new foreground color.</summary>
    public UiStyle WithForeground(UiColor color) => new(color, _background, _flags, _link);

    /// <summary>Returns a copy with a new background color.</summary>
    public UiStyle WithBackground(UiColor color) => new(_foreground, color, _flags, _link);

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

    /// <summary>Returns a copy with strikethrough turned on or off.</summary>
    public UiStyle WithStrike(bool strike = true) => SetFlag(StyleFlags.Strike, strike);

    /// <summary>Returns a copy with blinking turned on or off.</summary>
    public UiStyle WithBlink(bool blink = true) => SetFlag(StyleFlags.Blink, blink);

    /// <summary>Returns a copy with or without the mark for the cursor of the user.</summary>
    internal UiStyle WithCaret(bool caret) => SetFlag(StyleFlags.Caret, caret);

    private UiStyle SetFlag(StyleFlags flag, bool on) =>
        new(_foreground, _background, on ? _flags | flag : _flags & ~flag, _link);

    /// <summary>
    /// Maps both colors to <paramref name="mode"/>. Bold is dropped in None mode;
    /// colors in unsupported modes are down-converted by <see cref="UiColor.Adapt"/>.
    /// </summary>
    public UiStyle Adapt(ColorMode mode)
    {
        if (mode == ColorMode.None)
            return new UiStyle(UiColor.None, UiColor.None, _flags & ~StyleFlags.Bold, 0);

        return new UiStyle(_foreground.Adapt(mode), _background.Adapt(mode), _flags, _link);
    }

    /// <summary>Whether this style has no color and no effects (plain terminal default).</summary>
    public bool IsEmpty => this == default;

    /// <inheritdoc/>
    public bool Equals(UiStyle other) =>
        _foreground == other._foreground && _background == other._background && _flags == other._flags && _link == other._link;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => obj is UiStyle other && Equals(other);

    /// <inheritdoc/>
    public override int GetHashCode() => (int)((_foreground.Packed * 0x9E3779B1) ^ (_background.Packed * 0x85EBCA77) ^ ((uint)_flags << 16 | _link) * 0xC2B2AE3D);

    /// <summary>True when both are the same.</summary>
    public static bool operator ==(UiStyle left, UiStyle right) => left.Equals(right);

    /// <summary>True when they are different.</summary>
    public static bool operator !=(UiStyle left, UiStyle right) => !left.Equals(right);
}

/// <summary>The addresses of links. A style keeps only a small number, so cells stay small.</summary>
internal static class StyleLinks
{
    private static readonly Lock Gate = new();
    private static readonly Dictionary<string, ushort> Ids = [];
    private static volatile string[] _addresses = new string[64]; // others read it without the lock
    private static int _count = 1; // 0 is no link

    public static ushort IdOf(string? address)
    {
        if (string.IsNullOrEmpty(address)) return 0;
        lock (Gate)
        {
            if (Ids.TryGetValue(address, out ushort id)) return id;
            if (LinkAddress.Of(address) is not { } clean) return 0;
            if (_count > ushort.MaxValue) return Ids.GetValueOrDefault(clean); // the text stays, without a new link
            if (clean != address) return Ids[address] = IdOf(clean);
            if (_count == _addresses.Length)
            {
                string[] more = new string[_count * 2];
                _addresses.CopyTo(more, 0);
                _addresses = more;
            }

            id = (ushort)_count++;
            _addresses[id] = address;
            Ids[address] = id;
            return id;
        }
    }

    public static string? AddressOf(ushort id) => id == 0 ? null : _addresses[id];

    /// <summary>
    /// The code that begins this link, or ends the last one. The same address always has the same id, so a terminal knows that
    /// the rows of a wrapped link belong together.
    /// </summary>
    public static string CodeOf(ushort id)
    {
        if (id == 0) return "\x1b]8;;\x1b\\";
        string address = _addresses[id];
        uint hash = 2166136261;
        foreach (char c in address) hash = (hash ^ c) * 16777619;
        return $"\x1b]8;id={hash:x8};{address}\x1b\\";
    }
}
