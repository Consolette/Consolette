using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Divides a screen into areas with names: <c>new Split("header", "main", "footer")</c>. Every area has a size of its
/// own, can be divided again and gets its content at any time: <c>screen["main"].Show(table)</c>. In
/// <c>UI.FullScreen</c> and <c>UI.Live</c> it fills the window; printed, it is as high as its content.
/// </summary>
public sealed partial class Split : UiBlock<Split>
{
    private const int Readable = 10;

    private readonly SplitArea _root;
    private SplitStyle _style = SplitStyles.Lines;
    private int _height;

    /// <summary>Areas below each other.</summary>
    public Split(params string[] areas) : this(areas, sideBySide: false)
    {
    }

    private Split(string[] areas, bool sideBySide)
    {
        _root = new SplitArea(this, string.Empty);
        _root.Divide(areas, sideBySide);
    }

    /// <summary>Areas below each other, the same as <c>new Split(...)</c>.</summary>
    public static Split Rows(params string[] areas) => new(areas, sideBySide: false);

    /// <summary>Areas side by side. In a narrow window they stand below each other.</summary>
    public static Split Columns(params string[] areas) => new(areas, sideBySide: true);

    internal Dictionary<string, SplitArea> Named { get; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The area with this name, at any depth.</summary>
    public SplitArea this[string name] => Named.TryGetValue(name ?? string.Empty, out SplitArea? area)
        ? area
        : throw new KeyNotFoundException($"There is no area \"{name}\". The areas are: {string.Join(", ", Named.Keys)}.");

    /// <summary>Puts a component into an area, in place of the one before.</summary>
    public Split Show(string area, UiComponent content)
    {
        this[area].Show(content);
        return this;
    }

    /// <summary>Sets up an area in the middle of a chain: <c>.Area("menu", a => a.Size(24))</c>.</summary>
    public Split Area(string name, Action<SplitArea> setUp)
    {
        ArgumentNullException.ThrowIfNull(setUp);
        setUp(this[name]);
        return this;
    }

    /// <summary>Applies a preset from <see cref="SplitStyles"/>.</summary>
    public Split Style(SplitStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Always this many rows high.</summary>
    public Split Height(int rows)
    {
        _height = Math.Max(1, rows);
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    internal override bool WantsHeight => _height == 0;

    private protected override List<Row> Layout(int width, UiTheme theme) => Draw(width, _height, theme);

    private protected override List<Row> Layout(int width, int height, UiTheme theme) =>
        Draw(width, _height > 0 ? _height : height, theme);

    // ------------------------------------------------------------------ places

    /// <summary>An area that shows something, and its rectangle.</summary>
    private readonly record struct Place(SplitArea Area, int X, int Y, int Width, int Height);

    private bool HasLines => _style.Lines != LineKind.None && !_style.Boxes;
    private int Edge => _style.Frame ? 1 : 0;
    private int Between(bool sideBySide) => HasLines ? 1 : _style.Boxes ? 0 : sideBySide ? _style.Gap * 2 : _style.Gap;

    /// <summary>In a narrow window areas that belong side by side stand below each other.</summary>
    private bool SideBySide(SplitArea area, List<SplitArea> parts, int width)
    {
        if (!area.SideBySide) return false;
        int least = parts.Sum(p => p.Fixed > 0 ? p.Fixed : Math.Max(p.Least, Readable)) + Between(true) * (parts.Count - 1);
        return least <= width;
    }

    private static int[] Shares(SplitArea area, List<SplitArea> parts, bool sideBySide, int space)
    {
        bool turned = area.SideBySide != sideBySide; // sizes in columns say nothing about rows
        return Areas.Divide([.. parts.Select(p => turned ? new Areas.Want(0, 1, 0) : new Areas.Want(p.Fixed, p.Weight, p.Least))], space);
    }

    /// <summary>
    /// Finds the rectangle of every area. Without <paramref name="natural"/> the height is shared by the sizes that the
    /// areas have. With it every area is as high as its content, and together they are at least <paramref name="height"/> high.
    /// </summary>
    private int Arrange(SplitArea area, int x, int y, int width, int height, bool natural, List<Place> places, int whole)
    {
        List<SplitArea> parts = area.Shown();
        if (parts.Count == 0)
        {
            if (natural) height = Math.Max(Math.Max(1, height), Content(new Place(area, x, y, width, 0), whole, ThemeManager.Current).Count);
            places.Add(new Place(area, x, y, width, height));
            return height;
        }

        if (SideBySide(area, parts, width))
        {
            int gap = Between(true);
            int[] widths = Shares(area, parts, true, width - gap * (parts.Count - 1));
            for (int pass = natural ? 0 : 1; pass < 2; pass++)
            {
                // The first pass finds the highest area, which gives the height for all.
                int at = x;
                for (int i = 0; i < parts.Count; i++)
                {
                    int own = Arrange(parts[i], at, y, widths[i], height, natural, pass == 0 ? [] : places, whole);
                    height = Math.Max(height, own);
                    at += widths[i] + gap;
                }
            }

            return height;
        }

        int between = Between(false), top = y;
        int[] heights;
        if (natural)
        {
            heights = [.. parts.Select(p => p.Fixed > 0 && !area.SideBySide
                ? p.Fixed
                : Math.Max(area.SideBySide ? 0 : p.Least, Arrange(p, x, 1, width, 0, true, [], whole)))];
            int[] more = Areas.Divide([.. parts.Select(p => new Areas.Want(0, p.Fixed > 0 ? 0 : p.Weight, 0))], height - heights.Sum() - between * (parts.Count - 1));
            for (int i = 0; i < heights.Length; i++) heights[i] += more[i];
        }
        else
        {
            // Too little height: the last areas go first.
            while (parts.Count > 1 && parts.Count + between * (parts.Count - 1) > height) parts.RemoveAt(parts.Count - 1);
            heights = Shares(area, parts, false, height - between * (parts.Count - 1));
        }

        for (int i = 0; i < parts.Count; i++)
        {
            if (heights[i] > 0) Arrange(parts[i], x, top, width, heights[i], natural && (area.SideBySide || parts[i].Fixed == 0), places, whole);
            top += heights[i] + between;
        }

        return top - between - y;
    }

    // ------------------------------------------------------------------ drawing

    private List<Row> Draw(int width, int height, UiTheme theme)
    {
        int edge = width > 2 && (height == 0 || height > 2) ? Edge : 0;
        var places = new List<Place>();
        int used = Arrange(_root, edge, edge, width - 2 * edge, Math.Max(0, height - 2 * edge), height == 0, places, width) + 2 * edge;
        var buffer = ScreenBuffer.Create(width, Math.Max(1, used));
        if (HasLines) DrawLines(buffer, places, edge, theme);
        int mark = UiScreen.FocusMark;
        SplitArea? active = null;
        foreach (Place place in places)
        {
            List<Row> rows = Content(place, width, theme);
            if (_style.Filled)
            {
                rows = Areas.Down(rows, place.Height, TextAlignment.Left);
                rows = [.. rows.Select(row => row.Cut(place.Width).Pad(place.Width).On(theme.Surface))];
            }

            TextLayout.Draw(buffer, place.X, place.Y, [.. rows.Take(place.Height).Select(row => row.Cut(place.Width))], place.Height);
            if (!HasLines || !UiScreen.HasFocusSince(mark)) continue;
            active = place.Area;
            Light(buffer, place, theme);
        }

        foreach (Place place in places)
        {
            if (TitleInLine(place)) DrawTitle(buffer, place, theme, TitleStyle(place.Area == active, theme));
        }

        // When every area has a fixed size, the rest of the height stays empty.
        return Areas.Down(RowKit.FromBuffer(buffer), height, TextAlignment.Left);
    }

    private bool TitleInLine(Place place) => HasLines && place.Area.Head is not null && place.Y > 0 && place.Width > 6;

    /// <summary>The title of the area with the keys is stronger than the others.</summary>
    private static UiStyle TitleStyle(bool active, UiTheme theme) => active || !UiScreen.ShowsFocus ? theme.HeadingStyle : theme.MutedStyle.Bold();

    private static void DrawTitle(ScreenBuffer buffer, Place place, UiTheme theme, UiStyle style)
    {
        Row title = new Row().Put(" ", default).Put(place.Area.Head!.Row(theme, style).Cut(place.Width - 4)).Put(" ", default);
        TextLayout.Draw(buffer, place.X + 1, place.Y - 1, [title], 1);
    }

    /// <summary>The rows of an area with the space at its sides. A height of 0 means: all of them.</summary>
    private List<Row> Content(Place place, int whole, UiTheme theme)
    {
        SplitArea area = place.Area;
        int height = place.Height;
        bool titled = area.Head is not null && !TitleInLine(place);
        int mark = UiScreen.FocusMark;
        if (_style.Boxes && place.Width > 4 && height is 0 or > 2)
        {
            List<Row> inside = Inside(area, place.Width - 4, height == 0 ? 0 : height - 2, theme);
            bool active = UiScreen.HasFocusSince(mark);
            Row name = titled ? area.Head!.Row(theme, TitleStyle(active, theme)) : [];
            return new Frame(PaneStyles.Rounded, theme) { Title = name, Border = active ? theme.AccentStyle.WithBold(false) : null }.Around(inside, place.Width, height);
        }

        int left = 0, right = 0;
        if (_style.Filled && place.Width > 8) left = right = 2;
        else if (HasLines && place.Width > 4) (left, right) = (place.X > 0 ? 1 : 0, place.X + place.Width < whole ? 1 : 0);
        int above = titled && height != 1 ? 1 : 0;
        List<Row> rows = Inside(area, place.Width - left - right, height == 0 ? 0 : height - above, theme);
        if (above > 0) rows.Insert(0, area.Head!.Row(theme, TitleStyle(UiScreen.FocusMark != mark, theme)));
        return left == 0 ? rows : [.. rows.Select(row => new Row().Put(RowKit.Space(left), default).Put(row.Cut(place.Width - left - right)))];
    }

    private static List<Row> Inside(SplitArea area, int width, int height, UiTheme theme)
    {
        width = Math.Max(1, width);
        if (area.Content is null)
        {
            // Nothing to show yet: the name helps while the screen is being made.
            Row name = RowKit.Of(area.Name, theme.MutedStyle).Cut(width);
            string size = $"  {width} × {height}";
            if (height > 0 && name.Columns() + size.Length <= width) name.Put(size, theme.BorderStyle);
            return Areas.Down(Areas.Across([name], width, TextAlignment.Center), height, TextAlignment.Center);
        }

        if (height == 0) return area.Content.RowsFor(width);
        List<Row> rows = area.Content.Fill(width, height);
        Areas.Limit(rows, width, height, theme);
        return rows;
    }

    // Which ways a line goes on from a cell.
    private const int Up = 1, Right = 2, Below = 4, Left = 8;

    /// <summary>Draws the lines around the areas. Where two of them meet, the character that fits both.</summary>
    private void DrawLines(ScreenBuffer buffer, List<Place> places, int edge, UiTheme theme)
    {
        int width = buffer.Width, height = buffer.Height;
        var free = new bool[width * height];
        foreach (Place place in places)
        {
            for (int y = Math.Max(0, place.Y); y < Math.Min(height, place.Y + place.Height); y++)
                Array.Fill(free, true, y * width + place.X, Math.Clamp(place.Width, 0, width - place.X));
        }

        // Every cell between the areas is a line. It goes on to each neighbour that is a line too.
        bool Line(int x, int y) => x >= 0 && y >= 0 && x < width && y < height && !free[y * width + x];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (!Line(x, y)) continue;
                int ways = (Line(x, y - 1) ? Up : 0) | (Line(x + 1, y) ? Right : 0) | (Line(x, y + 1) ? Below : 0) | (Line(x - 1, y) ? Left : 0);
                UiStyle color = _style.Gradient
                    ? theme.Gradient.At((x + 2.0 * y) / Math.Max(1, width - 1 + 2.0 * (height - 1)))
                    : _style.Tone is { } tone ? tone.Style(theme).WithBold(false) : theme.BorderStyle;
                buffer.WriteCell(x, y, Glyph(ways), color);
            }
        }
    }

    /// <summary>The lines around the area with the keys get the main color of the theme.</summary>
    private static void Light(ScreenBuffer buffer, Place place, UiTheme theme)
    {
        UiStyle color = theme.AccentStyle.WithBold(false);
        int left = place.X - 1, right = place.X + place.Width, top = place.Y - 1, bottom = place.Y + place.Height;
        for (int x = left; x <= right; x++)
        {
            Paint(x, top);
            Paint(x, bottom);
        }

        for (int y = place.Y; y < bottom; y++)
        {
            Paint(left, y);
            Paint(right, y);
        }

        void Paint(int x, int y)
        {
            if (x < 0 || y < 0 || x >= buffer.Width || y >= buffer.Height) return;
            buffer.WriteCell(x, y, buffer.ReadCell(x, y).Rune, color);
        }
    }

    private char Glyph(int ways)
    {
        LineKind Kind(int way) => (ways & way) != 0 ? _style.Lines : LineKind.None;
        if ((ways & (Up | Below)) == 0) return BoxLines.Horizontal(_style.Lines);
        if ((ways & (Left | Right)) == 0) return BoxLines.Vertical(_style.Lines);
        return BoxLines.Joint(Kind(Up), Kind(Right), Kind(Below), Kind(Left), _style.Round);
    }
}

/// <summary>One area of a <see cref="Split"/>: its size, its content, or areas of its own.</summary>
public sealed class SplitArea
{
    private readonly Split _owner;
    private readonly List<SplitArea> _parts = [];

