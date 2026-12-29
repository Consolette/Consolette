namespace Consolette;

/// <summary>
/// Draws a slider. All places are between 0 and 1, so it does not matter which type of number the question has.
/// </summary>
internal sealed class SliderPicture(SliderStyle look, UiTheme theme, bool active)
{
    private const int Whole = 1_000_000; // the item of a click on the last column

    /// <summary>The places of the two ends. A slider for one value starts at 0.</summary>
    public double From { get; init; }

    public double To { get; init; }

    /// <summary>True for a slider with two knobs.</summary>
    public bool IsSpan { get; init; }

    /// <summary>The keys move the knob at the beginning.</summary>
    public bool OnFirst { get; init; }

    public (double From, Tone Tone)[] Zones { get; init; } = [];

    /// <summary>The words before and behind the line.</summary>
    public (string Low, string High) Ends { get; init; } = (string.Empty, string.Empty);

    /// <summary>The value as text, and the columns that the longest value needs.</summary>
    public string Value { get; init; } = string.Empty;

    public int ValueWidth { get; init; }

    /// <summary>The texts below the line, with their places.</summary>
    public IReadOnlyList<(double At, string Text)> Marks { get; init; } = [];

    /// <summary>The question that gets a click on a place of the line, or null when nobody can click.</summary>
    public IKeyTaker? Owner { get; init; }

    /// <summary>The item of a click on the knob at the beginning, and of one on the other knob.</summary>
    public const int FirstKnob = ClickMap.Nothing - 1, LastKnob = ClickMap.Nothing - 2;

    /// <summary>The place of a click, between 0 and 1, or null for something else.</summary>
    public static double? PlaceOf(UiClick click) => click.Item is >= 0 and <= Whole && !click.IsBehind ? click.Item / (double)Whole : null;

    /// <summary>Every column of the line is a place to click.</summary>
    public static Row Marked(Row line, int size, IKeyTaker? owner) => owner is null ? line : ClickMap.Each(line, owner, x => ItemAt(x, size));

    private static int ItemAt(int x, int size) => size < 2 ? 0 : (int)(Math.Min(x, size - 1L) * Whole / (size - 1));

    /// <summary>The line of this picture. A click on a knob takes it, and its value stays.</summary>
    private Row Marked(Row line, int size)
    {
        int from = IsSpan ? Place(From, size) : -1, to = Place(To, size);
        return Owner is null ? line : ClickMap.Each(line, Owner, x => x == from && (x != to || !OnFirst) ? FirstKnob : x == to ? LastKnob : ItemAt(x, size));
    }

    public UiStyle Strong => UiStyle.Plain.Color(ColorAt(To)).Bold(active);

    /// <summary>The color of a place: its zone decides, else the tone or the gradient.</summary>
    private UiColor ColorAt(double place)
    {
        if (Zones.Length == 0) return look.Gradient ? theme.Gradient.At(place) : look.Tone.Color(theme);
        Tone tone = Tone.Success;
        foreach ((double from, Tone zone) in Zones) tone = place >= from - 1e-9 ? zone : tone;
        return tone.Color(theme);
    }

    /// <summary>What is not filled: quiet, with a little of the color of its zone.</summary>
    private UiColor RestAt(double place) => Zones.Length == 0 ? theme.Border : theme.Border.Mix(ColorAt(place), 0.35);

    /// <summary>The line in one row, with the words at its ends and the value.</summary>
    public Row OneRow(int room, bool withValue = true)
    {
        int value = withValue ? ValueWidth + 2 : 0;
        int words = Words(Ends.Low) + Words(Ends.High);
        // In a narrow window the words go first, and then the line: the value says the most.
        if (room - value - words < 8) words = 0;
        int size = Math.Min(look.Longest - (withValue ? 0 : words), room - value - words);
        if (size < 5) return RowKit.Of(RowKit.Shorten(Value, room), Strong);
        var row = new Row();
        if (words > 0 && Ends.Low.Length > 0) row.Put(Ends.Low + " ", theme.MutedStyle);
        row.Put(Marked(Line(size), size));
        if (words > 0 && Ends.High.Length > 0) row.Put(" " + Ends.High, theme.MutedStyle);
        return withValue ? row.Put(RowKit.Space(ValueWidth - CharacterWidth.Width(Value) + 2), default).Put(Value, Strong) : row;

        static int Words(string text) => text.Length == 0 ? 0 : CharacterWidth.Width(text) + 1;
    }

