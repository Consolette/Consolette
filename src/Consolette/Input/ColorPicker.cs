using System.Globalization;

namespace Consolette;

/// <summary>
/// Asks for a color and shows the real colors: <c>UiColor color = new ColorPicker("Label").Ask();</c>. There are the colors
/// with a name, the ones of the theme and a page with all hues; Tab goes to the next page. A typed name or "#ff9e3d" works
/// too. The short way is <c>UI.PickColor("Label")</c>.
/// </summary>
public sealed class ColorPicker : Prompt<ColorPicker, UiColor>
{
    /// <summary>Some colors that belong together. The page of the hues has a fixed number of columns.</summary>
    private sealed record Page(string Name, Func<UiTheme, List<(string Name, UiColor Color)>> Colors, bool IsSmooth = false);

    private const int HueColumns = 24;

    // Large pages have about this many colors in a row.
    private const int MostColumns = 10;

    private static readonly List<(string Name, UiColor Color)> Named =
        [.. UiColor.Names.Where(name => name != "grey").Select(name => (name, UiColor.Parse(name)))];

    private static readonly List<(string Name, UiColor Color)> AllHues = [.. MakeHues()];

    private readonly List<Page> _own = [];
    private readonly LineEditor _typed = new() { OneWord = true };
    private ColorPickerStyle? _look;
    private UiColor? _custom;
    private int _page, _at, _columns = MostColumns, _top;
    private bool _placed;

    /// <summary>Creates the question.</summary>
    public ColorPicker(StyledLine? label = null, IInputReader? reader = null) : base(label, reader)
    {
    }

    /// <summary>Creates a question that reads from <paramref name="reader"/>.</summary>
    public ColorPicker(IInputReader reader) : base(null, reader)
    {
    }

    // ------------------------------------------------------------------ settings

    /// <summary>Adds a page with the colors that have a name, such as "orange". Without any page there are the names, the theme and the hues.</summary>
    public ColorPicker Names() => Add(new Page("Names", _ => Named));

    /// <summary>Adds a page with the colors of the theme.</summary>
    public ColorPicker Theme() => Add(new Page("Theme", OfTheme));

    /// <summary>Adds a page with all hues, from light to dark.</summary>
    public ColorPicker Hues() => Add(new Page("Hues", _ => AllHues, IsSmooth: true));

    /// <summary>Adds a page with your own colors: <c>.Palette("Brand", "#0f766e", "#f59e0b")</c>.</summary>
    public ColorPicker Palette(string name, params UiColor[] colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        return Palette(name, colors.Select(color => (NameOf(color) ?? Hex(color), color)));
    }

    /// <summary>Adds a page with your own colors and their names.</summary>
    public ColorPicker Palette(string name, IEnumerable<(string Name, UiColor Color)> colors)
    {
        ArgumentNullException.ThrowIfNull(colors);
        List<(string Name, UiColor Color)> all = [.. colors.Select(one => (RowKit.Clean(one.Name ?? string.Empty), one.Color))];
        return all.Count == 0 ? this : Add(new Page(string.IsNullOrWhiteSpace(name) ? "Palette" : name, _ => all));
    }

