using System.Diagnostics.CodeAnalysis;
using System.Globalization;

namespace Consolette;

/// <summary>One command of a <see cref="Palette"/>.</summary>
/// <param name="Text">What it does, for example "Open file".</param>
/// <param name="Keys">The keys that run it without the list, for example "o" or "Ctrl+S". Empty: none.</param>
/// <param name="Action">What to do.</param>
public sealed record PaletteCommand(string Text, string Keys, Action Action)
{
    /// <summary>The keys that run it without the list. A key that nobody can press throws <see cref="ArgumentException"/>.</summary>
    public string Keys { get; init => field = KeyText.Checked(value, nameof(Keys)); } = KeyText.Checked(Keys, nameof(Keys));
}

/// <summary>
/// All commands of a program in one list to search, like in an editor:
/// <code>
/// var palette = new Palette().Add("Open file", "o", Open).Add("Save", "Ctrl+S", Save);
/// while (screen.ReadKey() is var key &amp;&amp; key.Key != ConsoleKey.Q) palette.Run(key);
/// </code>
/// Ctrl+P opens it over the picture, letters may be left out while searching, Enter runs the command. The keys of a command also work
/// while the list is closed.
/// </summary>
public sealed class Palette : ListPrompt<Palette, PaletteCommand, PaletteCommand>
{
    private const int LeastColumns = 44, MostRows = 12;

    private PaletteStyle? _look;
    private string[] _keys = ["Ctrl+P"];
    private string? _hint;

    /// <summary>Creates the list.</summary>
    public Palette(StyledLine? title = null, IInputReader? reader = null) : base(title ?? Said("Commands"), reader) => Show(command => command.Text);

