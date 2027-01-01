namespace Consolette;

/// <summary>
/// The look of a question. Presets are in <see cref="PromptStyles"/>; make your own with
/// <c>PromptStyles.Simple with { Mark = "→" }</c>.
/// </summary>
public sealed record PromptStyle
{
    /// <summary>The sign before the question. Empty for none.</summary>
    public string Mark { get; init; } = "?";

    /// <summary>The sign before the answer that stays on the screen.</summary>
    public string DoneMark { get; init; } = "✓";

    /// <summary>The sign before a question that was not answered.</summary>
    public string CancelMark { get; init; } = "✗";

    /// <summary>What stands between the question and the answer.</summary>
    public string Gap { get; init; } = "  ";

    /// <summary>A frame around the answer with the question in its line, or null.</summary>
    public PaneStyle? Frame { get; init; }

    /// <summary>A line at the left side of everything, or null.</summary>
    public char? Side { get; init; }

    /// <summary>A line below the answer, or null.</summary>
    public char? Line { get; init; }

    /// <summary>The answer stands below the question, behind this sign. Null: beside the question when there is room.</summary>
    public string? Pointer { get; init; }

    /// <summary>The answer stands in a field with its own background.</summary>
    public bool Filled { get; init; }

    /// <summary>The question is a filled label.</summary>
    public bool Tag { get; init; }

    /// <summary>The color of the signs, lines and frames.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }
}

/// <summary>Ready-made looks for questions.</summary>
public static class PromptStyles
{
    /// <summary>Question and answer in one line. The default.</summary>
    public static PromptStyle Simple { get; } = new();

    /// <summary>A frame around the answer, the question stands in its line.</summary>
    public static PromptStyle Boxed { get; } = new() { Frame = PaneStyles.Rounded };

    /// <summary>The answer stands in a field with its own background, like on a web page.</summary>
    public static PromptStyle Filled { get; } = new() { Filled = true };

    /// <summary>A line below the answer, like on a paper form.</summary>
    public static PromptStyle Underlined { get; } = new() { Line = '─' };

    /// <summary>The answer stands below the question, behind an arrow.</summary>
    public static PromptStyle Arrow { get; } = new() { Pointer = "❯ " };

    /// <summary>A thick line at the left side.</summary>
    public static PromptStyle Bar { get; } = new() { Side = '┃' };

    /// <summary>The question is a filled label.</summary>
    public static PromptStyle Tag { get; } = new() { Tag = true, Gap = " " };

    /// <summary>A heavy double frame, for the one question that matters.</summary>
    public static PromptStyle Double { get; } = new() { Frame = PaneStyles.Double, Tone = Tone.Warning };

    /// <summary>ASCII characters only.</summary>
    public static PromptStyle Ascii { get; } = new() { Mark = ">", DoneMark = "*", CancelMark = "x", Gap = ": ", Ascii = true };

    /// <summary>Every preset.</summary>
    public static IReadOnlyList<PromptStyle> All { get; } = [Simple, Boxed, Filled, Underlined, Arrow, Bar, Tag, Double, Ascii];
}

/// <summary>What a question wants to show. The style decides where it stands.</summary>
internal sealed class PromptParts
{
    /// <summary>The question with its hints. Empty for a prompt that is only a field on somebody's own screen.</summary>
    public required Row Question { get; init; }

    /// <summary>The place for the answer in one row of at most so many columns, or null.</summary>
    public Func<int, Row>? Field { get; init; }

    /// <summary>True when the user types into the field.</summary>
    public bool IsTyped { get; init; }

    /// <summary>The columns the field needs to stand beside the question.</summary>
    public int FieldRoom { get; init; } = 14;

    /// <summary>What stands between question and field when it is not the gap of the style.</summary>
    public string? Gap { get; init; }

    /// <summary>What stands below, for example the items of a list, in a width and at most so many rows.</summary>
    public Func<int, int, List<Row>>? Body { get; init; }

    /// <summary>The most rows of the body in a form. A list scrolls, a calendar needs a few more rows.</summary>
    public int OpenRows { get; init; } = 6;

    /// <summary>A quiet explanation.</summary>
    public Row Help { get; init; } = [];

