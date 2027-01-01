using System.Globalization;

namespace Consolette;

// The questions of UI.Plain. They are answered with a line of text, so a list shows a number for every item.

public abstract partial class ListPrompt<TSelf, T, TResult>
{
    /// <summary>More items than this are not read to anybody. The others are found with their names.</summary>
    private const int MostPlainItems = 40;

    private protected override string HowTo => (IsMulti ? Said("Type names or numbers with commas between them.") : Said("Type a name or a number.")) + (_makes is null ? "" : " " + Said("A new name is possible too."));

    private List<Row> PlainList(UiTheme theme, int room)
    {
        var rows = new List<Row>();
        int items = 0;
        foreach (Node node in _view)
        {
            string indent = room < 12 ? string.Empty : RowKit.Space(node.Depth * 2);
            Row row = RowKit.Of(indent, default);
            if (node.IsGroup)
            {
                rows.AddRange(TextLayout.Wrap(row.Put(node.Name!).Put(":", theme.MutedStyle), room));
                continue;
            }

            if (node.IsNew || ++items > MostPlainItems) continue;
            rows.AddRange(TextLayout.Wrap(row.Put(InWords(node, node.IsChosen ? Said("chosen") : string.Empty, theme)), room));
        }

        if (items == 0) rows.AddRange(RowKit.Wrap(LoadProblem.Length > 0 ? PlainLooks.Error(LoadProblem) : Nothing.Trim('(', ')'), theme.MutedStyle, room));
        if (items > MostPlainItems) rows.Add(RowKit.Of(Said($"... {items - MostPlainItems} more, type the beginning of a name"), theme.MutedStyle));
        return rows;
    }

    /// <summary>"3. Ham, chosen, from Parma": an item with all that its signs and its colors say.</summary>
    private Row InWords(Node node, string state, UiTheme theme)
    {
        var row = new Row();
        if (node.Number > 0 && (!IsSpoken || ListLook.Numbers)) row.Put(node.Number.ToString(CultureInfo.InvariantCulture) + ". ", theme.MutedStyle);
        row.Put(node.Name!);
        if (HasKeys && node.Key != '\0') row.Put(", " + Said($"key {node.Key}"), theme.MutedStyle);
        if (state.Length > 0) row.Put(", " + state, theme.SuccessStyle.Bold(false));
        if (node.Reason is { } reason) return row.Put(", " + Said($"not possible: {reason}"), theme.WarningStyle.Bold(false));
        return node.Description.Length > 0 ? row.Put(", " + node.Description, theme.MutedStyle) : row;
    }

    // ------------------------------------------------------------------ in a window

    /// <summary>What the user has done with an item, for somebody who does not see its sign: "chosen".</summary>
    private protected virtual string StateOf(Node node) => State(node) switch
    {
        0 => string.Empty,
        2 => Said("chosen"),
        _ => Said("some chosen"),
    };

    /// <summary>The keys work in a window, so the list says where the cursor is, and a branch that it is closed.</summary>
    private List<Row> SaidList(UiTheme theme, bool active, int room)
    {
        if (_view.Count == 0) return SaidWhenEmpty(theme, room);
        var rows = new List<Row>();
        (int first, int end) = PlainRows.PageOf(_at is null ? 0 : _view.IndexOf(_at), _view.Count);
        if (first > 0) rows.Add(PlainRows.MoreAbove(first, theme));
        for (int i = first; i < end; i++)
        {
            Node node = _view[i];
            int indent = room < 12 ? 0 : 2 * node.Depth;
            Row row = InWords(node, StateOf(node), theme);
            if (_folds && !node.IsNew && HasBelow(node))
            {
                if (!(IsFiltered ? node.LeadsToFound : node.IsUnfolded)) row.Put(", " + (node.HasValue || node.Size == 0 ? Said("closed") : Said($"closed, {node.Size} inside")), theme.MutedStyle);
            }
            else if (node.IsGroup) row.Put(":", theme.MutedStyle);

            PlainRows.Add(rows, TextLayout.Wrap(row, PlainRows.RoomFor(room, indent)), active && node == _at, theme, indent);
        }

        if (end < _view.Count) rows.Add(PlainRows.MoreBelow(_view.Count - end, theme));
        // Nobody sees that the list gets shorter while a text is typed.
        if (IsFiltered && FiltersItself) rows.Add(RowKit.Of(Said($"{_view.FindAll(node => node.Number > 0).Count:N0} of {_items:N0}"), theme.MutedStyle));
        if (_preview is not null && _at is { HasValue: true } now && _preview(now.Value)?.RowsFor(room) is { Count: > 0 } about) rows.AddRange([[], .. PlainRows.Start(about, theme)]);
        return rows;
    }

