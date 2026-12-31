using System.Diagnostics.CodeAnalysis;
using Consolette.Rendering;

namespace Consolette;

/// <summary>One entry of a <see cref="Menu"/>.</summary>
/// <param name="Text">What it does, for example "Open".</param>
/// <param name="Action">The work. The menu is closed before it begins.</param>
/// <param name="Tone">The color of the text.</param>
/// <param name="Keys">The key that runs it while the menu is open, for example "Del". It stands at the right side. Empty: none.</param>
public sealed record MenuEntry(string Text, Func<Task> Action, Tone Tone = Tone.Default, string Keys = "")
{
    /// <summary>The key that runs it while the menu is open. A key that nobody can press throws <see cref="ArgumentException"/>.</summary>
    public string Keys { get; init => field = KeyText.Checked(value, nameof(Keys)); } = KeyText.Checked(Keys, nameof(Keys));

    /// <summary>A line stands above it.</summary>
    internal bool HasLine { get; init; }
}

/// <summary>
/// A short list of things to do with what the user points at:
/// <code>
/// new DataGrid&lt;Server>(servers).OnMenu((menu, server) => menu
///     .Add("Open", () => Open(server))
///     .Add("Restart", () => Restart(server))
///     .Line()
///     .Add("Remove", () => Remove(server), Tone.Error));
/// </code>
/// The right button of the mouse opens it at the pointer, Shift+F10 at the row with the cursor. A letter goes to the next entry that begins with it, and
/// Esc or a click beside the menu closes it. It can also be asked like every other question:
/// <c>new Menu("What now?").Add("Open", Open).Add("Save", Save).Run()</c>.
/// </summary>
public sealed class Menu : ListPrompt<Menu, MenuEntry, MenuEntry>
{
    private const int LeastFramed = 12;

    private MenuStyle? _look;
    private bool _line;
    private int _from; // the first row that is shown when the window is too low for all of them

    /// <summary>Creates an empty menu. A title stands in its frame.</summary>
    public Menu(StyledLine? title = null, IInputReader? reader = null) : base(title, reader) => Show(entry => entry.Text).Filter(false).WrapAround();

    /// <summary>Adds an entry: <c>.Add("Remove", () => Remove(server), Tone.Error)</c>.</summary>
    public Menu Add(StyledLine text, Action action, Tone tone = Tone.Default) => Add(text, string.Empty, action, tone);

    /// <summary>
    /// The same with work that waits: <c>.Add("Restart", async () => await server.Restart())</c>. In a window that runs by itself everything goes on meanwhile.
    /// </summary>
    public Menu Add(StyledLine text, Func<Task> action, Tone tone = Tone.Default) => Add(text, string.Empty, action, tone);

    /// <summary>Adds an entry with a key that runs it while the menu is open: <c>.Add("Remove", "Del", () => Remove(server))</c>. It stands at the right side.</summary>
    public Menu Add(StyledLine text, string keys, Action action, Tone tone = Tone.Default)
    {
        ArgumentNullException.ThrowIfNull(action);
        return Add(text, keys, () =>
        {
            action();
            return Task.CompletedTask;
        }, tone);
    }

