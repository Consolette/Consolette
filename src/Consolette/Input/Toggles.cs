using System.Globalization;

namespace Consolette;

/// <summary>
/// Many switches on one screen: <c>new Toggles("Settings").Add("Dark mode", true).Add("Sounds").Ask()</c>. Space turns the
/// current one, and on the name of a group all of its switches. The answer says for every name if it is on:
/// <c>answer["Dark mode"]</c>.
/// </summary>
public sealed partial class Toggles : ListPrompt<Toggles, string, IReadOnlyDictionary<string, bool>>
{
    private readonly OrderedDictionary<string, bool> _start = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _about = new(StringComparer.OrdinalIgnoreCase);
    private ToggleStyle _look = ToggleStyles.Line;
    private bool _started;

    /// <summary>Creates the question.</summary>
    public Toggles(StyledLine? label = null, IInputReader? reader = null) : base(label, reader) => Describe(name => _about.GetValueOrDefault(name));

    /// <summary>Creates a list that reads from <paramref name="reader"/>.</summary>
    public Toggles(IInputReader reader) : this(null, reader)
    {
    }

    /// <summary>Adds a switch. The quiet text behind it is optional.</summary>
    public Toggles Add(string name, bool on = false, StyledLine? about = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        if (!_start.TryAdd(name, on)) throw new ArgumentException($"There is already a switch \"{name}\".", nameof(name));
        _about[name] = about.Plain();
        Items(name);
        // What the program sets is the answer of a user who changes nothing.
        return Default(new OrderedDictionary<string, bool>(_start, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Applies a preset from <see cref="ToggleStyles"/> to the switches.</summary>
    public Toggles Style(ToggleStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return Changed();
    }

    /// <summary>True when the switch with this name is on now.</summary>
    public bool IsOn(string name) => Switches().TryGetValue(name, out bool on) && on;

    private OrderedDictionary<string, bool> Switches()
    {
        Prepare();
        var all = new OrderedDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (Node node in All)
        {
            if (!node.IsGroup) all[node.Value] = node.IsChosen;
        }

        return all;
    }

    private void Prepare()
    {
        if (_started) return;
        _started = true;
        foreach (Node node in All) node.IsChosen = !node.IsGroup && _start.GetValueOrDefault(node.Value);
    }

    private protected override void DefaultChanged(IReadOnlyDictionary<string, bool> value)
    {
        foreach ((string name, bool on) in value) _start[name] = on;
        _started = false;
    }

    private protected override PromptStyle OwnLook => _look.Question ?? base.OwnLook;

    private protected override bool IsAscii => _look.Ascii || base.IsAscii;

    private protected override bool IsMulti => true;

    // ------------------------------------------------------------------ the picture

    private ToggleStyle Short => _look with { Words = false };

    private protected override int SwitchWidth => ToggleText.Picture(Short, true, Said("on"), Said("off"), ThemeManager.Current).Columns();

    private protected override Row Switch(Node node, UiTheme theme) => State(node) == 1
        ? ToggleText.Picture(Short with { On = _look.Some, Buttons = false }, true, Said("on"), Said("off"), theme).Aligned(SwitchWidth, TextAlignment.Center)
        : ToggleText.Picture(Short, node.IsGroup ? State(node) == 2 : node.IsChosen, Said("on"), Said("off"), theme);

    private protected override (string, string)[] KeyNames => [(IsFiltered ? "Tab" : "Space", "switch"), ("Enter", "done"), ("Esc", "cancel"), ("Ctrl+A", "all")];

    private protected override (string Key, string What)[] ChangesWith => IsFiltered ? [] : [("Space", "switch")];

    private protected override string Count
    {
        get
        {
            OrderedDictionary<string, bool> all = Switches();
            return Said($"{all.Values.Count(on => on)} of {all.Count} on");
        }
    }

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        Prepare();
        return base.Inside(theme, active);
    }

    // ------------------------------------------------------------------ keys

    private protected override bool Use(ConsoleKeyInfo key)
    {
        Prepare();
        if (IsChoice(key))
        {
            if (Current is { } node) Take(node);
            return true;
        }

        if (key.Key is ConsoleKey.LeftArrow or ConsoleKey.RightArrow && Current is { } one && !(Folds && one.IsGroup))
        {
            Set([one, .. Below(one)], key.Key == ConsoleKey.RightArrow);
            return true;
        }

        if (key.Key != ConsoleKey.A || (key.Modifiers & ConsoleModifiers.Control) == 0) return base.Use(key);
        Turn([.. Visible]);
        return true;
    }

    private protected override void Take(Node node) => Turn([node, .. Below(node)]);

    /// <summary>Turns all of them on, or off when all are on already.</summary>
    private static void Turn(List<Node> nodes) => Set(nodes, !nodes.TrueForAll(node => !node.IsOpen || node.IsChosen));

    private static void Set(List<Node> nodes, bool on)
    {
        foreach (Node node in nodes)
        {
            if (node.IsOpen) node.IsChosen = on;
        }
    }

    // ------------------------------------------------------------------ the answer

    private protected override bool TryRead(out IReadOnlyDictionary<string, bool> answer, out string problem)
    {
        (answer, problem) = (Switches(), string.Empty);
        return true;
    }

    private protected override Row Describe(IReadOnlyDictionary<string, bool> answer, UiTheme theme)
    {
        List<string> on = [.. answer.Where(one => one.Value).Select(one => one.Key)];
        if (on.Count == 0) return RowKit.Of(answer.Count == 0 ? Said("(nothing)") : Said("all off"), theme.MutedStyle);
        int shown = on.Count > 4 ? 3 : on.Count;
        Row row = RowKit.Of(RowKit.Clean(string.Join(", ", on.Take(shown))), theme.AccentStyle.Bold(false));
        if (shown < on.Count) row.Put(" " + Said($"and {on.Count - shown} more"), theme.MutedStyle);
        return row.Put(" " + Said("on"), theme.MutedStyle);
    }

    /// <summary>In a pipe: "Dark mode=off, Sounds=on". A name alone means on, and the others stay.</summary>
    private protected override string? ReadLine(string line)
    {
        Prepare();
        foreach (string part in NamesIn(line, after: '='))
        {
            int at = part.LastIndexOf('=');
            if (Find(at < 0 ? part : part[..at], out Node? node) is { } problem) return problem;
            if (at >= 0 && ToggleText.Read(part[(at + 1)..].Trim(), Said("on"), Said("off")) is null) return Said($"Please write {node!.Plain}=on or {node.Plain}=off.");
            node!.IsChosen = at < 0 || ToggleText.Read(part[(at + 1)..].Trim(), Said("on"), Said("off")) == true;
        }

        return null;
    }

    private protected override void Clear()
    {
        base.Clear();
        _started = false;
    }
}