    internal SplitArea(Split owner, string name)
    {
        _owner = owner;
        Name = name;
    }

    /// <summary>The name that the area was made with.</summary>
    public string Name { get; }

    /// <summary>False after <see cref="Hide"/>. The other areas use the space.</summary>
    public bool IsVisible { get; private set; } = true;

    internal bool SideBySide { get; private set; }
    internal int Fixed { get; private set; }
    internal int Least { get; private set; }
    internal double Weight { get; private set; } = 1;
    internal UiComponent? Content { get; private set; }
    internal StyledLine? Head { get; private set; }

    internal List<SplitArea> Shown() => [.. _parts.Where(p => p.IsVisible && (p._parts.Count == 0 || p.Shown().Count > 0))];

    /// <summary>Shows a component here, in place of the one before.</summary>
    public SplitArea Show(UiComponent content)
    {
        Content = content ?? throw new ArgumentNullException(nameof(content));
        return this;
    }

    /// <summary>Brings a hidden area back.</summary>
    public SplitArea Show() => Show(true);

    /// <summary>Shows or hides the area.</summary>
    public SplitArea Show(bool visible)
    {
        IsVisible = visible;
        return this;
    }

    /// <summary>Hides the area. The other areas get its space.</summary>
    public SplitArea Hide() => Show(false);

