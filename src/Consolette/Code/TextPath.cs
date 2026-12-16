using System.Globalization;

namespace Consolette;

/// <summary>
/// The path of a file in one row. When it is too long, folders in the middle are left out: the start and the name of the
/// file stay. <c>new TextPath("/home/ann/shop/src/Cart.cs").Line(42)</c>. It works with "/" and "\", and with addresses.
/// </summary>
public sealed class TextPath : UiBlock<TextPath>
{
    private readonly string _path;
    private PathStyle _style { get => UI.Plain ? PathStyles.Colored : field; set; } = PathStyles.Colored;
    private string? _separator;
    private int _line;
    private bool _link, _home;

    /// <summary>Shows a path. The file does not have to exist.</summary>
    public TextPath(string path) => _path = CodeText.Clean(path).Replace('\n', ' ').Trim();

    /// <summary>The sign between the folders, for example " › ". Without it the path keeps its own.</summary>
    public TextPath Separator(string separator)
    {
        _separator = RowKit.Clean(separator ?? string.Empty);
        return this;
    }

    /// <summary>Adds the number of a line: Cart.cs:42.</summary>
    public TextPath Line(int number)
    {
        _line = Math.Max(0, number);
        return this;
    }

    /// <summary>A click on the name opens the file, in terminals that can do this.</summary>
    public TextPath Link(bool link = true)
    {
        _link = link;
        return this;
    }

    /// <summary>Writes "~" for the folder of the user.</summary>
    public TextPath Home(bool home = true)
    {
        _home = home;
        return this;
    }

    /// <summary>Applies a preset from <see cref="PathStyles"/>.</summary>
    public TextPath Style(PathStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme) => CodeText.Fit(width, room => Arrange(room, theme));

    private List<Row> Arrange(int width, UiTheme theme)
    {
        if (_path.Length == 0) return RowKit.NoData(theme);
        Parts parts = Split(_home ? Shorter(_path) : _path);
        var painter = new Painter(this, parts, theme, width);
        return _style.Look switch
        {
            PathLook.Stairs => painter.Stairs(),
            PathLook.NameFirst => painter.NameFirst(),
            _ => [painter.OneRow()],
        };
    }

    // ------------------------------------------------------------------ the parts

    /// <summary>A path in pieces: "/" + "home", "ann" + "Cart.cs" + "".</summary>
    private sealed record Parts(string Root, string[] Folders, string Name, string End, char Sign);