    /// <summary>What hangs below the field while the user types, in a width and at most so many rows. It takes the place of the help.</summary>
    public Func<int, int, List<Row>>? Below { get; init; }

    /// <summary>What is wrong with the answer.</summary>
    public string Problem { get; init; } = string.Empty;

    /// <summary>What the prompt is doing, for example checking the answer.</summary>
    public string Busy { get; init; } = string.Empty;

    /// <summary>The keys that work here, as one row.</summary>
    public Func<int, Row>? Keys { get; init; }

    /// <summary>The last answer was not good.</summary>
    public bool Refused { get; init; }
}

/// <summary>Puts the parts of a question together. All looks are made here, for every kind of question.</summary>
internal static class PromptLook
{
    /// <summary>The smallest width of a field that stands in a frame, on a line or on a background.</summary>
    private const int FieldWidth = 40;

    /// <summary>The rows of the question, at most <paramref name="limit"/> of them.</summary>
    public static List<Row> Draw(PromptParts parts, PromptStyle look, int width, int limit, UiTheme theme)
    {
        UiStyle main = parts.Refused ? theme.ErrorStyle : look.Tone.Style(theme).Bold(false);
        bool bare = parts.Question.Count == 0;
        bool framed = !bare && look.Frame is not null && width >= (parts.Body is null ? 12 : 20);
        bool side = !bare && look.Side is not null && width >= 8;
        int room = Math.Max(1, width - (framed ? 4 : side ? 2 : 0));
        int indent = bare || framed || side ? 0 : IndentOf(look, width);

        // 1. The question and the field.
        var top = new List<Row>();
        Row title = [];
        bool open = Beside(look) || width < 8;
        if (!bare && framed && parts.Question.Columns() + 6 <= width) title = parts.Question;
        else if (!bare) top.AddRange(Question(parts.Question, look, open ? indent : 0, room, main, theme));
        if (parts.Field is { } field)
        {
            if (bare) top.Add(field(room));
            else if (open) PutBeside(top, field, parts, look, indent, room);
            else top.AddRange(Below(field, look, room, main, theme));
        }

        // 2. What stands at the end: help or a problem, and the keys.
        var end = new List<Row>();
        List<Row> help = parts.Help.Count == 0 ? [] : Indented(TextLayout.Wrap(parts.Help, Math.Max(1, room - indent)), indent);
        var after = new List<Row>();
        if (parts.Busy.Length > 0) after.AddRange(Indented(RowKit.Wrap(parts.Busy, theme.MutedStyle, Math.Max(1, room - indent)), indent));
        else if (parts.Problem.Length > 0) after.AddRange(Problem(parts.Problem, look, room, theme));
        else if (Hanging() is { Count: > 0 } below) after.AddRange(below);
        else if (parts.Body is null) after.AddRange(help);
        if (parts.Body is not null) top.AddRange(help);
        if (parts.Keys?.Invoke(Math.Max(1, room - indent)) is { Count: > 0 } keys) end.AddRange(Indented([keys], indent));

        List<Row> Hanging()
        {
            int left = limit == int.MaxValue ? limit : limit - top.Count - (framed ? 2 : 0);
            return parts.Below is null || left < 1 ? [] : Indented(parts.Below(Math.Max(1, room - indent), left), indent);
        }

        // 3. The items get the rows that are left. The names of the keys go first when the window is too low.
        int others = top.Count + after.Count + end.Count + (framed ? 2 : 0);
        List<Row> Items() => parts.Body?.Invoke(room, limit == int.MaxValue ? limit : Math.Max(1, limit - others)) ?? [];
        List<Row> items = Items();
        if (end.Count > 0 && others + items.Count > limit)
        {
            others -= end.Count;
            end.Clear();
            items = Items();
        }

        if (parts.Body is not null)
        {
            if (look.Filled && !bare) items = [.. items.Select(row => row.Pad(Math.Min(room, RowKit.Widest(items) + 1)).On(theme.Surface))];
            top.AddRange(items);
        }

        if (framed)
        {
            int wide = Math.Max(Math.Max(RowKit.Widest(top), parts.Body is null ? FieldWidth : 0) + 4, title.Columns() + 6);
            List<Row> box = RowKit.Frame(top, Math.Min(width, wide), look.Frame!, main, theme, title);
            return Fit([.. box, .. Indented([.. after, .. end], 2)], limit);
        }

        List<Row> rows = [.. top, .. after, .. end];
        if (side) rows = [.. rows.Select(row => RowKit.Of(look.Side + " ", main).Put(row))];
        return Fit(rows, limit);
    }

