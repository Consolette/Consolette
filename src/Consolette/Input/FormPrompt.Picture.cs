using System.Globalization;

namespace Consolette;

// The picture: labels on the left, fields on the right, and below every field its message or its open list.
public abstract partial class FormPrompt<TSelf, TResult>
{
    private int _top, _wide;

    private protected override PromptStyle OwnLook => UI.Prompts.Style == PromptStyles.Simple ? PromptStyles.Boxed : UI.Prompts.Style;

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        if (UI.Plain) return With(theme, body: (room, _) => PlainBody(theme, active, room), keys: room => LastLine(room, theme));
        return With(theme, body: (room, rows) => Body(theme, active, room, rows), keys: room => LastLine(room, theme));
    }

    private Row LastLine(int room, UiTheme theme)
    {
        (string, string) tab = ("Tab", "next"), enter = ("Enter", WhatEnterDoes), leave = ("Esc", "cancel"), back = ("Shift+Tab", "back");
        (string, string)[] change = ChangesWith;
        if (change.Length == 0) return PromptLook.Keys(room, string.Empty, theme, tab, enter, leave, back);
        // Nobody guesses that the space bar turns a switch, and where the arrows change the answer they do not go to the next field. With little room this is
        // worth more than Tab, because Enter goes to the next field too.
        bool fits = PromptLook.Keys(int.MaxValue, string.Empty, theme, [tab, enter, .. change, leave]).Columns() <= room;
        return PromptLook.Keys(room, string.Empty, theme, fits ? [tab, enter, .. change, leave, back] : [enter, .. change, leave]);
    }

    /// <summary>True at the last place of the last page, where Enter sends the form.</summary>
    private bool Sends => PageBeside(1) is null && _at + 1 >= Places;

    private string WhatEnterDoes => Here?.Question.EnterDoes ?? (Sends ? SendWord : _at + 1 < Stops.Count || PageBeside(1) is null ? Said("next field") : Said("next page"));

    /// <summary>The word of the button as the name of a key: "Save" is "save", and "OK" stays as it is.</summary>
    private string SendWord => _submit is not { Length: > 0 } word ? Said("send") : word.Length > 1 && char.IsUpper(word[1]) ? word : char.ToLowerInvariant(word[0]) + word[1..];

    private string ButtonText => PageBeside(1) is not null ? Said("Next") : _submit is { Length: > 0 } ? _submit : Said("Submit");

    /// <summary>One field with everything that belongs to it.</summary>
    private readonly record struct Block(List<Row> Rows, bool HasCursor);

    private List<Row> Body(UiTheme theme, bool active, int room, int left)
    {
        // All labels count, also the hidden ones and those of other pages, so the fields stay in their column.
        int widest = 0;
        foreach (Field field in All) widest = Math.Max(widest, field.Question.Label(theme).Columns());
        // Label and field stand side by side when the field keeps at least half of the row.
        bool beside = room >= 28 && widest + 4 <= room / 2;
        int column = beside ? widest + 4 : 2;
        List<Block> blocks = Blocks(theme, active, room, beside, column, most: int.MaxValue);
        int needed = blocks.Sum(block => block.Rows.Count);
        // In a low window the fields are more important than the names of the pages.
        List<Row> head = Head(theme, room);
        if (head.Count + Math.Min(needed, 4) > left) head = [];
        left -= head.Count;
        // An open list gives rows back when the window is low.
        if (needed > left) blocks = Blocks(theme, active, room, beside, column, Math.Max(Math.Clamp(left - 1, 1, 2), left - 5));
        List<Row> all = Fit(blocks, left, theme);
        // The width does not depend on what is typed, and in a frame that fits exactly the labels stay at the side.
        if (beside && all.Count > 0) all[0] = all[0].Pad(Math.Max(28, (widest + 4) * 2));
        if (head.Count == 0) return all;
        _wide = Math.Min(room, Math.Max(_wide, RowKit.Widest(all)));
        head[0] = head[0].Pad(_wide); // the frame does not become smaller on the next page
        return [.. head, .. all];
    }

    /// <summary>Where the user is: the pages in one row and an empty row below them.</summary>
    private List<Row> Head(UiTheme theme, int room)
    {
        List<FormPage> pages = VisiblePages();
        if (!_hasPages || pages.Count == 0) return [];
        var steps = new Steps();
        foreach (FormPage page in pages) steps.Add(page.Title);
        steps.Current(pages.IndexOf(_page!)).Style(Look.Ascii || theme.Glyphs == ThemeGlyphs.Ascii ? StepsStyles.Ascii : HeadLook);
        List<Row> rows = steps.RowsFor(room);
        if (rows.Count > 1) rows = steps.Style(StepsStyles.Dots).RowsFor(room);
        return [.. rows, []];
    }

    private static readonly StepsStyle HeadLook = new() { Shape = StepsShape.Inline };

    private List<Block> Blocks(UiTheme theme, bool active, int room, bool beside, int column, int most)
    {
        var blocks = new List<Block>();
        bool clicks = UiScreen.TakesClicks(this);
        int number = 0;
        foreach (Field field in _page!.Fields)
        {
            if (field.IsHidden) continue;
            if (field.Shown is { } shown)
            {
                blocks.Add(new Block(shown.RowsFor(room), false));
                continue;
            }

            bool here = active && number++ == _at;
            List<Row> rows = FieldRows(theme, field.Question, here, beside, column, room, most);
            if (clicks) ClickMap.Mark(rows, (IKeyTaker)field.Question);
            blocks.Add(new Block(rows, here));
        }

        if (HasButton)
        {
            string text = $" {ButtonText} ";
            Row button = OnButton && active ? PromptLook.Button(text, true, theme)
                : RowKit.Of("[", theme.MutedStyle).Put(text, theme.TextStyle).Put("]", theme.MutedStyle);
            if (clicks) button = ClickMap.Mark(button, this, 0);
            blocks.Add(new Block([RowKit.Of(OnButton && active ? "▸ " : "  ", theme.AccentStyle).Pad(column - 1).Put(button)], OnButton && active));
        }

        return blocks;
    }

    private static List<Row> FieldRows(UiTheme theme, IQuestion question, bool here, bool beside, int column, int room, int most)
    {
        PromptParts parts = question.Inside(theme, here);
        UiStyle color = parts.Refused ? theme.ErrorStyle.Bold(false) : here ? theme.AccentStyle.Bold(false) : theme.TextStyle;
        Row label = RowKit.Of(here ? "▸ " : "  ", color.Bold()).Put(question.Label(theme).Select(s => s.Style == theme.TextStyle ? new TextSegment(s.Text, here ? color.Bold() : color) : s).ToList());
        var rows = new List<Row>();
        int inner = Math.Max(1, room - column - 1);
        if (beside) label = label.Cut(column - 2).Pad(column);
        else rows.AddRange(TextLayout.Wrap(label.Skip(1), Math.Max(1, room - 2)).Select((row, i) => RowKit.Of(i == 0 && here ? "▸ " : "  ", color.Bold()).Put(row)));

        Row value;
        if (parts.IsTyped && parts.Body is { } text)
        {
            // A text with several lines: all of it while the user types, else its first line.
            int wide = inner + 1;
            List<Row> area = here ? text(Math.Max(1, wide - 2), most) : [question.Summary(theme).Cut(Math.Max(1, wide - 2))];
            area = [.. area.Select(row => wide > 6 ? RowKit.Of(" ", default).Put(row).Pad(here ? RowKit.Widest(area) + 2 : Math.Min(wide, 40)).On(theme.Surface) : RowKit.Of(" ", default).Put(row))];
            if (!beside) rows.AddRange(area.Select(row => RowKit.Of("  ", default).Put(row)));
            else rows.AddRange(area.Select((row, i) => (i == 0 ? label : RowKit.Of(RowKit.Space(column), default)).Put(row)));
            return [.. rows, .. Notes()];
        }

        if (parts.Field is { } field && parts.Body is null)
        {
            // Everything in this column starts below the first letter of the typed text.
            int wide = Math.Min(inner + 1, 40);
            value = parts.IsTyped && wide > 6 ? RowKit.Of(" ", default).Put(field(wide - 2)).Pad(wide).On(theme.Surface) : RowKit.Of(" ", default).Put(field(inner));
        }
        else
        {
            value = RowKit.Of(" ", default).Put(here && parts.Field is { } filter ? filter(inner) : question.Summary(theme).Cut(Math.Max(1, inner - 2)).Put(" ▼", theme.MutedStyle));
        }

        rows.Add(beside ? label.Put(value) : RowKit.Of("  ", default).Put(value));
        Row indent = RowKit.Of(RowKit.Space(column + 1), default);
        if (here && parts.Body is { } body)
        {
            // An open list: a few rows, the rest scrolls. A picture that is too wide for this column may use the whole form.
            List<Row> open = body(inner, Math.Min(most, parts.OpenRows));
            if (open.Count > 0) rows.AddRange(open.Select(row => new Row(indent).Put(row)));
            else rows.AddRange(body(Math.Max(1, room - 2), Math.Min(most, parts.OpenRows)).Select(row => RowKit.Of("  ", default).Put(row)));
        }

        return [.. rows, .. Notes()];

        // What is wrong, or the help of the field with the cursor.
        IEnumerable<Row> Notes()
        {
            Row left = RowKit.Of(RowKit.Space(column + 1), default);
            if (parts.Problem.Length > 0)
            {
                return RowKit.Wrap(parts.Problem, theme.ErrorStyle.Bold(false), Math.Max(1, inner - 2)).Select((row, i) => new Row(left).Put(i == 0 ? "✗ " : "  ", theme.ErrorStyle).Put(row));
            }

            if (here && parts.Below?.Invoke(inner, parts.OpenRows) is { Count: > 0 } below) return below.Select(row => new Row(left).Put(row));
            return here && parts.Help.Count > 0 ? TextLayout.Wrap(parts.Help, inner).Select(row => new Row(left).Put(row)) : [];
        }
    }

    /// <summary>
    /// One empty row between the fields when there is room. When the window is lower than the form, the empty rows go
    /// first, and then only the part around the cursor is shown.
    /// </summary>
    private List<Row> Fit(List<Block> blocks, int left, UiTheme theme)
    {
        if (blocks.Count == 0) return [RowKit.Of(Said("(no fields)"), theme.MutedStyle)];
        // A message or an open list below a field is already a border to the next one.
        List<Row> rows = [];
        int all = blocks.Sum(block => block.Rows.Count) + blocks.Count - 1;
        bool loose = all <= left;
        int from = 0, to = 0;
        for (int i = 0; i < blocks.Count; i++)
        {
            if (loose && i > 0) rows.Add([]);
            if (blocks[i].HasCursor) (from, to) = (rows.Count, rows.Count + blocks[i].Rows.Count);
            rows.AddRange(blocks[i].Rows);
        }

        if (rows.Count <= left) return rows;
        // Two rows say how many rows are hidden, but the open field is more important.
        bool tight = left < 4 || to - from > left - 2;
        int room = tight ? left : left - 2;
        if (from < _top) _top = from;
        if (to > _top + room) _top = Math.Min(from, to - room);
        _top = Math.Clamp(_top, 0, rows.Count - room);
        List<Row> shown = rows.GetRange(_top, room);
        if (tight) return shown;
        int after = rows.Count - _top - room;
        shown.Insert(0, More("↑", _top, theme));
        shown.Add(More("↓", after, theme));
        return shown;
    }

    private static Row More(string arrow, int rows, UiTheme theme) =>
        rows == 0 ? [] : RowKit.Of("  " + (rows == 1 ? Said($"{arrow} 1 more row") : Said($"{arrow} {rows} more rows")), theme.MutedStyle);
}
