using System.Globalization;
using System.IO.Enumeration;

namespace Consolette;

/// <summary>What a <see cref="FilePicker"/> is looking for.</summary>
internal enum FileKind
{
    Files,
    Folders,
    Both,
}

/// <summary>
/// The list inside of the file questions: one folder, the way to other folders, and the chosen paths. The filter, the
/// looks and the scrolling are the ones of all lists.
/// </summary>
internal sealed class FileBrowser() : ListPrompt<FileBrowser, FileItem, IReadOnlyList<string>>(null, null)
{
    private const int SizeWidth = 7, DateWidth = 10, DetailWidth = SizeWidth + 2 + DateWidth;

    /// <summary>The row for the folder itself, when folders can be chosen.</summary>
    private static readonly FileItem Here = new("this folder") { IsFolder = true };

    private readonly List<string> _chosen = [];
    private readonly HashSet<string> _isChosen = [];

    /// <summary>The place of the cursor in the folders that were open before.</summary>
    private readonly Dictionary<string, string> _places = [];
    private readonly Dictionary<string, FileFacts> _facts = [];

    private FileSource _files = DiskFiles.Shared;
    private string? _folder, _startIn, _startAt, _given;
    private string _base = string.Empty; // names in the default begin here, also when the first folder is another one
    private IReadOnlyList<string>? _startWith;
    private string _note = string.Empty;
    private string[] _patterns = [];
    private List<FileItem> _items = [];
    private bool _showsPoints, _many, _touched;
    private int _detailRoom;

    // ------------------------------------------------------------------ settings

    public FileSource Files { get => _files; set => (_files, _folder) = (value, null); }

    public FileKind Kind { get; set { field = value; _folder = null; } }

    public bool Hidden { get; set { field = value; _folder = null; } }

    public bool NewestFirst { get; set { field = value; _folder = null; } }

    public bool Many { get => _many; set => (_many, _folder) = (value, null); }

    public string StartIn { set => (_startIn, _folder) = (value, null); }

    /// <summary>The path under the cursor at the beginning.</summary>
    public string StartAt { set => (_startAt, _folder) = (value, null); }

    /// <summary>The paths that are chosen at the beginning. The cursor stands on the first one. None: Enter alone means no files.</summary>
    public IReadOnlyList<string> StartWith
    {
        set
        {
            _startWith = value;
            StartAt = value is [var first, ..] ? first : string.Empty;
        }
    }

    /// <summary>"*.png", ".png" or the whole name of a file.</summary>
    public string[] Patterns
    {
        set => (_patterns, _folder) = ([.. value.Where(pattern => !string.IsNullOrWhiteSpace(pattern)).Select(pattern => pattern.Trim())], null);
    }

    // ------------------------------------------------------------------ the folder

    public string Folder
    {
        get
        {
            Open();
            return _folder!;
        }
    }

    private PathRules Rules => _files.Rules;

    /// <summary>Reads the first folder when it is needed, so the settings can come in any order.</summary>
    private void Open()
    {
        if (_folder is not null) return;
        Show(NameInColor);
        Disable(item => item.Closed);
        string start = Rules.Full(_files.Start, _startIn ?? string.Empty, _files.Home), name = string.Empty;
        _base = _files.Find(start) is { IsFolder: false } ? Rules.Parent(start) ?? start : start;
        if (_startAt is { Length: > 0 }) start = Rules.Full(_base, _startAt, _files.Home);
        FileItem? found = _files.Find(start);
        // A folder that does not exist any more: the nearest one that does, and a word about it.
        string note = found is null ? $"{Rules.NameOf(start)}: {(_startAt is { Length: > 0 } && Kind != FileKind.Folders ? Said("there is no such file") : Said("there is no such folder"))}" : string.Empty;
        if (found is not { IsFolder: true } || _startAt is { Length: > 0 }) (start, name) = (Rules.Parent(start) ?? start, Rules.NameOf(start));
        while (!GoTo(start, name))
        {
            if (note.Length == 0) note = _note;
            if (Rules.Parent(start) is not { } above)
            {
                (_folder, _items) = (start, []);
                break;
            }

            (start, name) = (above, string.Empty);
        }

        _note = note;
        if (_many && !_touched) ChooseDefault();
    }

    private void ChooseDefault()
    {
        _chosen.Clear();
        _isChosen.Clear();
        (string Folder, List<FileItem> Items)? read = null;
        foreach (string path in _startWith ?? [])
        {
            string full = Rules.Full(_base, path, _files.Home);
            if (ProblemWith(full, Rules.NameOf(full)) is { } problem)
            {
                _note = problem;
                continue;
            }

            string folder = Rules.Parent(full) ?? full;
            if (read?.Folder != folder) read = (folder, _files.Read(folder, out _) ?? []);
            Choose(Named(folder, Rules.NameOf(full), read.Value.Items) is { } item ? Rules.Join(folder, item.Name) : full, true);
        }

        Mark();
    }

