using System.Text.Json;

namespace Consolette;

// JSON in a window: the user moves through it, opens and closes the groups.
public sealed partial class JsonView : ILevelView
{
    private DataLevels? _levels;

    private DataLevels Levels => _levels ??= new DataLevels(json: true, (node, level, depth, items) => Read((JsonElement)node.Source!, node.Name, node.IsItem, level, depth, items, _hidden));

    private DataLook Look => new(_style.Shape, _style.Guides, _compact ?? _style.Compact, _numbers ?? _style.Numbers, _style.Ascii, _depth, _items);

    /// <summary>Folds the group with this path, or opens it: <c>.Fold("customer.address")</c>, <c>.Fold("items[0]", false)</c>.</summary>
    public JsonView Fold(string path, bool folded = true)
    {
        ArgumentNullException.ThrowIfNull(path);
        Levels.Fold(path, folded);
        return this;
    }

    /// <summary>Folds every group, or opens all with <c>FoldAll(false)</c>, also those that <see cref="Depth"/> has left out.</summary>
    public JsonView FoldAll(bool folded = true)
    {
        Levels.Fold(null, folded);
        return this;
    }

    /// <summary>True when the group with this path is folded.</summary>
    public bool IsFolded(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        return _json is { } json && Root(json).Find(path) is { Folded: true };
    }

    /// <summary>The path of the value that the user is on in a window, for example <c>customer.city</c>. Empty at the top.</summary>
    public string Current => _levels?.Path ?? string.Empty;

    /// <summary>
    /// Calls the program with the path and the value when the user presses Enter on a value: <c>.OnChoose((path, value) => Show(path))</c>. Enter opens
    /// and closes the groups. A value behind dots, see <see cref="Hide"/>, is not given.
    /// </summary>
    public JsonView OnChoose(Action<string, JsonElement> chosen)
    {
        Levels.OnChoose = chosen is null ? null : node => chosen(node.Path, node.IsSecret ? default : At(node));
        return this;
    }

    /// <summary>Calls the program with the path when the user opens a group (true) or closes it (false).</summary>
    public JsonView OnToggle(Action<string, bool> toggled)
    {
        Levels.OnToggle = toggled is null ? null : node => toggled(node.Path, !node.Folded);
        return this;
    }

    /// <summary>
    /// Gives a key of your own main loop to the view: the arrows move, open and close, Enter and the space bar switch, + opens everything and -
    /// closes it. Returns false when the key means nothing here. <c>UI.FullScreen(() => json)</c> does it by itself.
    /// </summary>
    public bool HandleKey(ConsoleKeyInfo key)
    {
        return _json is { } json && Fresh(json).TakeOwn(key);
    }

    /// <summary>The value of a node. A name can be there twice, so the place counts.</summary>
    private JsonElement At(DataNode node)
    {
        if (node.Above is not { } above) return _json!.Value;
        JsonElement group = At(above);
        int place = above.Children!.IndexOf(node);
        if (group.ValueKind == JsonValueKind.Array) return group[place];
        foreach (JsonProperty property in group.EnumerateObject())
        {
            if (place-- == 0) return property.Value;
        }

        return default;
    }

    /// <summary>
    /// Shows the JSON on the whole window, and the user opens and closes the groups until q or Esc. In a pipe, in a file and in a very simple terminal it
    /// is printed. Ctrl+C throws <see cref="OperationCanceledException"/>.
    /// </summary>
    public void Browse(CancellationToken cancellationToken = default) => LevelBrowser.Show(this, TitleText, cancellationToken);

    bool IKeyTaker.HasFocus { get => _levels?.HasFocus == true; set => Levels.HasFocus = value; }

    bool IKeyTaker.TakeKey(ConsoleKeyInfo key) => Levels.Take(key);

    bool IKeyTaker.TakeClick(UiClick click) => Levels.Click(click);

    IEnumerable<(string Key, string Text)> IKeyTaker.Keys => Levels.Keys;

    LevelList ILevelView.Levels => Fresh(_json!.Value);

    bool ILevelView.HasLevels => _json is not null;

    bool ILevelView.HasOwnKeys => _levels?.HasOwnKeys == true;

    internal override bool WantsHeight => UiScreen.TakesKeys(this);

    /// <summary>The levels with the data as the settings want it now.</summary>
    private DataLevels Fresh(JsonElement json)
    {
        DataLevels levels = Levels;
        Root(json);
        return levels;
    }

    private List<Row> InWindow(int width, int height, UiTheme theme)
    {
        return Fresh(_json!.Value).InWindow(width, height, theme, width < 14 ? null : _style.Frame, _style.Frame is null ? [] : TitleRow(theme, theme.HeadingStyle));
    }
}