    /// <summary>The answered question in one row.</summary>
    public static Row Done(Row question, Row answer, PromptStyle look, UiTheme theme) =>
        End(look.DoneMark, theme.SuccessStyle, question, answer, look, theme);

    /// <summary>The question that was not answered, in one row.</summary>
    public static Row Cancelled(Row question, string why, PromptStyle look, UiTheme theme) =>
        End(look.CancelMark, theme.ErrorStyle, question, RowKit.Of(why, theme.MutedStyle), look, theme);

    private static Row End(string mark, UiStyle color, Row question, Row answer, PromptStyle look, UiTheme theme)
    {
        if (UI.Plain) return PlainLooks.Pair(question, answer);
        Row row = mark.Length == 0 ? [] : RowKit.Of(mark + " ", color);
        return question.Count == 0 ? row.Put(answer) : row.Put(question.OnStyle(theme.TextStyle)).Put(look.Gap, theme.MutedStyle).Put(answer);
    }

    /// <summary>The columns of the sign before the question. What stands below begins behind them.</summary>
    public static int IndentOf(PromptStyle look, int width) => width < 8 || !Beside(look) || look.Mark.Length == 0 ? 0 : CharacterWidth.Width(look.Mark) + 1;

    private static bool Beside(PromptStyle look) =>
        look.Frame is null && look.Side is null && look.Line is null && look.Pointer is null && !look.Filled;

    private static List<Row> Question(Row question, PromptStyle look, int indent, int room, UiStyle main, UiTheme theme)
    {
        if (look.Tag && room > 4)
        {
            UiStyle filled = RowKit.Filled(main.Foreground).Bold();
            return [.. TextLayout.Wrap(question, room - 2).Select(row => RowKit.Of(" ", filled).Put(row.OnStyle(filled)).Put(" ", filled))];
        }

        List<Row> rows = Indented(TextLayout.Wrap(question, Math.Max(1, room - indent)), indent);
        if (indent > 0) rows[0][0] = new TextSegment(look.Mark + " ", main.Bold());
        return rows;
    }

    /// <summary>Puts the field behind the question, or below it when there is not enough room.</summary>
    private static void PutBeside(List<Row> rows, Func<int, Row> field, PromptParts parts, PromptStyle look, int indent, int room)
    {
        if (look.Tag) indent = 1;
        string gap = parts.Gap ?? (UI.Plain && PlainLooks.IsAsked(parts.Question) ? " " : look.Gap);
        int left = room - rows[^1].Columns() - gap.Length;
        // The room for typing belongs to the width of the question, so a pane around it does not become too narrow.
        if (left >= parts.FieldRoom) rows[^1].Put(gap, default).Put(field(left)).Pad(room - left + parts.FieldRoom);
        else if (field(Math.Max(1, room - indent)) is var below && (!UI.Plain || below.Any(part => !string.IsNullOrWhiteSpace(part.Text)))) rows.AddRange(Indented([below], indent));
    }

    private static List<Row> Below(Func<int, Row> field, PromptStyle look, int room, UiStyle main, UiTheme theme)
    {
        if (look.Pointer is { } pointer) return [RowKit.Of(pointer, main.Bold()).Put(field(Math.Max(1, room - pointer.Length)))];
        if (look.Line is { } line)
        {
            Row row = field(room);
            return [row, RowKit.Of(RowKit.Repeat(line, Math.Min(room, Math.Max(FieldWidth, row.Columns()))), main)];
        }

        if (look.Filled && room > 4)
        {
            Row row = field(room - 2);
            int wide = Math.Min(room, Math.Max(FieldWidth, row.Columns() + 2));
            UiStyle edge = theme.Surface;
            return
            [
                RowKit.Of(RowKit.Repeat('▄', wide), edge),
                new Row().Put(" ", default).Put(row).Pad(wide).On(theme.Surface),
                RowKit.Of(RowKit.Repeat('▀', wide), edge),
            ];
        }

        return [field(room)];
    }