    /// <summary>
    /// The item with this name. Many disks find "readme.md" also when the name is "README.md", or when it writes an accent in another way.
    /// So when the disk knows the name and the list does not, the one that only looks different is meant.
    /// </summary>
    private FileItem? Named(string folder, string name, List<FileItem> items) => items.Find(item => item.Name == name)
        ?? (_files.Find(Rules.Join(folder, name)) is null ? null : items.Find(item => string.Equals(Composed(item.Name), Composed(name), StringComparison.OrdinalIgnoreCase)));

    /// <summary>The name with every accent in the same character as its letter.</summary>
    private static string Composed(string name)
    {
        try
        {
            return name.Normalize();
        }
        catch (ArgumentException)
        {
            return name; // Windows allows names with half a character
        }
    }

    private bool GoTo(string folder, string name = "")
    {
        if (_files.Read(folder, out string problem) is not { } items)
        {
            _note = $"{(folder.Length == 0 ? Said("The drives") : Rules.NameOf(folder))}: {problem}";
            return false;
        }

        if (_folder is not null && Current is { } from) _places[_folder] = from.Value.Name;
        if (name.Length == 0) name = _places.GetValueOrDefault(folder, string.Empty);
        (_folder, _items, _showsPoints, _note) = (folder, Sorted(folder, items), name.StartsWith('.'), string.Empty);
        _facts.Clear();
        Fill(string.Empty);
        if (name.Length > 0 && Named(folder, name, _items) is { } item) GoTo(All.FirstOrDefault(node => node.IsOpen && ReferenceEquals(node.Value, item)));
        return true;
    }

    private List<FileItem> Sorted(string folder, List<FileItem> items)
    {
        List<FileItem> sorted = items.FindAll(item => item.IsFolder || (Kind != FileKind.Folders && Fits(item.Name)));
        if (NewestFirst)
        {
            Dictionary<FileItem, DateTime> times = new(ReferenceEqualityComparer.Instance);
            foreach (FileItem item in sorted) times[item] = _files.Facts(Rules.Join(folder, item.Name), item).Changed ?? DateTime.MinValue;
            sorted.Sort((a, b) => a.IsFolder != b.IsFolder ? (a.IsFolder ? -1 : 1) : times[b].CompareTo(times[a]) is not 0 and var order ? order : NaturalOrder.Names.Compare(a.Name, b.Name));
        }
        else
        {
            sorted.Sort((a, b) => a.IsFolder != b.IsFolder ? (a.IsFolder ? -1 : 1) : NaturalOrder.Names.Compare(a.Name, b.Name));
        }

        return sorted;
    }

    private bool Fits(string name) => _patterns.Length == 0 || Array.Exists(_patterns, pattern =>
        FileSystemName.MatchesSimpleExpression(pattern, name) || (pattern[0] == '.' && name.EndsWith(pattern, StringComparison.OrdinalIgnoreCase)));

    /// <summary>Puts the visible items into the list and marks the chosen ones.</summary>
    private void Fill(string filter)
    {
        IEnumerable<FileItem> items = Hidden || _showsPoints ? _items : _items.Where(item => !item.IsHidden);
        if (Kind != FileKind.Files && _folder!.Length > 0 && filter.Length == 0) items = items.Prepend(Here);
        Fill(items, keepFilter: filter.Length > 0);
        if (_many) Mark();
    }

    private protected override void Filtered()
    {
        string text = FilterText;
        int cut = Rules.AfterLastSign(text);
        if (cut > 0 && !TypedPath(text[..cut], text[cut..])) return;
        // A name that starts with a point is hidden on most systems, so typing the point shows these files.
        bool points = FilterText.StartsWith('.'), first = Kind != FileKind.Files && FilterText.Length <= 1;
        if (points == _showsPoints && !first) return;
        _showsPoints = points;
        Fill(FilterText);
    }

    /// <summary>"src/", "../", "~/" or "/etc/": the picker goes there while the user types.</summary>
    private bool TypedPath(string typed, string rest)
    {
        if (!GoTo(Rules.Full(_folder!, typed, _files.Home))) return false;
        foreach (char c in rest) base.Use(new ConsoleKeyInfo(c, ConsoleKey.None, false, false, false));
        return true;
    }

    public string PathOf(FileItem item) => ReferenceEquals(item, Here) ? _folder! : Rules.Join(_folder!, item.Name);

