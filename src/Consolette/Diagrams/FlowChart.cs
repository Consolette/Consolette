namespace Consolette;

/// <summary>What a box of a <see cref="FlowChart"/> stands for. It decides the corners and the color.</summary>
public enum FlowShape
{
    /// <summary>A step.</summary>
    Step,

    /// <summary>A question with several ways out. It has a sign in front of its text.</summary>
    Decision,

    /// <summary>The start or the end.</summary>
    End,

    /// <summary>Something that keeps data, such as a file or a database.</summary>
    Data,
}

/// <summary>
/// Boxes with arrows. The boxes find their places by themselves: from left to right when there is room, else from the
/// top to the bottom, and as a list in a very narrow window.
/// <code>
/// new FlowChart().Link("Build", "Test").Link("Test", "Deploy", "ok").Link("Test", "Fix", "failed").Print();
/// </code>
/// </summary>
public sealed partial class FlowChart : UiBlock<FlowChart>
{
    private readonly List<FlowBox> _boxes = [];
    private readonly Dictionary<string, FlowBox> _names = [];
    private readonly List<FlowLink> _links = [];
    private FlowChartStyle _style = FlowChartStyles.Rounded;
    private bool? _across;
    private bool _backwards;
    private (int Width, FlowSpace Space, FlowPlan? Plan)? _last; // finding the places is the work, so the last result stays

    /// <summary>One box for every item. <paramref name="next"/> gives the names of the boxes that come after it.</summary>
    public static FlowChart From<T>(IEnumerable<T> items, Func<T, StyledLine> name, Func<T, IEnumerable<string>> next, Func<T, Tone>? tone = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(next);
        var chart = new FlowChart();
        T[] all = [.. items];
        foreach (T item in all) chart.Box(name(item).Plain(), tone: tone?.Invoke(item) ?? Tone.Default);
        foreach (T item in all)
        {
            foreach (string other in next(item) ?? []) chart.Link(name(item).Plain(), other);
        }

        return chart;
    }

    /// <summary>
    /// Reads a flow chart that is written in Mermaid, the way README files have them. A text that is something else throws
    /// <see cref="FormatException"/>.
    /// </summary>
    public static FlowChart FromMermaid(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return MermaidReader.Read(text, out string problem) ?? throw new FormatException(problem);
    }

    /// <summary>Draws an arrow from one box to another. A box that is not there yet is added.</summary>
    public FlowChart Link(string from, string to, StyledLine? label = null, Tone tone = Tone.Default) =>
        Link(from, to, label, tone, LineKind.Light, start: false, end: true);

    internal FlowChart Link(string from, string to, StyledLine? label, Tone tone, LineKind line, bool start, bool end)
    {
        var link = new FlowLink(Find(from), Find(to), Clean(label.Plain()).Replace('\n', ' '), tone, line, start, end);
        // The same way twice is one line with both texts.
        int twin = _links.FindIndex(old => old.From == link.From && old.To == link.To && old.Line == line && old.End == end && old.Start == start);
        if (twin < 0) _links.Add(link);
        else if (link.Label.Length > 0) _links[twin] = _links[twin] with { Label = _links[twin].Label.Length > 0 ? $"{_links[twin].Label}, {link.Label}" : link.Label };
        _last = null;
        return this;
    }

    /// <summary>Gives a box another text, a color or a shape. A box that is not there yet is added.</summary>
    public FlowChart Box(string name, StyledLine? text = null, Tone tone = Tone.Default, FlowShape shape = FlowShape.Step)
    {
        FlowBox box = Find(name);
        if (text is { IsEmpty: false }) box.Text = Clean(text.PlainText);
        (box.Tone, box.Shape) = (tone, shape);
        _last = null;
        return this;
    }

    /// <summary>The boxes stand below each other, as long as the window is wide enough.</summary>
    public FlowChart Down() => Turn(across: false, backwards: false);

    /// <summary>The boxes stand beside each other, as long as the window is wide enough.</summary>
    public FlowChart Across() => Turn(across: true, backwards: false);

