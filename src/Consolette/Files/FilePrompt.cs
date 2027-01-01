namespace Consolette;

/// <summary>The base of the questions for files and folders.</summary>
public abstract partial class FilePrompt<TSelf, TResult> : Prompt<TSelf, TResult>, IFilteredByTyping where TSelf : FilePrompt<TSelf, TResult>
{
    private SelectStyle? _style;
    private (string Path, UiComponent? Shown)? _preview;

    private protected FilePrompt(StyledLine? label, IInputReader? reader, FileBrowser browser) : base(label, reader) => Browser = browser;

    private protected FileBrowser Browser { get; }

    // ------------------------------------------------------------------ settings

    /// <summary>The first folder. "~" is the folder of the user, and without this it is the folder in which the program runs. With the path of a file the cursor stands on it.</summary>
    public TSelf StartIn(string folder)
    {
        Browser.StartIn = folder ?? string.Empty;
        return (TSelf)this;
    }

    /// <summary>Shows only files with these names: <c>.Only("*.png", "*.jpg")</c>. Folders stay visible.</summary>
    public TSelf Only(params string[] names)
    {
        Browser.Patterns = names ?? throw new ArgumentNullException(nameof(names));
        return (TSelf)this;
    }

    /// <summary>Asks for a folder. Enter takes the one under the cursor, the arrow to the right opens it.</summary>
    public TSelf Folders() => Kind(FileKind.Folders);

    /// <summary>Asks for a file or a folder.</summary>
    public TSelf FilesAndFolders() => Kind(FileKind.Both);

    private TSelf Kind(FileKind kind)
    {
        Browser.Kind = kind;
        return (TSelf)this;
    }

    /// <summary>Shows hidden files from the beginning. Without this they appear when the user types a point.</summary>
    public TSelf ShowHidden(bool show = true)
    {
        Browser.Hidden = show;
        return (TSelf)this;
    }

    /// <summary>Puts the files that were changed last to the top, for example for downloads and logs.</summary>
    public TSelf NewestFirst(bool newest = true)
    {
        Browser.NewestFirst = newest;
        return (TSelf)this;
    }

    /// <summary>Sets the largest number of rows for the files. Without it the height of the window decides.</summary>
    public TSelf MaxRows(int rows)
    {
        Browser.MaxRows(rows);
        return (TSelf)this;
    }

    /// <summary>Applies a preset from <see cref="SelectStyles"/>.</summary>
    public TSelf Style(SelectStyle style)
    {
        Browser.Style(_style = style);
        return (TSelf)this;
    }

    /// <summary>Shows the file under the cursor beside the list: a picture, the first lines of a text, or its size and date.</summary>
    public TSelf Preview() => Show(FilePreview.Of);

    /// <summary>Shows your own component for the path under the cursor beside the list, or below it in a narrow window.</summary>
    public TSelf Preview(Func<string, UiComponent?> preview)
    {
        ArgumentNullException.ThrowIfNull(preview);
        return Show((_, path, _) => preview(path));
    }

    private TSelf Show(Func<FileSource, string, FileItem, UiComponent?> preview)
    {
        _preview = null;
        Browser.Preview(item =>
        {
            // The list is drawn after every key. The file is read only when the cursor moves to another one.
            string path = Browser.PathOf(item);
            if (_preview?.Path != path) _preview = (path, preview(Browser.Files, Browser.Files.Answer(path), item));
            return _preview!.Value.Shown;
        });
        return (TSelf)this;
    }

    /// <summary>Uses these paths instead of the disk, for example the files of an archive. The answer is one of them.</summary>
    public TSelf From(params IEnumerable<string> paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return From(paths.Select(path => new FileItem(path)));
    }

    /// <summary>Uses these files instead of the disk. The name of every one is its whole path, the folders are found in it.</summary>
    public TSelf From(params IEnumerable<FileItem> files)
    {
        ArgumentNullException.ThrowIfNull(files);
        Browser.Files = new ListedFiles(files);
        return (TSelf)this;
    }

    /// <summary>
    /// Asks the program for the files of every folder that is opened, for example of a server. The first folder is "/", and the
    /// function gives back null for a folder that does not exist.
    /// </summary>
    public TSelf From(Func<string, IEnumerable<FileItem>?> folder)
    {
        ArgumentNullException.ThrowIfNull(folder);
        Browser.Files = new AskedFiles(folder);
        return (TSelf)this;
    }

    // ------------------------------------------------------------------ state

    /// <summary>The folder that is open now.</summary>
    public string Folder => Browser.Folder;

    /// <summary>What the user typed to filter the folder.</summary>
    public string FilterText => Browser.FilterText;

    private protected override PromptStyle OwnLook => (_style ?? UI.Prompts.ListStyle).Question ?? base.OwnLook;

    private protected override bool IsAscii => (_style ?? UI.Prompts.ListStyle).Ascii || base.IsAscii;

    // The cursor stands on the default.
    private protected override string Aside => string.Empty;

    private protected override bool Ends(ConsoleKeyInfo key) => Browser.IsEnd(key);

    private protected override string? EnterDoes => Browser.EnterOpens ? Said("open") : null;

    private protected override bool EnterAnswers => !Browser.EnterOpens;

    private protected override (string Key, string What)[] ChangesWith => [Browser.Many ? ("Space", "choose") : ("↑↓", "choose")];

    // In a window it is a list like every other one, so what is typed there belongs to its filter and not to the program.
    private protected override bool IsTyping => ((IKeyTaker)Browser).IsTyping;

    private protected override IEnumerable<(string Key, string Text)> PartKeys =>
        [("↑↓", "move"), .. Browser.LineKeys(), .. IsTyping ? [("Esc", "show all")] : new[] { (UiScreen.LettersAreTaken ? "/" : "type", "to filter") }];

    private protected override bool LeavesFilter(ConsoleKeyInfo key) => Browser.EndsFilter(key);

    private protected override bool ShowsAll() => Browser.EndFilter();

    bool IFilteredByTyping.BeginFilter() => ((IFilteredByTyping)Browser).BeginFilter();

    private protected override bool Use(ConsoleKeyInfo key)
    {
        Browser.IsField = InForm;
        bool used = Browser.Key(key, out bool answers);
        AnswersNow = answers;
        return used;
    }

    private protected override bool Clicked(UiClick click)
    {
        bool used = Browser.Click(click, out bool answers);
        AnswersNow = answers;
        return used;
    }

    private protected override int WheelSteps => 3;

    private protected override void Clear() => Browser.Restart();

    private protected override Row Unanswered(UiTheme theme) => RowKit.Of(Said("(choose)"), theme.MutedStyle);

    /// <summary>A path that is shortened in the middle, so that the name of the file stays. In a form there is only room for the name.</summary>
    private protected Row PathInColor(string path, UiTheme theme)
    {
        if (InForm) return RowKit.Of(RowKit.Clean(Browser.NameOf(path)), theme.AccentStyle.Bold(false));
        int room = (Room > 0 ? Room : UI.Output.Width) - CharacterWidth.Width(LabelText) - 4;
        return Browser.InColor(path, Math.Max(12, room));
    }

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        Browser.Question = this;
        PromptParts list = Browser.View(theme, active);
        return With(theme, field: list.Field, body: list.Body, keys: room => Browser.KeyRow(theme, room));
    }
}