    private bool Up()
    {
        if (Rules.Parent(_folder!) is not { } above) return false;
        GoTo(above, Rules.NameOf(_folder!));
        return true;
    }

    private bool Enter(FileItem item)
    {
        if (!item.IsFolder || ReferenceEquals(item, Here)) return false;
        string path = PathOf(item);
        if (_files.LinkOf(path) is not null)
        {
            // A link to a folder above would lead round and round, with a longer path every time. Then it is the way up.
            string real = _files.Real(path);
            for (string? above = _folder; above is not null; above = Rules.Parent(above))
            {
                if (_files.Real(above) == real) path = above;
            }
        }

        GoTo(path);
        return true;
    }

    // ------------------------------------------------------------------ keys

    /// <summary>"~" and ".." are complete paths, Enter goes there.</summary>
    private bool IsPlace => FilterText is "~" or "..";

    /// <summary>True when Enter opens a folder now.</summary>
    public bool EnterOpens
    {
        get
        {
            Open();
            return IsPlace || (Kind == FileKind.Files && Current?.Value.IsFolder == true && !TakesNothing);
        }
    }

    /// <summary>The default is no file at all, and the user has pressed nothing else.</summary>
    private bool TakesNothing => _many && !_touched && _startWith is { Count: 0 };

    public bool IsEnd(ConsoleKeyInfo key) =>
        (key.Key == ConsoleKey.Enter && !EnterOpens) || (_many && _chosen.Count > 0 && key.Key == ConsoleKey.D && key.Modifiers == ConsoleModifiers.Control);

    /// <summary>True for a field of a form, where Tab goes to the next field.</summary>
    public bool IsField { set => ((IQuestion)this).InForm = value; }

    /// <summary>One key for the list. <paramref name="answers"/> is true when the key has chosen the answer, for example a number.</summary>
    public bool Key(ConsoleKeyInfo key, out bool answers)
    {
        Open();
        bool used = Use(key);
        _touched |= used;
        (answers, AnswersNow) = (AnswersNow, false);
        return used;
    }

    private protected override bool Use(ConsoleKeyInfo key)
    {
        (_note, _given) = (string.Empty, null);
        switch (key.Key)
        {
            case ConsoleKey.Enter when IsPlace: return TypedPath(FilterText, string.Empty);
            case ConsoleKey.Enter when !EnterOpens: return false;
            case ConsoleKey.Enter or ConsoleKey.RightArrow: return Current is { } item && Enter(item.Value);
            case ConsoleKey.LeftArrow: return Up();
            case ConsoleKey.Backspace when FilterText.Length == 0: return Up();
        }

        if (!_many) return base.Use(key);
        if (IsChoice(key))
        {
            if (Current is not { } node || !CanCheck(node)) return false;
            Toggle([node]);
            return true;
        }

        if (key.Key == ConsoleKey.A && (key.Modifiers & ConsoleModifiers.Control) != 0)
        {
            Toggle([.. Visible.Where(node => node.IsOpen && CanCheck(node) && !ReferenceEquals(node.Value, Here))]);
            return true;
        }

        return base.Use(key);
    }

    /// <summary>True for Backspace in a filter without a text.</summary>
    public bool EndsFilter(ConsoleKeyInfo key) => LeavesFilter(key);

    /// <summary>Takes the filter away. False when there is none.</summary>
    public bool EndFilter() => ShowsAll();

    /// <summary>One click for the list, like <see cref="Key"/>.</summary>
    public bool Click(UiClick click, out bool answers)
    {
        Open();
        (_note, _given) = (string.Empty, null);
        bool used = Clicked(click);
        _touched |= used;
        (answers, AnswersNow) = (AnswersNow, false);
        return used;
    }

    /// <summary>The question that shows this list.</summary>
    public IKeyTaker Question { set => Owner = value; }

    private protected override bool Checks(Node node) => _many && CanCheck(node);

    /// <summary>Two quick clicks open a folder or take a file. With check marks one click switches the mark.</summary>
    private protected override bool Clicked(UiClick click)
    {
        bool used = base.Clicked(click with { IsDouble = false });
        if (!click.IsDouble || HitBy(click) is not { } node) return used;
        if (Enter(node.Value)) return true;
        AnswersNow = !_many;
        return true;
    }

    private protected override void Take(Node node)
    {
        if (!CanCheck(node)) Enter(node.Value);
        else if (_many) Toggle([node]);
        else AnswersNow = true;
    }