    /// <summary>
    /// Adds a command. Its key works also while the list is closed, see <see cref="Run(ConsoleKeyInfo)"/>: "o", "Ctrl+S", "Alt+Enter" or
    /// "F5". Most terminals send Ctrl only together with letters.
    /// </summary>
    public Palette Add(StyledLine text, string keys, Action action)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text?.PlainText, nameof(text));
        ArgumentNullException.ThrowIfNull(action);
        return Items(new PaletteCommand(text.PlainText, KeyText.Checked(keys, nameof(keys)), action));
    }

    /// <summary>Adds a command without a key of its own.</summary>
    public Palette Add(StyledLine text, Action action) => Add(text, string.Empty, action);

    /// <summary>
    /// Adds a command for every item of a list: <c>.Add(themes, t => "Theme " + t.Name, t => UI.Theme = t)</c>. The last function gives the key of a
    /// command.
    /// </summary>
    public Palette Add<T>(IEnumerable<T> items, Func<T, StyledLine> text, Action<T> run, Func<T, string>? keys = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(run);
        foreach (T item in items) Add(text(item), keys?.Invoke(item) ?? string.Empty, () => run(item));
        return this;
    }

    /// <summary>Sets the keys that open the list. Without this it is Ctrl+P. <c>.OpenWith("Ctrl+K", ":")</c></summary>
    public Palette OpenWith(params string[] keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        _keys = [.. keys.Select(key => KeyText.Checked(key, nameof(keys)))];
        return this;
    }

    /// <summary>Shows a quiet text as long as nothing is typed.</summary>
    public Palette Placeholder(StyledLine text)
    {
        _hint = text.Plain();
        return this;
    }

    /// <summary>Applies a preset from <see cref="PaletteStyles"/>.</summary>
    public Palette Style(PaletteStyle style)
    {
        _look = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    // ------------------------------------------------------------------ running

    /// <summary>Opens the list and runs the command that the user chooses. Returns false after Esc.</summary>
    public bool Run()
    {
        if (!TryAsk(out PaletteCommand? command)) return false;
        command.Action(); // the picture is given back already
        return true;
    }

    /// <summary>
    /// Gives a key of the program to the commands: Ctrl+P opens the list, and the key of a command runs it at once. Returns false when
    /// the key is not for a command, so the program can use it.
    /// </summary>
    public bool Run(ConsoleKeyInfo key)
    {
        if (UiScreen.IsPasted(key)) return false;
        if (_keys.Any(name => KeyText.Matches(name, key)))
        {
            Run();
            return true;
        }

        if (All.FirstOrDefault(node => node.IsOpen && KeyText.Matches(node.Value.Keys, key)) is not { } found) return false;
        found.Value.Action();
        return true;
    }

    // ------------------------------------------------------------------ the list

    private PaletteStyle Shape => _look ?? (UI.Prompts.Style.Ascii ? PaletteStyles.Ascii : PaletteStyles.Editor);

    private protected override bool IsAscii => Shape.Ascii || base.IsAscii;

    private protected override (OverlayStyle Look, Spot Spot, bool Wide)? OnTop => (Shape.Overlay, Shape.Spot, Shape.Wide);

    private protected override bool ShowsField => true;

    // A program that has no commands yet shows an empty list, not a line on top of its picture.
    private protected override string? NothingToAsk() => null;

    private protected override string FieldHint => _hint ?? Said("type to search");

    private protected override (string Key, string What)[] KeyNames => [("Enter", "run"), ("Esc", "close")];

    private protected override void DefaultChanged(PaletteCommand value) => GoTo(value);

    private protected override void Take(Node node) => AnswersNow = true;

    private protected override bool OneClickTakes => true;

    private protected override bool TryRead([MaybeNullWhen(false)] out PaletteCommand answer, out string problem) =>
        Select<PaletteCommand>.One(this, out answer, out problem);

    private protected override Row Describe(PaletteCommand answer, UiTheme theme) => RowKit.Of(RowKit.Clean(answer.Text), theme.AccentStyle.Bold(false));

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
        PaletteStyle look = Shape;
        PromptParts parts = Inside(theme, active);
        UiStyle main = look.Tone.Style(theme).Bold(false);
        var frame = new Frame(look.Frame, theme) { Sides = 1 };
        bool onScreen = UiScreen.Of(UI.Output) is not null;
        Row help = onScreen || !KeysShown ? [] : PromptLook.Keys(width - 2, string.Empty, theme, ("↑↓", "move"), ("Enter", "run"), ("Esc", "close"));

        // Everything is shown when it fits. In a low window the parts that are only nice go first.
        int wanted = Math.Min(MostRows, Math.Max(1, All.Count));
        int around = frame.Down + (parts.Question.Count > 0 && (look.Frame.Sides & PaneSides.Top) == 0 ? 1 : 0);
        bool fits = (width >= 12 ? around + (look.Line ? 1 : 0) : 0) + 1 + wanted + (help.Count > 0 ? 1 : 0) <= limit;
        bool framed = width >= 12 && (fits || limit >= 5);
        int room = Math.Max(1, width - (framed ? frame.Across : 0));

        // The size belongs to all commands and not to the ones that are found, so the frame stands still while somebody types.
        int names = All.Select(node => node.Depth * 2 + node.Name!.Columns()).DefaultIfEmpty(0).Max(), keys = All.Select(node => KeyWidth(node, look)).DefaultIfEmpty(0).Max();
        int inner = look.Wide && onScreen ? room : Math.Min(room, Math.Max(LeastColumns, names + keys + 5));
        Row title = framed ? [.. parts.Question.Select(s => new TextSegment(s.Text, s.Style == theme.TextStyle.Bold() ? main.Bold() : s.Style))] : [];

        bool line = look.Line && framed && (fits || limit >= 7);
        int others = (framed ? around : 0) + (line ? 1 : 0) + 1;
        bool showKeys = help.Count > 0 && (fits || limit > others + 3);
        int count = fits ? wanted : Math.Clamp(limit - others - (showKeys ? 1 : 0), 0, wanted);

        string number = FilterText.Length > 0 ? FilteredItems.Count.ToString(CultureInfo.InvariantCulture) : string.Empty;
        int sign = CharacterWidth.Width(look.Sign) + 1;
        var rows = new List<Row> { RowKit.Of(look.Sign + " ", main.Bold()).Put(FilterRow(theme, active, Math.Max(1, inner - sign - number.Length - 1))) };
        if (number.Length > 0 && inner > 20) rows[0] = rows[0].Pad(inner - number.Length).Put(number, theme.MutedStyle);
        if (line) rows.Add([]);
        List<Row> list = List(theme, look, inner, count);
        rows.AddRange(list);

        if (framed)
        {
            // Without its own colors the frame has the main one.
            UiStyle? border = look.Frame.BorderTone is null && !look.Frame.Gradient ? main : null;
            rows = new Frame(look.Frame, theme) { Sides = 1, Title = title, Border = border }.Around(rows, inner + frame.Across);
            int at = (title.Count > 0 || (look.Frame.Sides & PaneSides.Top) != 0 ? 1 : 0) + 1;
            if (line) rows[at] = Divider(rows[at], look.Frame, theme);
        }

        if (showKeys) rows.Add(RowKit.Of("  ", default).Put(help));
        if (rows.Count > limit) rows.RemoveRange(limit, rows.Count - limit);
        return rows;
    }

    /// <summary>The line below the search text. It begins and ends at the frame.</summary>
    private static Row Divider(Row row, PaneStyle frame, UiTheme theme)
    {
        int width = row.Columns(), left = (frame.Sides & PaneSides.Left) != 0 ? 1 : 0, right = (frame.Sides & PaneSides.Right) != 0 ? 1 : 0;
        return End(row.Take(0, left), "├┠╟").Put(RowKit.Repeat(frame.Ascii ? '-' : '─', width - left - right), theme.BorderStyle).Put(End(row.Take(width - right, width), "┤┨╢"));

        // The line grows out of the frame when there is a character for it.
        static Row End(Row edge, string joints) => [.. edge.Select(s => new TextSegment(s.Text switch
        {
            "│" => joints[..1], "┃" => joints[1..2], "║" => joints[2..], _ => s.Text,
        }, s.Style))];
    }

    private static int KeyWidth(Node node, PaletteStyle look) =>
        !node.HasValue || node.Value.Keys.Length == 0 ? 0 : CharacterWidth.Width(node.Value.Keys) + (look.KeyCaps ? 2 : 0);

    private List<Row> List(UiTheme theme, PaletteStyle look, int inner, int count)
    {
        var rows = new List<Row>();
        IReadOnlyList<Node> view = Visible;
        if (view.Count == 0 && count > 0) rows.Add(RowKit.Of("  " + Said("Nothing found"), theme.MutedStyle).Cut(inner));
        int first = FirstOf(Math.Max(1, count));
        bool bar = view.Count > count && count > 1 && inner > 8;
        bool clicks = BeginClicks();
        for (int i = first; i < Math.Min(view.Count, first + count); i++)
        {
            Row row = ItemRow(theme, look, view[i], bar ? inner - 1 : inner);
            rows.Add(clicks ? ClickMap.Mark(row, this, i) : row);
        }

        if (bar)
        {
            // A thin mark at the side shows which part of the list this is.
            int size = Math.Max(1, rows.Count * count / view.Count), start = (rows.Count - size) * first / (view.Count - count);
            for (int i = start; i < start + size; i++) rows[i] = rows[i].Pad(inner - 1).Put("┃", theme.MutedStyle);
        }

        while (rows.Count < count) rows.Add([]);
        return rows;
    }

    private Row ItemRow(UiTheme theme, PaletteStyle look, Node node, int inner)
    {
        bool current = node == Current;
        UiStyle main = look.Tone.Style(theme).Bold(false);
        bool closed = !node.IsGroup && !node.IsOpen;
        Row name = node.IsGroup ? node.Name!.OnStyle(theme.MutedStyle) : Highlighted(theme, node, current && look.Mark != PaletteMark.Filled, closed, main);
        int wide = KeyWidth(node, look), room = inner - 3 - (wide > 0 && inner >= 20 ? wide + 1 : 0);
        Row row = RowKit.Of(RowKit.Space(node.Depth * 2), default).Put(FoldSign(node, theme.MutedStyle)).Put(name).Cut(Math.Max(1, room)).Pad(Math.Max(1, room));
        if (wide > 0 && inner >= 20) row.Put(" ", default).Put(look.KeyCaps ? RowKit.Of("[", theme.BorderStyle).Put(node.Value.Keys, theme.TextStyle).Put("]", theme.BorderStyle) : RowKit.Of(node.Value.Keys, theme.MutedStyle));
        if (!current) return RowKit.Of("  ", default).Put(row);
        return look.Mark switch
        {
            PaletteMark.Filled => RowKit.Of("▐ ", main).Take(0, 1).Put(RowKit.Of(" ", default).Put(row).OnStyle(RowKit.Filled(main.Foreground).Bold())).Put("▌", main),
            PaletteMark.Soft => RowKit.Of("▸ ", main.Bold()).Put(row).Pad(inner).OnSelection(theme),
            PaletteMark.Bar => RowKit.Of("▌ ", main).Put(row).Pad(inner).OnSelection(theme),
            _ => RowKit.Of("▸ ", main.Bold()).Put(row),
        };
    }
}