    /// <summary>Always this many rows high, or columns wide when the areas stand side by side.</summary>
    public SplitArea Size(int size)
    {
        Fixed = Math.Max(0, size);
        return this;
    }

    /// <summary>The share of the space that is left. An area with 2 is twice as big as one with 1.</summary>
    public SplitArea Share(double weight)
    {
        (Fixed, Weight) = (0, Math.Max(0.01, weight));
        return this;
    }

    /// <summary>Never smaller than this, as long as the window is big enough.</summary>
    public SplitArea Min(int size)
    {
        Least = Math.Max(0, size);
        return this;
    }

    /// <summary>A title, in the line above the area or in its first row.</summary>
    public SplitArea Title(StyledLine title)
    {
        Head = title;
        return this;
    }

    /// <summary>Divides this area into areas below each other.</summary>
    public SplitArea Rows(params string[] areas) => Divide(areas, sideBySide: false);

    /// <summary>Divides this area into areas side by side.</summary>
    public SplitArea Columns(params string[] areas) => Divide(areas, sideBySide: true);

    internal SplitArea Divide(string[] areas, bool sideBySide)
    {
        ArgumentNullException.ThrowIfNull(areas);
        if (areas.Length == 0) throw new ArgumentException("Name at least one area.", nameof(areas));
        foreach (SplitArea old in _parts) old.Forget();
        _parts.Clear();
        SideBySide = sideBySide;
        foreach (string name in areas)
        {
            if (string.IsNullOrWhiteSpace(name)) throw new ArgumentException("An area needs a name.", nameof(areas));
            var part = new SplitArea(_owner, name);
            if (!_owner.Named.TryAdd(name, part)) throw new ArgumentException($"There are two areas with the name \"{name}\".", nameof(areas));
            _parts.Add(part);
        }

        return this;
    }