    private List<Row> SaidWhenEmpty(UiTheme theme, int room)
    {
        if (LoadProblem.Length > 0) return [.. RowKit.Wrap(PlainLooks.Error(LoadProblem.ReplaceLineEndings(" ")), theme.ErrorStyle.Bold(false), room), RowKit.Of(Said("Enter tries again"), theme.MutedStyle)];
        return RowKit.Wrap(IsLoading ? Said("loading") : _filter.Text.Length > 0 ? Said($"Nothing matches \"{_filter.Text}\"") : Nothing.Trim('(', ')'), theme.MutedStyle, room);
    }
}

public sealed partial class Arrange<T>
{
    private protected override string StateOf(Node node) => node == _held ? Said("taken") : string.Empty;

    private protected override string HowTo => Said("Type names or numbers in the new order with commas between them. The others follow.");
}

public abstract partial class FormPrompt<TSelf, TResult>
{
    private protected override string? HeadingOf(IQuestion question)
    {
        if (!_hasPages) return null;
        List<FormPage> pages = VisiblePages();
        int at = pages.FindIndex(page => page.Fields.Find(field => field.IsAsked)?.Question == question);
        return at < 0 ? null : Place(pages, at);
    }

    private static string Place(List<FormPage> pages, int at) => Said($"Page {at + 1} of {pages.Count}: {pages[at].Title.PlainText}");

    /// <summary>"Name: Ann" for every field, with its mistake below it. In a window one of them has the cursor, and a button can stand at the end.</summary>
    private List<Row> PlainBody(UiTheme theme, bool active, int room)
    {
        var rows = new List<Row>();
        List<FormPage> pages = VisiblePages();
        if (_hasPages && pages.Count > 0) rows.AddRange(RowKit.Wrap(Place(pages, pages.IndexOf(_page!)), theme.TextStyle.Bold(), room));
        int number = 0;
        foreach (Field field in _page!.Fields)
        {
            if (field.IsHidden) continue;
            if (field.Shown is { } shown)
            {
                rows.AddRange(shown.RowsFor(room));
                continue;
            }

            if (IsSpoken) Say(rows, field.Question, active && number++ == _at, room, theme);
            else
            {
                rows.AddRange(TextLayout.Wrap(PlainLooks.Pair(field.Question.Label(theme), field.Question.Summary(theme)), room));
                AddProblem(rows, field.Question.Inside(theme, false), room, theme);
            }
        }

        if (IsSpoken && HasButton) PlainRows.Add(rows, [RowKit.Of(ButtonText, theme.TextStyle)], OnButton && active, theme);
        return rows;
    }

    /// <summary>A field in a window. The one with the cursor shows what is typed, the items of its list, and its help.</summary>
    private static void Say(List<Row> rows, IQuestion question, bool isHere, int room, UiTheme theme)
    {
        PromptParts parts = question.Inside(theme, isHere);
        Row value = !isHere || (parts.Field is null && parts.Body is null) ? question.Summary(theme) : parts.Field?.Invoke(1000) ?? [];
        PlainRows.Add(rows, TextLayout.Wrap(PlainLooks.Pair(question.Label(theme), value), PlainRows.RoomFor(room)), isHere, theme);
        int indent = room < 12 ? 0 : 2;
        if (isHere && parts.Body is { } body) rows.AddRange(body(Math.Max(1, room - indent), int.MaxValue).Select(row => PlainRows.Indented(row, indent)));
        if (AddProblem(rows, parts, room, theme) || !isHere) return;
        if (parts.Below?.Invoke(Math.Max(1, room - indent), int.MaxValue) is { Count: > 0 } below) rows.AddRange(below.Select(row => PlainRows.Indented(row, indent)));
        else if (parts.Help.Count > 0) rows.AddRange(TextLayout.Wrap(parts.Help, room));
    }

    private static bool AddProblem(List<Row> rows, PromptParts parts, int room, UiTheme theme)
    {
        if (parts.Problem.Length == 0) return false;
        rows.AddRange(RowKit.Wrap(PlainLooks.Error(parts.Problem), theme.ErrorStyle.Bold(false), room));
        return true;
    }
}

public abstract partial class FilePrompt<TSelf, TResult>
{
    private protected override string HowTo => Said("Type a path.");
}