    /// <summary>Adds an entry with a key and with work that waits.</summary>
    public Menu Add(StyledLine text, string keys, Func<Task> action, Tone tone = Tone.Default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text?.PlainText, nameof(text));
        ArgumentNullException.ThrowIfNull(action);
        var entry = new MenuEntry(text.PlainText, action, tone, keys) { HasLine = _line };
        _line = false;
        return Items(entry);
    }

    /// <summary>Draws a line before the next entry.</summary>
    public Menu Line()
    {
        _line = true;
        return this;
    }

    /// <summary>Applies a preset from <see cref="MenuStyles"/>.</summary>
    public Menu Style(MenuStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    // ------------------------------------------------------------------ running

    /// <summary>Opens the menu and runs the entry that the user chooses. Returns false after Esc and after a click beside it, and when nothing stands in it.</summary>
    public bool Run()
    {
        if (All.Count == 0 || !TryAsk(out MenuEntry? entry)) return false;
        entry.Action().GetAwaiter().GetResult();
        return true;
    }

    /// <summary>The place in a window that it belongs to: it opens below it, or above it. Null: in the middle.</summary>
    private (int Column, int Row)? At { get; init; }

    /// <summary>Fills a menu and asks it. False when nothing stands in it, so it does not open. <paramref name="entry"/> is what the user has chosen, or null.</summary>
    /// <param name="fill">What the program puts into it.</param>
    /// <param name="at">The place in a window that it belongs to, or null.</param>
    /// <param name="reader">Where the keys come from, or null for the terminal.</param>
    /// <param name="name">What it is for. Its frame says it when it does not stand there.</param>
    /// <param name="entry">The entry that the user has chosen.</param>
    internal static bool Ask(Action<Menu> fill, (int Column, int Row)? at, IInputReader? reader, string name, out MenuEntry? entry)
    {
        Menu menu = new Menu(at is null && name.Length > 0 ? name : null, reader) { At = at }.LeaveNothing();
        fill(menu);
        entry = null;
        if (menu.All.Count == 0) return false;
        menu.TryAsk(out entry);
        return true;
    }

    // ------------------------------------------------------------------ the list

    private MenuStyle Shape => _look ?? (UI.Prompts.Style.Ascii ? MenuStyles.Ascii : MenuStyles.Rounded);

    private protected override bool IsAscii => Shape.Ascii || base.IsAscii;

    private protected override LayerPlace? OnTop => new(Shape.Overlay, Spot.Center) { At = At };

    private protected override bool IsMenu => true;

    // Whoever opens a menu has the next step in the hand. Nothing waits for an answer.
    private protected override string WaitsFor => string.Empty;

    private protected override (string Key, string What)[] KeyNames => [("Enter", "run"), ("Esc", "close")];

    private protected override void DefaultChanged(MenuEntry value) => GoTo(value);

    private protected override void Take(Node node) => AnswersNow = true;

    private protected override bool OneClickTakes => true;

    private protected override bool Use(ConsoleKeyInfo key)
    {
        if (key.KeyChar > ' ' || key.Key is ConsoleKey.Delete or ConsoleKey.Insert or (>= ConsoleKey.F1 and <= ConsoleKey.F24) || key.Modifiers != 0)
        {
            if (Visible.FirstOrDefault(node => node.IsOpen && KeyText.Matches(node.Value.Keys, key)) is { } found)
            {
                GoTo(found);
                return AnswersNow = true;
            }

            if (Letter(key)) return true;
        }

        return base.Use(key);
    }

    /// <summary>Goes to the next entry that begins with this letter. It never runs one: the same letter can be typed once too often.</summary>
    private bool Letter(ConsoleKeyInfo key)
    {
        if ((key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0 || !char.IsLetterOrDigit(key.KeyChar)) return false;
        IReadOnlyList<Node> view = Visible;
        string typed = Fuzzy.Fold(key.KeyChar.ToString());
        for (int i = 1, at = IndexOf(Current); i <= view.Count; i++)
        {
            Node node = view[(at + i) % view.Count];
            if (!node.IsOpen || !node.Folded.StartsWith(typed, StringComparison.Ordinal)) continue;
            GoTo(node);
            return true;
        }

        return false;
    }

    private int IndexOf(Node? node)
    {
        IReadOnlyList<Node> view = Visible;
        for (int i = 0; i < view.Count; i++)
        {
            if (view[i] == node) return i;
        }

        return -1;
    }

    /// <summary>The entry below the pointer is the current one.</summary>
    private protected override void Hovered(UiClick click) => GoTo(HitBy(click));

    // One turn of the wheel goes to the next entry: a menu is short.
    private protected override int WheelSteps => 1;

    private protected override bool TryRead([MaybeNullWhen(false)] out MenuEntry answer, out string problem) =>
        Select<MenuEntry>.One(this, out answer, out problem);

    private protected override Row Describe(MenuEntry answer, UiTheme theme) => RowKit.Of(RowKit.Clean(answer.Text), theme.AccentStyle.Bold(false));

    private protected override string? ReadLine(string line)
    {
        if (line.Trim().Length == 0 && HasDefault) return null;
        string? problem = Find(line, out Node? node);
        GoTo(node);
        return problem;
    }

    // ------------------------------------------------------------------ the picture

    private protected override List<Row> Paint(UiTheme theme, bool active, int width, int limit)
    {
        PromptParts parts = Inside(theme, active);
        IReadOnlyList<Node> view = Visible;
        if (UI.Plain || view.Count == 0) return base.Paint(theme, active, width, limit);
        MenuStyle look = Shape;
        bool ascii = IsAscii || theme.Glyphs == ThemeGlyphs.Ascii;
        Row help = UiScreen.Of(UI.Output) is not null || !KeysShown ? [] : PromptLook.Keys(width - 2, string.Empty, theme, ("↑↓", "move"), ("Enter", "run"), ("Esc", "close"));

        // In a low window the names of the keys go first, then the frame, and then the list scrolls.
        Row title = parts.Question;
        int wanted = view.Count + view.Skip(1).Count(node => node.Value.HasLine);
        var frame = new Frame(look.Frame, theme) { Sides = 0, Title = title, Border = look.Frame is { BorderTone: null, Gradient: false } ? theme.BorderStyle : null };
        bool framed = width >= LeastFramed && limit >= frame.Down + Math.Min(3, wanted);
        int around = framed ? frame.Down : 0;
        bool names = help.Count > 0 && limit >= around + wanted + 1;
        int count = Math.Clamp(limit - around - (names ? 1 : 0), 1, wanted);

        PaletteMark mark = PlainText.Colors == ColorMode.None ? PaletteMark.Arrow : look.Mark;
        int sign = mark == PaletteMark.Arrow ? 2 : 1, bar = count < wanted ? 1 : 0;
        int text = view.Max(node => node.Name!.Columns()), beside = view.Max(node => CharacterWidth.Width(BesideOf(node)));
        int inner = Math.Min(sign + text + (beside > 0 ? beside + 3 : 0) + 1 + bar, Math.Max(1, width - (framed ? frame.Across : 0)));
        inner = Math.Max(inner, Math.Min(framed && title.Count > 0 ? title.Columns() + 6 - frame.Across : 0, Math.Max(1, width - frame.Across)));

        List<Row> all = Entries(theme, mark, look, inner - bar, active, out int current, out List<int> lines);
        _from = Math.Clamp(_from, Math.Max(0, current - count + 1), Math.Max(0, Math.Min(current, wanted - count)));
        List<Row> rows = all.GetRange(_from, count);
        if (bar > 0) RowMarks.Bar(rows, inner - 1, _from, count, wanted, theme, ascii);
        if (framed)
        {
            rows = frame.Around(rows, inner + frame.Across);
            int first = ((look.Frame.Sides & PaneSides.Top) != 0 || title.Count > 0 ? 1 : 0) - _from;
            foreach (int line in lines)
            {
                if (line >= _from && line < _from + count) rows[first + line] = frame.Divided(rows[first + line]);
            }
        }

        if (UiScreen.TakesClicks(this)) ClickMap.Mark(rows, this); // the frame and the lines belong to it too
        if (names) rows.Add(RowKit.Of("  ", default).Put(help));
        return rows;
    }

    private static string BesideOf(Node node) => node.Reason is { } reason ? $"({reason})" : node.Value.Keys;

    /// <summary>All rows, also the ones that a low window does not show, with the place of the current one and of the lines.</summary>
    private List<Row> Entries(UiTheme theme, PaletteMark mark, MenuStyle look, int inner, bool active, out int current, out List<int> lines)
    {
        IReadOnlyList<Node> view = Visible;
        var rows = new List<Row>(view.Count + 4);
        (current, lines) = (0, []);
        bool clicks = BeginClicks();
        for (int i = 0; i < view.Count; i++)
        {
            Node node = view[i];
            if (i > 0 && node.Value.HasLine)
            {
                lines.Add(rows.Count);
                rows.Add(RowKit.Of(RowKit.Repeat('─', inner), theme.BorderStyle));
            }

            if (node == Current) current = rows.Count;
            Row row = EntryRow(theme, mark, look, node, inner, active);
            rows.Add(clicks ? ClickMap.Mark(row, this, i) : row);
        }

        return rows;
    }

    private Row EntryRow(UiTheme theme, PaletteMark mark, MenuStyle look, Node node, int inner, bool active)
    {
        Tone tone = node.Value.Tone;
        UiStyle main = (tone == Tone.Default ? look.Tone : tone).Style(theme).Bold(false);
        UiStyle color = !node.IsOpen ? theme.MutedStyle : tone == Tone.Default ? theme.TextStyle : main;
        int sign = mark == PaletteMark.Arrow ? 2 : 1, right = inner > sign + node.Name!.Columns() ? 1 : 0, room = Math.Max(1, inner - sign - right);
        string beside = BesideOf(node);
        int needs = beside.Length == 0 ? 0 : CharacterWidth.Width(beside) + 2;
        if (needs > 0 && room - needs < Math.Min(node.Name!.Columns(), 6)) (beside, needs) = (string.Empty, 0); // the name is more important
        Row name = RowKit.Of(node.Plain, color).Cut(room - needs).Pad(room - needs);
        if (needs > 0) name.Put("  ", default).Put(beside, theme.MutedStyle);
        name = name.Pad(room).Put(RowKit.Space(right), default);
        if (node != Current || !active) return RowKit.Of(RowKit.Space(sign), default).Put(name).Cut(inner);
        return mark switch
        {
            PaletteMark.Filled => RowKit.Of(" ", default).Put(name).Cut(inner).OnStyle(RowKit.Filled(main.Foreground).Bold()),
            PaletteMark.Soft => RowKit.Of(" ", default).Put(name).Cut(inner).OnSelection(theme),
            PaletteMark.Bar => RowKit.Of("▌", main).Put(name).Cut(inner).OnSelection(theme),
            _ => RowKit.Of("▸ ", main.Bold()).Put(name).Cut(inner),
        };
    }
}