    private void Forget()
    {
        _owner.Named.Remove(Name);
        foreach (SplitArea part in _parts) part.Forget();
    }
}

/// <summary>The look of a <see cref="Split"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record SplitStyle
{
    /// <summary>The kind of the lines between the areas, or none.</summary>
    public LineKind Lines { get; init; } = LineKind.Light;

    /// <summary>A line around all areas.</summary>
    public bool Frame { get; init; }

    /// <summary>Round corners, for thin lines.</summary>
    public bool Round { get; init; }

    /// <summary>A frame of its own around every area.</summary>
    public bool Boxes { get; init; }

    /// <summary>Empty rows between the areas when there are no lines; twice as many columns.</summary>
    public int Gap { get; init; }

    /// <summary>The areas have the card color of the theme.</summary>
    public bool Filled { get; init; }

    /// <summary>The color of the lines. Null: the line color of the theme.</summary>
    public Tone? Tone { get; init; }

    /// <summary>The lines flow through the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="Split"/>.</summary>
public static class SplitStyles
{
    /// <summary>Thin lines between the areas. The default.</summary>
    public static SplitStyle Lines { get; } = new();

    /// <summary>No lines and no space: the areas touch.</summary>
    public static SplitStyle None { get; } = new() { Lines = LineKind.None };

    /// <summary>Empty space between the areas.</summary>
    public static SplitStyle Air { get; } = new() { Lines = LineKind.None, Gap = 1 };

    /// <summary>Thin lines, also around everything.</summary>
    public static SplitStyle Framed { get; } = new() { Frame = true, Round = true };

    /// <summary>Thick lines in the main color of the theme.</summary>
    public static SplitStyle Heavy { get; } = new() { Lines = LineKind.Heavy, Tone = Tone.Accent };

    /// <summary>Double lines, also around everything.</summary>
    public static SplitStyle Double { get; } = new() { Lines = LineKind.Double, Frame = true };

    /// <summary>Dotted lines.</summary>
    public static SplitStyle Dotted { get; } = new() { Lines = LineKind.Dotted };

    /// <summary>Lines that flow through the gradient of the theme.</summary>
    public static SplitStyle Gradient { get; } = new() { Lines = LineKind.Heavy, Frame = true, Gradient = true };

    /// <summary>A frame around every area.</summary>
    public static SplitStyle Boxes { get; } = new() { Boxes = true };

    /// <summary>Every area is a card.</summary>
    public static SplitStyle Cards { get; } = new() { Lines = LineKind.None, Gap = 1, Filled = true };

    /// <summary>ASCII characters only.</summary>
    public static SplitStyle Ascii { get; } = new() { Frame = true, Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<SplitStyle> All { get; } = [Lines, None, Air, Framed, Heavy, Double, Dotted, Gradient, Boxes, Cards, Ascii];
}