    private static string Shorter(string path)
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        return home.Length > 1 && path.StartsWith(home, StringComparison.Ordinal) && (path.Length == home.Length || path[home.Length] is '/' or '\\') ? "~" + path[home.Length..] : path;
    }

    private static readonly char[] OneSign = ['/'], BothSigns = ['\\', '/'];

    private static Parts Split(string path)
    {
        int scheme = path.IndexOf("://", StringComparison.Ordinal);
        char sign = scheme < 0 && path.Contains('\\') && !path.StartsWith('/') ? '\\' : '/';
        string root = string.Empty;
        if (scheme > 0) root = path[..(scheme + 3)];
        else if (path.StartsWith(@"\\", StringComparison.Ordinal)) root = @"\\";
        else if (path.Length > 2 && path[1] == ':' && path[2] is '/' or '\\') root = path[..3];
        else if (path[0] == sign) root = path[..1];

        string rest = path[root.Length..], bare = rest.TrimEnd(sign);
        string[] all = bare.Split(sign == '\\' ? BothSigns : OneSign, StringSplitOptions.RemoveEmptyEntries);
        return all.Length == 0
            ? new Parts(string.Empty, [], root, string.Empty, sign)
            : new Parts(root, all[..^1], all[^1], bare.Length < rest.Length ? sign.ToString() : string.Empty, sign);
    }

    private string? Address()
    {
        if (!_link) return null;
        if (_path.Contains("://", StringComparison.Ordinal)) return _path;
        try
        {
            return new Uri(Path.GetFullPath(_path)).AbsoluteUri;
        }
        catch (Exception problem) when (problem is UriFormatException or ArgumentException or IOException or NotSupportedException)
        {
            return null; // a path of another system
        }
    }

    // ------------------------------------------------------------------ drawing

    private sealed class Painter(TextPath path, Parts parts, UiTheme theme, int width)
    {
        private readonly PathStyle _style = path._style;
        private readonly string _dots = CodeText.Dots(theme, path._style.Ascii);
        private readonly string _line = path._line > 0 ? ":" + path._line.ToString(CultureInfo.InvariantCulture) : string.Empty;
        private readonly string _between = path._separator ?? path._style.Separator ?? parts.Sign.ToString();

        private UiStyle NameStyle => (_style.Look == PathLook.Quiet ? theme.TextStyle.Bold() : theme.AccentStyle).Link(path.Address());

        private UiStyle FolderStyle(int index) => _style.Look switch
        {
            PathLook.Colorful => theme.SeriesColor(index),
            PathLook.Quiet or PathLook.NameFirst => theme.MutedStyle,
            _ => theme.InfoStyle,
        };

        /// <summary>The root, when a sign between the parts can stand for it.</summary>
        private string Root => parts.Root.Length == 1 && _between.Trim() != parts.Root ? parts.Root + (_style.Look == PathLook.Chips ? "" : " ") : parts.Root;

        public Row OneRow()
        {
            int pad = _style.Look == PathLook.Chips ? 2 : 0;
            int between = _style.Look == PathLook.Chips ? 1 : CharacterWidth.Width(_between);
            int end = pad + CharacterWidth.Width(parts.Name) + (_style.Look == PathLook.Chips ? 0 : parts.End.Length) + _line.Length;
            int root = Root.Length == 0 ? 0 : _style.Look == PathLook.Chips ? Root.Length + 3 : Root.Length;
            int[] sizes = [.. parts.Folders.Select(folder => CharacterWidth.Width(folder) + pad + between)];
            int dots = _dots.Length + pad + between, all = sizes.Sum();

            // The first folder and as many of the last ones as there is room for.
            (int first, int last) = (sizes.Length, 0);
            bool rooted = true;
            if (root + all + end > width)
            {
                int free = width - root - end - dots;
                first = sizes.Length > 1 && sizes[0] <= free ? 1 : 0;
                if (first == 1) free -= sizes[0];
                while (last < sizes.Length - first && sizes[^(last + 1)] <= free) free -= sizes[^++last];
                rooted = free >= 0;
                if (!rooted) (first, last) = (0, 0);
            }

            var row = new Row();
            if (rooted && Root.Length > 0) Put(Root, theme.MutedStyle, sign: true);
            for (int i = 0; i < first; i++) Folder(i);
            bool hidden = first + last < sizes.Length;
            if (hidden && dots + end <= width)
            {
                Put(_dots, theme.MutedStyle);
                Between();
            }

            for (int i = sizes.Length - last; i < sizes.Length; i++) Folder(i);
            int room = Math.Max(1, width - row.Columns() - pad - _line.Length - (pad == 0 ? parts.End.Length : 0));
            string name = Middle(parts.Name, room, _dots);
            if (pad > 0 && width > 4) row.Put($" {name}{_line} ", RowKit.Filled(theme.Accent).Bold().Link(path.Address()));
            else row.Put(name, NameStyle).Put(pad == 0 ? parts.End : "", theme.MutedStyle).Put(_line, theme.WarningStyle);
            return _style.Look == PathLook.Gradient ? Colored(row) : row;

            void Put(string text, UiStyle style, bool sign = false)
            {
                if (pad == 0) row.Put(text, style);
                else row.Put($" {text} ", style.On(theme.Surface)).Put(sign ? " " : "", default);
            }

            void Between() => row.Put(pad > 0 ? " " : _between, theme.MutedStyle);

            void Folder(int i)
            {
                Put(parts.Folders[i], FolderStyle(i));
                Between();
            }
        }

        private Row Colored(Row row)
        {
            string text = string.Concat(row.Select(part => part.Text));
            string? address = path.Address();
            return [.. RowKit.Paint(text, theme.Gradient).Select(part => part with { Style = part.Style.Link(address) })];
        }

        /// <summary>The name, then the folder that it is in.</summary>
        public List<Row> NameFirst()
        {
            Row name = RowKit.Of(Middle(parts.Name, Math.Max(1, width - _line.Length), _dots), NameStyle).Put(_line, theme.WarningStyle);
            if (parts.Folders.Length + parts.Root.Length == 0) return [name];
            string folder = parts.Root + string.Join(_between, parts.Folders);
            return Folders(width - name.Columns() - 2) is { } beside
                ? [name.Put("  ", default).Put(beside, theme.MutedStyle)]
                : [name, RowKit.Of(Folders(width) ?? Middle(folder, width, _dots), theme.MutedStyle)];

            // Whole folders are left out, so that the rest is still a path. Null when even the shortest one does not fit.
            string? Folders(int room)
            {
                if (CharacterWidth.Width(folder) <= room) return folder;
                for (int from = 2; from < parts.Folders.Length; from++)
                {
                    string shorter = parts.Root + parts.Folders[0] + _between + _dots + _between + string.Join(_between, parts.Folders[from..]);
                    if (CharacterWidth.Width(shorter) <= room) return shorter;
                }

                return null;
            }
        }

        /// <summary>Every part in its own row, one step below the other.</summary>
        public List<Row> Stairs()
        {
            var steps = new List<(string Text, UiStyle Style)>();
            if (parts.Root.Length > 0) steps.Add((parts.Root, theme.MutedStyle));
            for (int i = 0; i < parts.Folders.Length; i++) steps.Add((parts.Folders[i], FolderStyle(i)));
            int step = Fits(3) ? 3 : Fits(1) ? 1 : 0;
            var rows = new List<Row>();
            for (int i = 0; i <= steps.Count; i++)
            {
                string lead = i == 0 || step == 0 ? string.Empty : RowKit.Space((i - 1) * step) + (step == 3 ? "╰─ " : "╰ ");
                Row row = RowKit.Of(lead, theme.BorderStyle);
                int room = Math.Max(1, width - lead.Length);
                if (i < steps.Count) row.Put(Middle(steps[i].Text, room, _dots), steps[i].Style);
                else row.Put(Middle(parts.Name, Math.Max(1, room - _line.Length), _dots), NameStyle).Put(_line, theme.WarningStyle);
                rows.Add(row);
            }

            return rows;

            bool Fits(int one)
            {
                for (int i = 1; i <= steps.Count; i++)
                    if (i * one + (one == 1 ? 1 : 0) + CharacterWidth.Width(i < steps.Count ? steps[i].Text : parts.Name + _line) > width) return false;
                return true;
            }
        }

        /// <summary>Cuts a name in the middle, so that its end with the kind of the file stays.</summary>
        private static string Middle(string text, int width, string dots)
        {
            int columns = CharacterWidth.Width(text);
            if (columns <= width) return text;
            if (width < dots.Length + 4) return string.Concat(RowKit.Of(text, default).Cut(width).Select(part => part.Text));
            int free = width - dots.Length, tail = Math.Max(free / 2, Math.Min(free - 2, text.Length - text.LastIndexOf('.') is > 0 and < 8 and var kind ? kind + 1 : 0));
            Row row = RowKit.Of(text, default);
            return string.Concat(row.Take(0, free - tail).Select(part => part.Text)) + dots + string.Concat(row.Take(columns - tail, columns).Select(part => part.Text));
        }
    }
}