    internal FlowChart Turn(bool across, bool backwards)
    {
        (_across, _backwards, _last) = (across, backwards, null);
        return this;
    }

    /// <summary>Applies a preset from <see cref="FlowChartStyles"/>.</summary>
    public FlowChart Style(FlowChartStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    internal bool HasBox(string name) => _names.ContainsKey(name);

    private protected override bool IsAscii => _style.Ascii;

    private FlowBox Find(string name)
    {
        name ??= string.Empty;
        if (_names.TryGetValue(name, out FlowBox? box)) return box;
        string text = Clean(name);
        box = new FlowBox(_boxes.Count) { Text = text.Length > 0 ? text : " " };
        _boxes.Add(box);
        _names.Add(name, box);
        return box;
    }

    private static string Clean(string? text) => CodeText.Clean(text).Trim();

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        if (_boxes.Count == 0) return RowKit.NoData(theme);
        FlowSpace space = _style.Space with { Ascii = _style.Ascii || theme.Glyphs == ThemeGlyphs.Ascii };
        if (_last is not { } last || last.Width != width || last.Space != space) _last = last = (width, space, Plan(width, space));
        return last.Plan is { } plan ? new FlowPainter(_style, theme).Draw(plan) : AsList(width, theme);
    }

    /// <summary>The first way that fits: the wanted direction, the other one, then both with shorter rows of text.</summary>
    private FlowPlan? Plan(int width, FlowSpace space)
    {
        if (_boxes.Count > 200 || _links.Count > 400) return null; // nobody can read such a picture
        var layers = FlowLayers.Of(_boxes, _links);
        if (layers.Nodes > 3000) return null;
        bool wanted = _across ?? true;
        foreach ((bool across, int text) in (ReadOnlySpan<(bool, int)>)[(wanted, 24), (wanted, 16), (!wanted, 24), (!wanted, 16), (wanted, 11), (!wanted, 11)])
        {
            var plan = FlowPlan.Of(layers, across, _backwards && across == wanted, text, space);
            if (plan.Width <= width && !plan.Tangled) return plan;
        }

        return null;
    }

    /// <summary>For a very narrow window: every box, and below it where its arrows go.</summary>
    private List<Row> AsList(int width, UiTheme theme)
    {
        var rows = new List<Row>();
        foreach (FlowBox box in _boxes)
        {
            List<FlowLink> links = _links.FindAll(link => link.From == box);
            if (links.Count == 0 && _links.Exists(link => link.To == box)) continue; // it stands behind an arrow
            rows.AddRange(TextLayout.Wrap(RowKit.Of(OneLine(box), FlowPainter.BoxStyle(box, _style, theme, theme.TextStyle).Bold()), width));
            for (int i = 0; i < links.Count; i++)
            {
                FlowLink link = links[i];
                bool last = i == links.Count - 1;
                Row text = RowKit.Of(OneLine(link.To), theme.TextStyle);
                if (link.Label.Length > 0) text = RowKit.Of(link.Label + ": ", FlowPainter.LabelStyle(link, theme)).Put(text);
                List<Row> own = TextLayout.Wrap(text, width > 6 ? width - 3 : width);
                for (int y = 0; y < own.Count; y++)
                    rows.Add(width > 6 ? RowKit.Of(y > 0 ? last ? "   " : "│  " : last ? "╰▶ " : "├▶ ", theme.BorderStyle).Put(own[y]) : own[y]);
            }
        }

        return rows;
    }

    private static string OneLine(FlowBox box) => box.Text.Replace('\n', ' ');
}

/// <summary>A box of a <see cref="FlowChart"/>.</summary>
internal sealed class FlowBox(int index)
{
    public int Index { get; } = index;
    public string Text = string.Empty;
    public Tone Tone;
    public FlowShape Shape;
}

/// <summary>A line between two boxes, with an arrow at its start, at its end, at both or at none.</summary>
internal sealed record FlowLink(FlowBox From, FlowBox To, string Label, Tone Tone, LineKind Line, bool Start, bool End);