public sealed partial class TextArea
{
    /// <summary>The lines around the cursor. The row with the cursor has the mark, also when it is empty.</summary>
    private List<Row> SaidArea(UiTheme theme, bool active, int room)
    {
        int width = PlainRows.RoomFor(room);
        List<Row> text = Text.Length == 0 ? Example(theme, false, width) : [];
        int at = 0, count = Math.Max(1, text.Count);
        if (Text.Length > 0)
        {
            WrappedText wrapped = Wrapped(width);
            (at, count) = (wrapped.Find(CursorPosition).Row, wrapped.Rows.Count);
            text = [.. wrapped.Rows.Select((_, i) => wrapped.Show(i, -1, theme.TextStyle, default))];
        }

        _page = PlainRows.Page;
        (int first, int end) = PlainRows.PageOf(at, count);
        var rows = new List<Row>();
        if (first > 0) rows.Add(PlainRows.MoreAbove(first, theme));
        for (int i = first; i < end; i++)
        {
            Row row = i < text.Count ? text[i] : [];
            rows.Add(active && i == at ? PlainRows.Marked(row, theme) : row);
        }

        if (end < count) rows.Add(PlainRows.MoreBelow(count - end, theme));
        // The number of letters is interesting when there is not much room any more, and not after every key.
        if (Editor.MaxLength < int.MaxValue && Text.Length >= Editor.MaxLength * 0.9) rows.Add(RowKit.Of($"{Text.Length} / {Editor.MaxLength}", theme.MutedStyle));
        if ((_note.Length > 0 ? _note : active ? Editor.Note : string.Empty) is { Length: > 0 } note) rows.AddRange(RowKit.Wrap(note, theme.WarningStyle.Bold(false), room));
        return rows;
    }

    private protected override string HowTo => _enterSends ? string.Empty : OperatingSystem.IsWindows() ? Said("Ctrl+Z and Enter end the text.") : Said("Ctrl+D ends the text.");
}

public sealed partial class Toggles
{
    private protected override string StateOf(Node node) => State(node) switch
    {
        0 => Said("off"),
        2 => Said("on"),
        _ => Said("some on"),
    };

    private protected override string HowTo => Said("Type names with on or off, for example name=off, and commas between them.");
}

public sealed partial class Toggle
{
    private protected override bool IsDrawn => true;

    private protected override string HowTo => Said($"Type {_on} or {_off}.");
}

public sealed partial class Rating
{
    private protected override bool IsDrawn => true;

    private protected override string HowTo => Said($"Type a number from {_low} to {_high}.");
}

public abstract partial class SliderPrompt<TSelf, T, TResult>
{
    private protected override Row Told(UiTheme theme)
    {
        Row value = RowKit.Of(_typed.Text.Length > 0 ? _typed.Text : Text, theme.AccentStyle.Bold(false));
        return IsSpan ? value.Put(", " + (_onFirst ? Said("the lower one") : Said("the upper one")), theme.MutedStyle) : value;
    }

    private protected override bool IsDrawn => true;

    private protected override string HowTo =>
        IsSpan ? Said($"Type two numbers with a space between them, from {TextOf(_low, withUnit: false)} to {TextOf(_high)}.") : Said($"Type a number from {TextOf(_low, withUnit: false)} to {TextOf(_high)}.");
}

public sealed partial class ColorPicker
{
    private protected override Row Told(UiTheme theme) => _typed.Text.Length == 0 ? base.Told(theme) : RowKit.Of(_typed.Text + ", ", theme.TextStyle).Put(base.Told(theme));

    private protected override bool IsDrawn => true;

    private protected override string HowTo => Said("Type a name like orange or a value like #ff9e3d.");
}

public sealed partial class TimePicker
{
    private protected override Row Told(UiTheme theme) => Begun().InWords(theme);

    private protected override bool IsDrawn => true;

    private protected override string HowTo => Said("Type a time like 14:30.");
}

public abstract partial class DatePrompt<TSelf, TResult>
{
    private protected override Row Told(UiTheme theme) => DayRow(theme, active: true, 200);

    private protected override bool IsDrawn => true;

    private protected override string HowTo => Said("Type a date like 2026-12-28.");
}

public sealed partial class DateSpanPicker
{
    private protected override Row Told(UiTheme theme) => Field(theme, active: true, 200);

    private protected override string HowTo => Said("Type two dates like 2026-12-28 2026-12-31.");
}

public sealed partial class DateTimePicker
{
    private protected override Row Told(UiTheme theme) => IsTyping ? base.Told(theme)
        : RowKit.Of(TextOf(Day) + ", ", theme.AccentStyle.Bold(false)).Put(_onTime ? Time.InWords(theme) : RowKit.Of(Time.Text(), theme.TextStyle));

    private protected override string HowTo => Said("Type a date and a time like 2026-12-28 14:30.");
}

public sealed partial class Dialog
{
    /// <summary>The buttons below each other. The one that Enter presses has the mark.</summary>
    private List<Row> SaidButtons(UiTheme theme, bool active, int room)
    {
        var rows = new List<Row>();
        for (int i = 0; i < Buttons.Count; i++) PlainRows.Add(rows, RowKit.Wrap(Buttons[i].Text, theme.TextStyle, PlainRows.RoomFor(room)), active && !_inForm && i == At, theme);
        return rows;
    }

    private protected override string HowTo => Said($"Type {string.Join($" {Said("or")} ", Buttons.Select(button => button.Text))}.");
}
