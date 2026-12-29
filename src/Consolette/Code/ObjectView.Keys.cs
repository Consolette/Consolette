using Consolette.Rendering;

namespace Consolette;

// An object in a window: the user moves through it, opens and closes its parts.
public sealed partial class ObjectView : ILevelView
{
    private DataLevels? _levels;
    private long _picture;

    private DataLevels Levels => _levels ??= new DataLevels(json: false, (node, level, depth, items) => _read(node, level, depth, items, _hidden));

    private DataLook Look => new(_style.Shape, _style.Guides, _style.Compact, Numbers: false, _style.Ascii, _depth, _items);

    /// <summary>Folds the part with this path, or opens it: <c>.Fold("Customer.Address")</c>, <c>.Fold("Items[0]", false)</c>.</summary>
    public ObjectView Fold(string path, bool folded = true)
    {
        ArgumentNullException.ThrowIfNull(path);
        Levels.Fold(path, folded);
        return this;
    }

    /// <summary>Folds every part, or opens all with <c>FoldAll(false)</c>, also those that <see cref="Depth"/> has left out.</summary>
    public ObjectView FoldAll(bool folded = true)
    {
        Levels.Fold(null, folded);
        return this;
    }

    /// <summary>True when the part with this path is folded.</summary>
    public bool IsFolded(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        _ = Levels;
        return Root().Find(path) is { Folded: true };
    }

    /// <summary>The path of the value that the user is on in a window, for example <c>Customer.City</c>. Empty at the top.</summary>
    public string Current => _levels?.Path ?? string.Empty;

    /// <summary>
    /// Calls the program with the path and the value when the user presses Enter on a value: <c>.OnChoose((path, value) => Show(path))</c>. Enter opens
    /// and closes the parts. A value behind dots, see <see cref="Hide"/>, comes as null.
    /// </summary>
    public ObjectView OnChoose(Action<string, object?> chosen)
    {
        Levels.OnChoose = chosen is null ? null : node => chosen(node.Path, node.Source);
        return this;
    }

    /// <summary>Calls the program with the path when the user opens a part (true) or closes it (false).</summary>
    public ObjectView OnToggle(Action<string, bool> toggled)
    {
        Levels.OnToggle = toggled is null ? null : node => toggled(node.Path, !node.Folded);
        return this;
    }

    /// <summary>
    /// Gives a key of your own main loop to the view: the arrows move, open and close, Enter and the space bar switch, + opens everything and -
    /// closes it. Returns false when the key means nothing here. <c>UI.FullScreen(() => view)</c> does it by itself.
    /// </summary>
    public bool HandleKey(ConsoleKeyInfo key)
    {
        if (Levels.Root is null) Root();
        return Levels.TakeOwn(key);
    }

    /// <summary>
    /// Shows the object on the whole window, and the user opens and closes its parts until q or Esc. In a pipe, in a file and in a very simple terminal it
    /// is printed. Ctrl+C throws <see cref="OperationCanceledException"/>.
    /// </summary>
    public void Browse(CancellationToken cancellationToken = default) => LevelBrowser.Show(this, TitleText, cancellationToken);

    bool IKeyTaker.HasFocus { get => _levels?.HasFocus == true; set => Levels.HasFocus = value; }

    bool IKeyTaker.TakeKey(ConsoleKeyInfo key) => Levels.Take(key);

    bool IKeyTaker.TakeClick(UiClick click) => Levels.Click(click);

    IEnumerable<(string Key, string Text)> IKeyTaker.Keys => Levels.Keys;

    LevelList ILevelView.Levels => Fresh();

    bool ILevelView.HasLevels => true;

    bool ILevelView.HasOwnKeys => _levels?.HasOwnKeys == true;

    internal override bool WantsHeight => UiScreen.TakesKeys(this);

    /// <summary>The levels with the object as it is now. It is read once for a picture, also when a container measures it first.</summary>
    private DataLevels Fresh()
    {
        DataLevels levels = Levels;
        if (levels.Root is null || _picture != DrawPass.Number) Root();
        _picture = DrawPass.Number;
        return levels;
    }

    private List<Row> InWindow(int width, int height, UiTheme theme)
    {
        DataLevels levels = Fresh();
        (PaneStyle? frame, Row title) = FrameOf(levels.Root!, width, theme);
        return levels.InWindow(width, height, theme, frame, title);
    }
}