    /// <summary>What is wrong, with a sign, so that it can be seen without colors too.</summary>
    private static List<Row> Problem(string text, PromptStyle look, int room, UiTheme theme)
    {
        if (UI.Plain) return RowKit.Wrap(PlainLooks.Error(text), theme.ErrorStyle, room);
        int indent = room < 8 ? 0 : CharacterWidth.Width(look.CancelMark) + 1;
        List<Row> rows = Indented(RowKit.Wrap(text, theme.ErrorStyle, Math.Max(1, room - indent)), indent);
        if (indent > 0) rows[0][0] = new TextSegment(look.CancelMark + " ", theme.ErrorStyle.Bold());
        return rows;
    }

    private static List<Row> Indented(List<Row> rows, int columns) =>
        columns == 0 ? rows : [.. rows.Select(row => RowKit.Of(RowKit.Space(columns), default).Put(row))];

    /// <summary>In a very low window the first rows go, because the place where the user types is at the end.</summary>
    private static List<Row> Fit(List<Row> rows, int limit)
    {
        if (rows.Count > limit) rows.RemoveRange(0, rows.Count - limit);
        return rows;
    }

    /// <summary>
    /// The keys and what they do: "↑↓ move   Enter choose   Esc cancel". What does not fit is left out. How to finish and how to leave are
    /// worth more than the arrows, which everybody tries; the way to finish is worth more than the text in front too. In words nothing is left out, but
    /// no text stands in front, because a key that changes it would say all of them again.
    /// </summary>
    public static Row Keys(int width, string before, UiTheme theme, params (string Key, string What)[] keys)
    {
        if (UI.Plain) return KeyHelp.Own(keys).InWords(theme);
        Row row = RowKit.Of(before, theme.AccentStyle.Bold(false));
        int used = row.Columns();
        (string Key, string What)[] said = [.. SaidKeys(keys)];
        int finish = Array.FindIndex(keys, key => key.Key == "Enter"), leave = Array.FindIndex(keys, key => key.Key == "Esc");
        List<int> shown = Fitting(arrows: true);
        if (Misses(finish) && Columns(finish) - Gap.Length <= width)
        {
            shown = Fitting(arrows: false);
            if (Misses(finish) && before.Length > 0) return Keys(width, string.Empty, theme, keys);
        }

        if (Misses(leave))
        {
            List<int> others = Fitting(arrows: false);
            others.Remove(leave);
            while (others.Count > 2 && Used(others) + Columns(leave) > width) others.RemoveAt(others.Count - 1);
            if (others.Count > 0 && Used(others) + Columns(leave) <= width) shown = [.. others.Append(leave).Order()];
        }

        foreach (int i in shown)
            row.Put(row.Count > 0 ? Gap : string.Empty, default).Put(ClickMap.Key(RowKit.Of(said[i].Key, theme.TextStyle).Put(" " + said[i].What, theme.MutedStyle), keys[i].Key));
        return row;

        bool Misses(int key) => key >= 0 && !shown.Contains(key);

        List<int> Fitting(bool arrows)
        {
            var some = new List<int>(said.Length);
            for (int i = 0; i < said.Length; i++)
            {
                if ((arrows || keys[i].What != "move") && Used(some) + Columns(i) <= width) some.Add(i);
            }

            return some;
        }

        // Every key has its gap here. Without a text in front of it the first one has none, so there is more room.
        int Columns(int i) => Gap.Length + CharacterWidth.Width(said[i].Key) + 1 + CharacterWidth.Width(said[i].What);
        int Used(List<int> some) => used + some.Sum(Columns) - (used == 0 ? Gap.Length : 0);
    }

    private const string Gap = "   ";

    /// <summary>A button. The chosen one is filled and has solid ends, so that it is a button without colors too.</summary>
    public static Row Button(string text, bool chosen, UiTheme theme, Tone tone = Tone.Accent)
    {
        if (!chosen) return RowKit.Of(" " + text + " ", theme.MutedStyle);
        UiColor color = tone.Color(theme);
        return RowKit.Of("▐", color).Put(text, RowKit.Filled(color).Bold()).Put("▌", color);
    }
}