    /// <summary>Applies a preset from <see cref="ColorPickerStyles"/>.</summary>
    public ColorPicker Style(ColorPickerStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private ColorPicker Add(Page page)
    {
        _own.Add(page);
        _placed = false;
        return this;
    }

    // ------------------------------------------------------------------ colors

    private static List<(string, UiColor)> OfTheme(UiTheme theme) =>
    [
        ("accent", theme.Accent), ("secondary", theme.Secondary), ("success", theme.Success), ("warning", theme.Warning), ("error", theme.Error),
        ("info", theme.Info), ("text", theme.Text), ("muted", theme.Muted), ("border", theme.Border), ("surface", theme.Surface),
    ];

    /// <summary>All around the color circle, from light to dark, and at the end a row of grays.</summary>
    private static IEnumerable<(string, UiColor)> MakeHues()
    {
        UiColor white = UiColor.Rgb(255, 255, 255), black = UiColor.Rgb(0, 0, 0);
        foreach (double light in (double[])[0.55, 0.28, 0, -0.22, -0.42, -0.6])
        {
            for (int i = 0; i < HueColumns; i++)
            {
                UiColor pure = Pure(i * 360.0 / HueColumns);
                yield return (string.Empty, light >= 0 ? pure.Mix(white, light) : pure.Mix(black, -light));
            }
        }

        for (int i = 0; i < HueColumns; i++)
        {
            byte gray = (byte)Math.Round(255 - i * 255.0 / (HueColumns - 1));
            yield return (string.Empty, UiColor.Rgb(gray, gray, gray));
        }
    }

    private static UiColor Pure(double hue)
    {
        return UiColor.Rgb(Part(0), Part(8), Part(4));

        // The usual way from hue, saturation (0.9) and lightness (0.55) to red, green and blue.
        byte Part(double n)
        {
            double k = (n + hue / 30) % 12;
            return (byte)Math.Round(255 * (0.55 - 0.9 * 0.45 * Math.Max(-1, Math.Min(Math.Min(k - 3, 9 - k), 1))));
        }
    }

    private static string Hex(UiColor color)
    {
        (byte r, byte g, byte b) = color.ToRgb();
        return UiColor.Rgb(r, g, b).ToString();
    }

    private static string? NameOf(UiColor color)
    {
        foreach ((string name, UiColor known) in Named)
        {
            if (known.ToRgb() == color.ToRgb()) return name;
        }

        return null;
    }

    private static double Distance(UiColor a, UiColor b) => OkLab.Distance(a.ToRgb(), b.ToRgb());

    // ------------------------------------------------------------------ state

    private static readonly List<Page> Standard = [.. new ColorPicker().Names().Theme().Hues()._own];

    private List<Page> Pages => _own.Count > 0 ? _own : Standard;

    private List<(string Name, UiColor Color)> Colors => Pages[_page].Colors(ThemeManager.Current);

    /// <summary>The color that is chosen now.</summary>
    public UiColor Color
    {
        get
        {
            Place();
            return _custom ?? Colors[_at].Color;
        }
    }

    private ColorPickerStyle ColorLook => _look ?? ColorPickerStyles.Blocks;

    private protected override PromptStyle OwnLook => ColorLook.Question ?? base.OwnLook;

    private protected override bool IsAscii => ColorLook.Ascii || base.IsAscii;

    private protected override string Hint => string.Empty;

    private void Place()
    {
        if (_placed) return;
        _placed = true;
        (_page, _at, _top, _custom) = (0, 0, 0, null);
        if (HasDefault) GoTo(DefaultValue);
        else if (_own.Count == 0) _at = Nearest(ThemeManager.Current.Accent);
    }

    /// <summary>The cursor goes to this color. When no page has it, it goes to the most similar one, and the color stays as it is.</summary>
    private void GoTo(UiColor color)
    {
        for (int i = 0; i < Pages.Count; i++)
        {
            int page = (_page + i) % Pages.Count;
            int at = Pages[page].Colors(ThemeManager.Current).FindIndex(one => one.Color.ToRgb() == color.ToRgb());
            if (at < 0) continue;
            (_page, _at, _custom) = (page, at, null);
            return;
        }

        _custom = color;
        int smooth = Pages.FindIndex(page => page.IsSmooth);
        if (smooth >= 0) _page = smooth;
        _at = Nearest(color);
    }

    private int Nearest(UiColor color)
    {
        List<(string, UiColor Color)> colors = Colors;
        return Enumerable.Range(0, colors.Count).MinBy(i => Distance(colors[i].Color, color));
    }

    private protected override void DefaultChanged(UiColor value) => _placed = false;

    private protected override void Clear()
    {
        _placed = false;
        _typed.Set(string.Empty);
    }

    // ------------------------------------------------------------------ keys

    private protected override bool Use(ConsoleKeyInfo key)
    {
        Place();
        bool back = (key.Modifiers & ConsoleModifiers.Shift) != 0;
        int columns = Pages[_page].IsSmooth ? HueColumns : _columns;
        switch (key.Key)
        {
            case ConsoleKey.LeftArrow: return Move(-1);
            case ConsoleKey.RightArrow: return Move(1);
            case ConsoleKey.UpArrow: return Move(-columns);
            case ConsoleKey.DownArrow: return Move(columns);
            case ConsoleKey.Home: return Move(-_at % columns);
            case ConsoleKey.End: return Move(Math.Min(columns - 1 - _at % columns, Colors.Count - 1 - _at));
            case ConsoleKey.Tab when !InForm && Pages.Count > 1: return Turn(back ? -1 : 1);
            case ConsoleKey.PageDown: return Turn(1);
            case ConsoleKey.PageUp: return Turn(-1);
            case ConsoleKey.Backspace when _typed.Text.Length > 0: return Type(key);
        }

        char c = key.KeyChar;
        if ((key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0) return false;
        if (!char.IsLetterOrDigit(c) && !(c == '#' && _typed.Text.Length == 0) && !(c is ' ' or '-' && _typed.Text.Length > 0)) return false;
        return _typed.Text.Length >= 24 || Type(key);
    }

    private bool Move(int by)
    {
        int count = Colors.Count, to = _at + by;
        // Up and down stay in their column at the edge.
        if (Math.Abs(by) > 1 && (to < 0 || to >= count)) to = _at;
        (_at, _custom) = (Math.Clamp(to, 0, count - 1), null);
        _typed.Set(string.Empty);
        return true;
    }

    private bool Turn(int by)
    {
        UiColor before = Color;
        _page = (_page + by + Pages.Count) % Pages.Count;
        // The new page starts at the color that is the most similar one.
        _at = Nearest(before);
        (_custom, _top) = (null, 0);
        _typed.Set(string.Empty);
        return true;
    }

    private bool Type(ConsoleKeyInfo key)
    {
        _typed.Press(key);
        if (Find(_typed.Text) is { } color) GoTo(color);
        return true;
    }

    /// <summary>A name of a page, the beginning of a name, a known name or a hex value.</summary>
    private UiColor? Find(string text)
    {
        text = text.Trim();
        if (text.Length == 0) return null;
        if (Suggested(text) is { } name) return AllNames.First(one => one.Name == name).Color;
        // "208" is not finished yet, but six digits are a hex value without its sign.
        bool digits = text.All(char.IsAsciiHexDigit) && text.Length == 6;
        if (!digits && text.All(char.IsAsciiDigit)) return null;
        // default and not null: a null would be read as the name of a color.
        return UiColor.TryParse(digits ? "#" + text : text, out UiColor color) ? color : default(UiColor?);
    }

    private IEnumerable<(string Name, UiColor Color)> AllNames =>
        Pages.Where(page => !page.IsSmooth).SelectMany(page => page.Colors(ThemeManager.Current)).Concat(Named).Where(one => one.Name.Length > 0);

    /// <summary>The first name that starts with the typed text. The exact one wins.</summary>
    private string? Suggested(string text) =>
        AllNames.Select(one => one.Name).FirstOrDefault(name => string.Equals(name, text, StringComparison.OrdinalIgnoreCase))
        ?? AllNames.Select(one => one.Name).FirstOrDefault(name => name.StartsWith(text, StringComparison.OrdinalIgnoreCase));

    // ------------------------------------------------------------------ the answer

    private protected override bool TryRead(out UiColor answer, out string problem)
    {
        answer = Color;
        problem = _typed.Text.Trim().Length > 0 && Find(_typed.Text) is null ? "Please type a name like \"orange\" or a value like \"#ff9e3d\"" : string.Empty;
        return problem.Length == 0;
    }

    private protected override string? ReadLine(string line)
    {
        if (line.Trim().Length == 0 && HasDefault) return null;
        Place();
        if (Find(line) is not { } color) return "Please write a name like \"orange\" or a value like \"#ff9e3d\".";
        GoTo(color);
        return null;
    }

    private string? OwnName(UiColor color) => Colors[_at] is var here && here.Name.Length > 0 && here.Color.ToRgb() == color.ToRgb() ? here.Name : NameOf(color);

    private protected override Row Describe(UiColor answer, UiTheme theme) => Shown(answer, theme, theme.TextStyle, int.MaxValue);

    /// <summary>"██ orange  #ff9e3d". A color without a name says which one is near.</summary>
    private Row Shown(UiColor color, UiTheme theme, UiStyle style, int room)
    {
        string hex = Hex(color), sign = new(ColorLook.Ascii ? '#' : '█', 2);
        Row row = RowKit.Of(sign, color);
        if (OwnName(color) is { } name && name != hex)
        {
            row.Put(" ", default).Put(name, style);
            return row.Columns() + 2 + hex.Length <= room ? row.Put("  " + hex, theme.MutedStyle) : row.Cut(room);
        }

        row.Put(" ", default).Put(hex, style);
        string near = "  near " + Named.MinBy(one => Distance(one.Color, color)).Name;
        return row.Columns() + near.Length <= room ? row.Put(near, theme.MutedStyle) : row.Cut(room);
    }

    // ------------------------------------------------------------------ the picture

    private Row Field(UiTheme theme, bool active, int room)
    {
        if (_typed.Text.Length == 0) return Shown(Color, theme, active ? theme.TextStyle.Bold() : theme.TextStyle, room);
        // The rest of the name stands behind the typed letters.
        string rest = Suggested(_typed.Text) is { } name ? name[_typed.Text.Length..] : string.Empty;
        bool known = Find(_typed.Text) is not null;
        Row row = room < 8 ? [] : RowKit.Of(known ? ColorLook.Ascii ? "## " : "██ " : "   ", known ? Color : default(UiStyle));
        return row.Put(_typed.Show(Math.Max(1, room - row.Columns()), active, theme.TextStyle, theme.MutedStyle, theme.TextStyle.WithReverse(true), rest));
    }

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        Place();
        return With(theme, field: room => Field(theme, active, room), fieldRoom: 20, openRows: 8,
            body: (room, rows) => Below(room, space => Body(theme, active, space, rows)) ?? [],
            keys: room => Pages.Count > 1
                ? PromptLook.Keys(room, string.Empty, theme, ("arrows", "move"), ("Enter", "take"), (InForm ? "PgDn" : "Tab", "next page"), ("type", "a name or #hex"))
                : PromptLook.Keys(room, string.Empty, theme, ("arrows", "move"), ("Enter", "take"), ("type", "a name or #hex")));
    }

    private List<Row>? Body(UiTheme theme, bool active, int room, int rows)
    {
        // In such a narrow place the color itself says everything.
        if (room < 6) return null;
        var picture = new List<Row>();
        if (Pages.Count > 1 && rows > 2)
        {
            var names = new Row();
            for (int i = 0; i < Pages.Count; i++) names.Put(PromptLook.Button(Pages[i].Name, i == _page, theme, active ? Tone.Accent : Tone.Muted));
            if (names.Columns() <= room) picture.Add(names);
        }

        List<(string Name, UiColor Color)> colors = Colors;
        picture.AddRange(Pages[_page].IsSmooth ? Spectrum(colors, active, room, rows - picture.Count) : Grid(colors, theme, active, room, rows - picture.Count));
        return picture;
    }

    /// <summary>The colors in rows. As many stand beside each other as there is room for.</summary>
    private List<Row> Grid(List<(string Name, UiColor Color)> colors, UiTheme theme, bool active, int room, int rows)
    {
        ColorPickerStyle look = ColorLook;
        int longest = colors.Max(one => CharacterWidth.Width(one.Name));
        int wide = look.List ? Math.Min(room - 2, look.Wide + longest + 11) : look.Names ? Math.Min(longest, room - 2) : look.Wide;
        int gap = look.List || look.Names ? 0 : look.Gap, edge = look.List ? 2 : 1;
        // The signs around the chosen color need a column at both sides. Without a gap it gets a hole instead.
        int cell = look.Names ? wide + 2 : wide + gap;
        _columns = look.List ? 1 : Math.Clamp((room - (look.Names || gap == 0 ? 0 : 1)) / cell, 1, MostColumns);
        // The window height decides, but the colors do not fill a big window completely.
        rows = Math.Min(rows, rows > 1000 ? 10 : Math.Max(10, rows / 2));
        int high = look.High > 1 && (colors.Count + _columns - 1) / _columns * look.High <= rows ? look.High : 1;
        int lines = (colors.Count + _columns - 1) / _columns, visible = Math.Clamp(rows / high, 1, lines), at = _at / _columns;
        if (at < _top) _top = at;
        if (at >= _top + visible) _top = at - visible + 1;
        _top = Math.Clamp(_top, 0, lines - visible);

        var picture = new List<Row>();
        for (int line = _top; line < _top + visible; line++)
        {
            for (int y = 0; y < high; y++)
            {
                var row = new Row();
                // Half of the first row stays empty, so the tiles do not touch each other.
                char sign = high > 1 && y == 0 ? '▄' : look.Sign;
                for (int i = line * _columns; i < Math.Min(colors.Count, (line + 1) * _columns); i++)
                {
                    bool here = i == _at && _custom is null;
                    UiStyle frame = active ? theme.TextStyle.Bold() : theme.MutedStyle;
                    (string name, UiColor color) = colors[i];
                    if (look.List)
                    {
                        row.Put(here ? "❯ " : "  ", active ? theme.AccentStyle : theme.MutedStyle).Put(RowKit.Repeat(sign, look.Wide), color).Put(" ", default)
                            .Put(new Row().Put(name, here ? theme.TextStyle.Bold() : theme.TextStyle).Pad(longest + 2)).Put(Hex(color), theme.MutedStyle);
                        row = row.Cut(room);
                    }
                    else if (look.Names)
                    {
                        string text = RowKit.Shorten(name, wide);
                        row.Put(here ? "[" : " ", frame).Put(new Row().Put(text, RowKit.Filled(color).WithBold(here)).Pad(wide, RowKit.Filled(color))).Put(here ? "]" : " ", frame);
                    }
                    else if (gap == 0)
                    {
                        row.Put(here ? Hole(sign, wide) : RowKit.Repeat(sign, wide), color);
                    }
                    else
                    {
                        // The sign before this color is also the one behind the color before it.
                        bool after = i % _columns > 0 && i - 1 == _at && _custom is null;
                        row.Put(after ? "]" : string.Empty, frame).Put(RowKit.Space((i % _columns == 0 ? edge : gap) - (after ? 1 : 0) - (here ? 1 : 0)), default)
                            .Put(here ? "[" : string.Empty, frame).Put(RowKit.Repeat(sign, wide), color);
                        if (here && (i % _columns == _columns - 1 || i == colors.Count - 1)) row.Put("]", frame);
                    }
                }

                picture.Add(row);
            }
        }

        if (visible < lines) AddBar(picture, theme, room, visible, lines);
        return picture;
    }

    /// <summary>A thin bar at the right side shows that there are more colors.</summary>
    private void AddBar(List<Row> rows, UiTheme theme, int room, int visible, int lines)
    {
        int wide = RowKit.Widest(rows), size = Math.Max(1, rows.Count * visible / lines);
        if (wide + 2 > room) return;
        int start = (int)Math.Round((rows.Count - size) * (double)_top / (lines - visible));
        for (int i = 0; i < rows.Count; i++)
        {
            bool thumb = i >= start && i < start + size;
            rows[i].Pad(wide + 1).Put(thumb ? "┃" : "│", thumb ? theme.MutedStyle : theme.BorderStyle);
        }
    }

    /// <summary>A color between its neighbors that is chosen has a hole, so that it can be seen without colors too.</summary>
    private string Hole(char sign, int wide) => wide switch
    {
        1 => ColorLook.Ascii ? "O" : "◆",
        2 => ColorLook.Ascii ? "[]" : "▌▐",
        _ => sign + RowKit.Space(wide - 2) + sign,
    };

    /// <summary>All hues beside each other, from light to dark. In a narrow window only the part around the cursor.</summary>
    private List<Row> Spectrum(List<(string Name, UiColor Color)> colors, bool active, int room, int rows)
    {
        int wide = room >= HueColumns * 2 ? 2 : 1, columns = Math.Min(HueColumns, room / wide), lines = colors.Count / HueColumns;
        int visible = Math.Clamp(rows, 1, lines);
        int left = Math.Clamp(_at % HueColumns - columns / 2, 0, HueColumns - columns), top = Math.Clamp(_at / HueColumns - visible / 2, 0, lines - visible);
        var picture = new List<Row>();
        for (int y = top; y < top + visible; y++)
        {
            var row = new Row();
            for (int x = left; x < left + columns; x++)
            {
                int i = y * HueColumns + x;
                UiColor color = colors[i].Color;
                if (i == _at && _custom is null) row.Put(Hole(ColorLook.Sign, wide), wide == 1 ? RowKit.Filled(color).WithBold(active) : color);
                else row.Put(RowKit.Repeat(ColorLook.Ascii ? '#' : '█', wide), color);
            }

            picture.Add(row);
        }

        return picture;
    }
}