    private Row Line(int size)
    {
        if (look.Shape == SliderShape.Bar)
        {
            // A bar for one value is the bar of the progress. With two ends it is drawn cell by cell.
            if (!IsSpan)
            {
                var bar = new ProgressBar().Style(look.Bar);
                if (Zones.Length > 0) bar.FillStyle(UiStyle.Plain.Color(ColorAt(To)));
                // Without colors the rest of the way must be seen too.
                if (PlainText.IsActive && look.Bar.Empty == ' ') bar.Empty('░');
                if (Zones.Length == 0 && look.Tone != Tone.Accent) bar.FillStyle(look.Tone.Style(theme).Bold(false));
                return bar.BarRow(size, To, TimeSpan.Zero, theme);
            }

            return Cells(size, x => (look.Bar.Fill, true), (char)(look.Bar.Empty == ' ' ? '░' : look.Bar.Empty), knobs: false);
        }

        if (look.Shape == SliderShape.Ramp) return Cells(size, x => ("▂▃▄▅▆▇█"[Math.Min(6, x * 7 / size)], true), '▁', knobs: false);
        return Cells(size, _ => (look.Fill, false), look.Rest, knobs: true);
    }

    private Row Cells(int size, Func<int, (char Glyph, bool Solid)> full, char empty, bool knobs)
    {
        var row = new Row();
        int from = Place(From, size), to = Place(To, size);
        for (int x = 0; x < size; x++)
        {
            double place = size < 2 ? 0 : x / (double)(size - 1);
            bool first = IsSpan && x == from, last = x == to;
            if (knobs && (first || last))
            {
                bool held = !IsSpan || (OnFirst ? first : last);
                UiColor color = look.Gradient || Zones.Length > 0 ? ColorAt(place) : look.Tone.Color(theme);
                // The knob that the keys do not move is an empty one.
                row.Put((held ? look.Knob : look.Ascii ? 'o' : '○').ToString(), UiStyle.Plain.Color(color).Bold(active && held));
                continue;
            }

            (char glyph, bool solid) = full(x);
            bool inside = solid ? (IsSpan ? x >= from : To > 0) && x <= to && (x < to || To > 0) : x > from && x < to || !IsSpan && x < to;
            row.Put((inside ? glyph : empty).ToString(), UiStyle.Plain.Color(inside ? ColorAt(place) : RestAt(place)));
        }

        return row;
    }

    private static int Place(double part, int size) => (int)Math.Round(part * (size - 1), MidpointRounding.AwayFromZero);

    /// <summary>The line with a scale below it, or null when there is no room for it.</summary>
    public List<Row>? WithScale(int room, int rows)
    {
        int size = Math.Min(room, look.Longest);
        if (rows < 2 || size < 12 || Marks.Count < 2) return null;
        // All texts, or the two ends and the middle, or only the ends.
        List<(int Column, int Start, string Text)> labels = Fitting(Marks);
        if (labels.Count < Marks.Count) labels = Fitting([.. Marks.Where((_, i) => i * 2 == Marks.Count - 1 || i == 0 || i == Marks.Count - 1)]);
        if (labels.Count < 3) labels = Fitting([Marks[0], Marks[^1]]);
        if (labels.Count < 2) return null;
        List<Row> picture = [Marked(Cells(size, _ => (look.Fill, false), look.Rest, knobs: true), size)];
        if (rows >= 3)
        {
            var ruler = new Row();
            for (int x = 0; x < size; x++) ruler.Put(labels.Exists(label => label.Column == x) ? "╵" : " ", theme.BorderStyle);
            picture.Add(ruler);
        }

        picture.Add(ChartLabels.Row(labels, 0, theme.MutedStyle));
        return picture;

        List<(int, int, string)> Fitting(IReadOnlyList<(double At, string Text)> marks) =>
            ChartLabels.Texts([.. marks.Select(mark => (Place(mark.At, size), mark.Text))], size, 0, 2);
    }

    /// <summary>The value in a filled field above the knob, or null when there is no room for it.</summary>
    public List<Row>? WithTag(int room, int rows)
    {
        int size = Math.Min(room, look.Longest), wide = CharacterWidth.Width(Value) + 2;
        if (rows < 2 || size < wide + 4) return null;
        // The words at the ends make the line shorter, and the value has to stand above the knob.
        int low = Ends.Low.Length == 0 ? 0 : CharacterWidth.Width(Ends.Low) + 1, high = Ends.High.Length == 0 ? 0 : CharacterWidth.Width(Ends.High) + 1;
        if (size - low - high < 8) low = high = 0;
        int at = low + Place(IsSpan ? (From + To) / 2 : To, size - low - high), start = Math.Clamp(at - (wide - 1) / 2, 0, size - wide);
        UiColor color = ColorAt(To);
        Row tag = RowKit.Of(RowKit.Space(start), default).Put("▐", color).Put(Value, RowKit.Filled(color).Bold()).Put("▌", color);
        return [tag, OneRow(size, withValue: false)];
    }
}
