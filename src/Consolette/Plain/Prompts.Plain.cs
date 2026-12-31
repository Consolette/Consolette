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
            row.Put(node.Number.ToString(CultureInfo.InvariantCulture) + ". ", theme.MutedStyle).Put(node.Name!);
            if (HasKeys && node.Key != '\0') row.Put(", " + Said($"key {node.Key}"), theme.MutedStyle);
            if (node.IsChosen) row.Put(", " + Said("chosen"), theme.SuccessStyle.Bold(false));
            if (node.Reason is { } reason) row.Put(", " + Said($"not possible: {reason}"), theme.WarningStyle.Bold(false));
            else if (node.Description.Length > 0) row.Put(", " + node.Description, theme.MutedStyle);
            rows.AddRange(TextLayout.Wrap(row, room));
        }

        if (items == 0) rows.AddRange(RowKit.Wrap(LoadProblem.Length > 0 ? PlainLooks.Error(LoadProblem) : Nothing.Trim('(', ')'), theme.MutedStyle, room));
        if (items > MostPlainItems) rows.Add(RowKit.Of(Said($"... {items - MostPlainItems} more, type the beginning of a name"), theme.MutedStyle));
        return rows;
    }
}

public sealed partial class Arrange<T>
{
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

    /// <summary>"Name: Ann" for every field, with its mistake below it.</summary>
    private List<Row> PlainBody(UiTheme theme, int room)
    {
        var rows = new List<Row>();
        List<FormPage> pages = VisiblePages();
        if (_hasPages && pages.Count > 0) rows.AddRange(RowKit.Wrap(Place(pages, pages.IndexOf(_page!)), theme.TextStyle.Bold(), room));
        foreach (Field field in _page!.Fields)
        {
            if (field.IsHidden) continue;
            if (field.Shown is { } shown)
            {
                rows.AddRange(shown.RowsFor(room));
                continue;
            }

            IQuestion question = field.Question;
            rows.AddRange(TextLayout.Wrap(PlainLooks.Pair(question.Label(theme), question.Summary(theme)), room));
            if (question.Inside(theme, false).Problem is { Length: > 0 } problem) rows.AddRange(RowKit.Wrap(PlainLooks.Error(problem), theme.ErrorStyle.Bold(false), room));
        }

        return rows;
    }
}

public abstract partial class FilePrompt<TSelf, TResult>
{
    private protected override string HowTo => Said("Type a path.");
}

public sealed partial class TextArea
{
    private protected override string HowTo => _enterSends ? string.Empty : OperatingSystem.IsWindows() ? Said("Ctrl+Z and Enter end the text.") : Said("Ctrl+D ends the text.");
}

public sealed partial class Toggles
{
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
    private protected override bool IsDrawn => true;

    private protected override string HowTo =>
        IsSpan ? Said($"Type two numbers with a space between them, from {TextOf(_low, withUnit: false)} to {TextOf(_high)}.") : Said($"Type a number from {TextOf(_low, withUnit: false)} to {TextOf(_high)}.");
}

public sealed partial class ColorPicker
{
    private protected override bool IsDrawn => true;

    private protected override string HowTo => Said("Type a name like orange or a value like #ff9e3d.");
}

public sealed partial class TimePicker
{
    private protected override bool IsDrawn => true;

    private protected override string HowTo => Said("Type a time like 14:30.");
}

public abstract partial class DatePrompt<TSelf, TResult>
{
    private protected override bool IsDrawn => true;

    private protected override string HowTo => Said("Type a date like 2026-12-28.");
}

public sealed partial class DateSpanPicker
{
    private protected override string HowTo => Said("Type two dates like 2026-12-28 2026-12-31.");
}

public sealed partial class DateTimePicker
{
    private protected override string HowTo => Said("Type a date and a time like 2026-12-28 14:30.");
}

public sealed partial class Dialog
{
    private protected override string HowTo => Said($"Type {string.Join($" {Said("or")} ", Buttons.Select(button => button.Text))}.");
}

public abstract partial class GridPrompt<TSelf, T, TResult>
{
    private const int MostPlainRows = 40;

    private protected override string HowTo => Seen.Chosen is null ? Said("Type a name or a number.") : Said("Type names or numbers with commas between them.");

    /// <summary>"1. api-1, Region: London, Load: 41.5" for every row.</summary>
    private List<Row> PlainRowsOf(View view, UiTheme theme, int room)
    {
        var rows = new List<Row>();
        GridRows<T> data = view.Rows;
        Grown<int> visible = data.Visible;
        for (int i = 0; i < Math.Min(visible.Length, MostPlainRows); i++)
        {
            int at = visible[i];
            Row row = RowKit.Of((at + 1).ToString(CultureInfo.InvariantCulture) + ". ", theme.MutedStyle);
            for (int c = 0; c < data.Columns.Count; c++)
            {
                string text = GridRows<T>.TextOf(data.Columns[c], data.Items[at]);
                if (c == 0) row.Put(text, theme.TextStyle);
                else row.Put(", ", theme.MutedStyle).Put(PlainLooks.Pair(data.Columns[c].Spec.Header.PlainText, RowKit.Of(text, theme.TextStyle), theme));
            }

            if (view.Chosen?.Contains(at) == true) row.Put(", " + Said("chosen"), theme.SuccessStyle.Bold(false));
            rows.AddRange(TextLayout.Wrap(row, room));
        }

        if (visible.Length == 0) rows.AddRange(RowKit.Wrap(_whenEmpty ?? Said("nothing to choose"), theme.MutedStyle, room));
        if (visible.Length > MostPlainRows) rows.Add(RowKit.Of(Said($"... {visible.Length - MostPlainRows} more, type the beginning of a name"), theme.MutedStyle));
        return rows;
    }
}