    /// <summary>Chooses all of them, or none when all are chosen already. The paths of other folders stay chosen.</summary>
    private void Toggle(List<Node> nodes)
    {
        bool on = !nodes.TrueForAll(node => _isChosen.Contains(PathOf(node.Value)));
        foreach (Node node in nodes) Choose(PathOf(node.Value), on);
        Mark();
    }

    private void Choose(string path, bool on)
    {
        if (on ? !_isChosen.Add(path) : !_isChosen.Remove(path)) return;
        if (on) _chosen.Add(path);
        else _chosen.Remove(path);
    }

    private void Mark()
    {
        foreach (Node node in All) node.IsChosen = CanCheck(node) && _isChosen.Contains(PathOf(node.Value));
    }

    // ------------------------------------------------------------------ the answer

    /// <summary>The chosen path, or the one under the cursor.</summary>
    public bool TryOne(out string path, out string problem)
    {
        Open();
        path = _given ?? (Current is { IsOpen: true } node && CanCheck(node) ? PathOf(node.Value) : string.Empty);
        problem = path.Length > 0 ? string.Empty : IsFiltered ? Said("Press Backspace to see more") : Kind == FileKind.Files ? Said("Please choose a file") : Said("Please choose a folder");
        if (_files.IsDisk && problem.Length == 0 && _files.Find(path) is null)
            problem = _files.LinkOf(path) is null ? Said($"\"{Rules.NameOf(path)}\" does not exist any more") : Said($"\"{Rules.NameOf(path)}\" is a link that leads nowhere");
        path = _files.Answer(path);
        return problem.Length == 0;
    }

    /// <summary>All chosen paths in the order in which they were chosen. Without any it is the one under the cursor.</summary>
    public bool TryMany(out IReadOnlyList<string> paths, out string problem)
    {
        Open();
        problem = string.Empty;
        if (_chosen.Count > 0)
        {
            paths = [.. _chosen.Select(_files.Answer)];
            return true;
        }

        paths = [];
        if (TakesNothing) return true;
        bool found = TryOne(out string path, out problem);
        paths = found ? [path] : [];
        return found;
    }

    /// <summary>Takes a path as text. Returns what is wrong with it, or null.</summary>
    public string? Give(string text)
    {
        Open();
        return Give(text, _folder!);
    }

    /// <summary>Takes a path of the default.</summary>
    public string? GiveDefault(string path)
    {
        Open();
        return Give(path, _base);
    }

    private string? Give(string text, string folder)
    {
        text = text.Trim();
        string path = Rules.Full(folder, text, _files.Home);
        if (text.Length == 0) return NotThere(string.Empty);
        if (ProblemWith(path, text) is { } problem) return problem;
        _given = path;
        if (_many) Choose(path, true);
        return null;
    }

    private string NotThere(string name) => Kind == FileKind.Folders ? Said($"There is no folder \"{name}\".") : Said($"There is no file \"{name}\".");

    /// <summary>Why this path cannot be chosen, or null. The name is how the message calls it.</summary>
    private string? ProblemWith(string path, string name)
    {
        if (_files.Find(path) is not { } item) return NotThere(name);
        if (item.IsFolder && Kind == FileKind.Files) return Said($"\"{name}\" is a folder, not a file.");
        if (!item.IsFolder && Kind == FileKind.Folders) return Said($"\"{name}\" is a file, not a folder.");
        return item.IsFolder || Fits(item.Name) ? null : Said($"Only {Wanted} can be chosen.");
    }

    public bool Exists(string text) => _files.Find(Rules.Full(Folder, text.Trim(), _files.Home)) is not null;

    public void Restart()
    {
        _chosen.Clear();
        _isChosen.Clear();
        _places.Clear();
        (_folder, _given, _note, _touched) = (null, null, string.Empty, false);
    }

    private string Wanted => string.Join($" {Said("or")} ", _patterns);

    private protected override bool TryRead(out IReadOnlyList<string> answer, out string problem) => TryMany(out answer, out problem);

    private protected override Row Describe(IReadOnlyList<string> answer, UiTheme theme) => [];

    private protected override string? ReadLine(string line) => Give(line);

    // ------------------------------------------------------------------ the picture

    private protected override bool IsMulti => _many;

    private protected override bool CanCheck(Node node) => Kind != FileKind.Files || !node.Value.IsFolder;

    private protected override (string Key, string What)[] KeyNames => [];

    private protected override string Nothing => _patterns.Length > 0 && Kind != FileKind.Folders ? Said($"No {Wanted} in this folder")
        : Kind == FileKind.Folders ? Said("No folders in this folder") : Said("This folder is empty");