/// <summary>How the parts of a <see cref="TextPath"/> are drawn.</summary>
public enum PathLook
{
    /// <summary>Folders and name in two colors.</summary>
    Colored,

    /// <summary>Muted folders and a bright name.</summary>
    Quiet,

    /// <summary>Every folder in its own color.</summary>
    Colorful,

    /// <summary>Every part on a filled background.</summary>
    Chips,

    /// <summary>In the colors of the gradient of the theme.</summary>
    Gradient,

    /// <summary>First the name, then the folder.</summary>
    NameFirst,

    /// <summary>Every part in its own row.</summary>
    Stairs,
}

/// <summary>The look of a <see cref="TextPath"/>. Make your own with a <c>with</c> expression.</summary>
public sealed record PathStyle
{
    /// <summary>How the parts are drawn.</summary>
    public PathLook Look { get; init; }

    /// <summary>The sign between the parts, or null for the sign of the path.</summary>
    public string? Separator { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for a <see cref="TextPath"/>.</summary>
public static class PathStyles
{
    /// <summary>Folders and name in two colors. The default.</summary>
    public static PathStyle Colored { get; } = new();

    /// <summary>Muted folders and a bright name.</summary>
    public static PathStyle Quiet { get; } = new() { Look = PathLook.Quiet };

    /// <summary>Arrows between the parts, like the way to a page.</summary>
    public static PathStyle Crumbs { get; } = new() { Separator = " › " };

    /// <summary>Every folder in its own color.</summary>
    public static PathStyle Colorful { get; } = new() { Look = PathLook.Colorful };

    /// <summary>Every part on a filled background.</summary>
    public static PathStyle Chips { get; } = new() { Look = PathLook.Chips };

    /// <summary>In the colors of the gradient of the theme.</summary>
    public static PathStyle Gradient { get; } = new() { Look = PathLook.Gradient };

    /// <summary>First the name, then the folder.</summary>
    public static PathStyle NameFirst { get; } = new() { Look = PathLook.NameFirst };

    /// <summary>Every part in its own row, one step below the other.</summary>
    public static PathStyle Stairs { get; } = new() { Look = PathLook.Stairs };

    /// <summary>ASCII characters only.</summary>
    public static PathStyle Ascii { get; } = new() { Separator = " > ", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<PathStyle> All { get; } = [Colored, Quiet, Crumbs, Colorful, Chips, Gradient, NameFirst, Stairs, Ascii];
}