    private StyledLine NameInColor(FileItem item)
    {
        if (ReferenceEquals(item, Here)) return UI.Line().Success(Said("this folder"));
        // Folders end with the sign of a path, so they can be seen without colors too.
        return item.IsFolder ? UI.Line().Info(item.Name).Muted(Rules.Sign.ToString()) : item.IsHidden ? UI.Line().Muted(item.Name) : UI.Line(item.Name);
    }

    private protected override (int Names, int Beside) Share(int columns, int names, int beside)
    {
        // One very long name does not take the place of the sizes and dates of all others.
        int most = columns >= 48 ? columns - DetailWidth - 2 : columns;
        names = Math.Min(names, most);
        int free = columns - names - 2;
        _detailRoom = free >= DetailWidth ? DetailWidth : free >= SizeWidth ? SizeWidth : 0;
        return (names, _detailRoom);
    }

    private protected override string Beside(Node node)
    {
        if (node.Reason is not null) return base.Beside(node) is { Length: <= DetailWidth } reason && (reason.Length <= _detailRoom || _detailRoom == DetailWidth) ? reason : string.Empty;
        // Without room beside the names there is nothing, not even below the current one: the list would jump.
        if (_detailRoom == 0 || ReferenceEquals(node.Value, Here)) return string.Empty;
        if (!_facts.TryGetValue(node.Value.Name, out FileFacts known)) _facts[node.Value.Name] = known = _files.Facts(PathOf(node.Value), node.Value);
        if (known.LinkTo is { } target) return "→ " + target;
        string size = (known.Size is { } bytes ? WorkText.Size(bytes) : string.Empty).PadLeft(SizeWidth);
        return _detailRoom == SizeWidth || known.Changed is not { } time ? size : size + "  " + time.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public PromptParts View(UiTheme theme, bool active)
    {
        Open();
        PromptParts list = ((IQuestion)this).Inside(theme, active);
        return With(theme, field: list.Field, body: (room, left) =>
        {
            // In a very low window the files are more important than the path.
            var rows = new List<Row>();
            int least = ListLook.Inline ? 1 : Math.Clamp(Visible.Count, 1, 2);
            if (left > least) rows.Add(PathRow(theme, room));
            if (left > least + 1 && _note.Length > 0) rows.Add(Indented("! " + _note, theme.WarningStyle.Bold(false), room));
            rows.AddRange(list.Body!(room, left == int.MaxValue ? left : left - rows.Count));
            return rows;
        });
    }

    private Row PathRow(UiTheme theme, int room)
    {
        if (_folder!.Length == 0) return Indented(Said("Drives"), theme.MutedStyle, room);
        int indent = room < 12 ? 0 : 2;
        string path = _folder.EndsWith(Rules.Sign) ? _folder : _folder + Rules.Sign;
        return RowKit.Of(RowKit.Space(indent), default).Put(InColor(path, room - indent));
    }

    /// <summary>A path in one row, with "~" for the folder of the user.</summary>
    public Row InColor(string path, int room) => new TextPath(path).Home(_files.IsDisk).RowsFor(Math.Max(1, room))[0];

    private static Row Indented(string text, UiStyle style, int room)
    {
        int indent = room < 12 ? 0 : 2;
        return RowKit.Of(RowKit.Space(indent), default).Put(RowKit.Shorten(text, Math.Max(1, room - indent)), style);
    }

    public Row KeyRow(UiTheme theme, int room)
    {
        string count = _chosen.Count == 0 ? string.Empty : Said($"{_chosen.Count} chosen");
        return PromptLook.Keys(room, count, theme, [.. LineKeys(), ("Esc", "cancel"), ("type", "to filter")]);
    }

    /// <summary>What does not fit is left out, so the keys that nobody can guess come first.</summary>
    public (string Key, string Text)[] LineKeys()
    {
        // Who hears the names would hear them again with every step from a folder to a file, so there they stay the same.
        bool opens = EnterOpens;
        var keys = new List<(string, string)>();
        if (_many) keys.Add((IsFiltered ? "Tab" : "Space", "choose"));
        keys.Add(("Enter", opens && !IsSpoken ? "open" : _many ? "done" : "choose"));
        if (opens && _chosen.Count > 0) keys.Add(("Ctrl+D", "done"));
        if (Rules.Parent(_folder!) is not null) keys.Add(("←", "up"));
        if (IsSpoken ? Kind != FileKind.Files : !opens && Current?.Value is { IsFolder: true } at && !ReferenceEquals(at, Here)) keys.Add(("→", "open"));
        return [.. keys];
    }

    /// <summary>The name of a path without its folders.</summary>
    public string NameOf(string path) => Rules.NameOf(Rules.Full(Rules.Top, path, _files.Home));

    public string? FolderOf(string path) => Rules.Parent(path);
}
