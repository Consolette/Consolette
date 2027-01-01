using System.Globalization;

namespace Consolette;

// What components say without a drawing.

public sealed partial class Badge
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        var row = new Row();
        foreach ((StyledLine? label, StyledLine value, Tone tone) in _items)
        {
            if (row.Count > 0) row.Put(", ", theme.MutedStyle);
            row.Put(PlainLooks.Pair(label?.Row(theme, theme.TextStyle) ?? [], value.Row(theme, tone.Style(theme))));
        }

        return TextLayout.Wrap(row, width);
    }
}

public sealed partial class Sparkline
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme) =>
        PlainLooks.Line(_label, PlainLooks.Summary(_values, RowKit.Number), width, theme);
}

public sealed partial class StatCard
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        Row value = _time?.Invoke(theme) ?? _value.Row(theme, theme.TextStyle.Bold());
        if (_change is { } change)
        {
            string text = change == 0 ? Said("no change") : !double.IsFinite(change) ? Said("change unknown") : change > 0 ? Said($"up {RowKit.Number(change)}%") : Said($"down {RowKit.Number(-change)}%");
            value.Put(", ", theme.MutedStyle).Put(text, ChangeTone(change).Style(theme));
        }

        if (_note is { IsEmpty: false }) value.Put(", ", theme.MutedStyle).Put(_note.Row(theme, theme.MutedStyle));
        return TextLayout.Wrap(PlainLooks.Pair(TitleRow(theme, theme.TextStyle), value), width);
    }
}

public sealed partial class KeyHelp
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        // All keys are a list. The few keys at the end of a screen stand in one line.
        if (_all) return [.. _keys.SelectMany(key => TextLayout.Wrap(InWords(key.Key, key.Text, theme), width))];
        List<Row> line = TextLayout.Wrap(InWords(theme), width);
        UiScreen.IsOne(line);
        return line;
    }

    /// <summary>"up/down: move, Enter: take" in one row, however long it is.</summary>
    internal Row InWords(UiTheme theme)
    {
        var row = new Row();
        foreach (var (key, text) in _keys) row.Put(row.Count > 0 ? ", " : string.Empty, theme.MutedStyle).Put(InWords(key, text, theme));
        return row;
    }

    private static Row InWords(StyledLine key, StyledLine text, UiTheme theme) =>
        key.Row(theme, theme.AccentStyle).ConvertAll(part => new TextSegment(PlainLooks.Key(part.Text), part.Style)).Put(": ", theme.AccentStyle).Put(text.Row(theme, theme.TextStyle));
}

public sealed partial class Callout
{
    /// <summary>"Warning: Disk almost full", then the text. The kind stands there also when the title is the user's own.</summary>
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        string kind = _tone switch { Tone.Success => Said("Done"), Tone.Warning => Said("Warning"), Tone.Error => Said("Error"), Tone.Default => Said("Tip"), _ => Said("Info") };
        UiStyle color = _tone.Style(theme).Bold();
        Row head = string.Equals(kind, TitleText, StringComparison.OrdinalIgnoreCase) || TitleText.Length == 0 ? RowKit.Of(kind, color)
            : PlainLooks.Pair(RowKit.Of(kind, color), RowKit.Of(TitleText, color));
        List<Row> text = Content(width);
        // One line of text stands behind the kind.
        if (text.Count == 1 && head.Count == 1 && head.Columns() + 2 + text[0].Columns() <= width) return [PlainLooks.Pair(head, text[0])];
        return [.. TextLayout.Wrap(head, width), .. text];
    }
}

public sealed partial class Steps
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme) => Now.PlainPicture(width, theme);

    private List<Row> PlainPicture(int width, UiTheme theme)
    {
        if (_steps.Count == 0) return RowKit.NoData(theme);
        var rows = new List<Row>();
        for (int i = 0; i < _steps.Count; i++)
        {
            State state = StateOf(i);
            string word = state switch { State.Done => Said("done"), State.Failed => Said("failed"), State.Skipped => Said("skipped"), State.Current => Said("now"), _ => Said("waiting") };
            Row row = RowKit.Of((i + 1).ToString(CultureInfo.InvariantCulture) + ". ", theme.MutedStyle)
                .Put(PlainLooks.Pair(NameRow(i, theme), RowKit.Of(word, Color(state, theme))));
            List<Row> note = NoteRows(i, Math.Max(1, width - 3), theme);
            if (note.Count == 1 && row.Columns() + 2 + note[0].Columns() <= width) row.Put(", ", theme.MutedStyle).Put(note[0]);
            rows.AddRange(TextLayout.Wrap(row, width));
            if (note.Count > 1 || (note.Count == 1 && !row.TakeLast(note[0].Count).SequenceEqual(note[0])))
                rows.AddRange(note.Select(line => width < 12 ? line : RowKit.Of("   ", default).Put(line)));
        }

        return rows;
    }
}

public sealed partial class Banner
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme) => RowKit.Wrap(_text, theme.HeadingStyle, width);
}

public sealed partial class Spinner
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme) =>
        TextLayout.Wrap(_label.PlainText.Length == 0 ? RowKit.Of(Said("working") + " ...", theme.TextStyle) : new Row(_label.Row(theme, theme.TextStyle)).Put(" ...", theme.MutedStyle), width);
}

public sealed partial class TimeCounter
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        (Moment now, List<Round> laps) = Look();
        Row time = RowKit.Of(PlainText(now), theme.TextStyle);
        if (now.State == WorkState.Paused) time.Put(", ", theme.MutedStyle).Put(Said("paused"), theme.TextStyle);
        List<Row> rows = TextLayout.Wrap(PlainLooks.Pair(now.Label.InOneRow().Row(theme, theme.TextStyle), time), width);
        foreach (Round lap in laps) rows.AddRange(TextLayout.Wrap(PlainLooks.Pair(lap.Name.Row(theme, theme.TextStyle), RowKit.Of(WorkText.Took(lap.Time), theme.TextStyle)), width));
        return rows;
    }

    // Whole seconds while it runs. A tenth is old before somebody has heard it.
    private string PlainText(in Moment now)
    {
        if (now.IsOver) return Said("time is up");
        string left = Clock(Whole(now));
        return now.Total is not null ? Said($"{left} left") : now.State == WorkState.Done || _tenths ? Spoken(now) : WorkText.Runs(now.Passed);
    }
}

public sealed partial class ProgressBar
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme) => _noEnd
        ? RowKit.Wrap(_label.Length == 0 ? Said("working") + " ..." : _label + " ...", theme.TextStyle, width)
        : PlainLooks.Line(_label, string.Create(CultureInfo.InvariantCulture, $"{Math.Floor(Math.Clamp(Progress / Total, 0, 1) * 100 + 1e-9):0}%"), width, theme);
}

public sealed partial class TabBar
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        if (_tabs.Count == 0) return [];
        var bar = new Row();
        for (int i = 0; i < _tabs.Count; i++)
        {
            if (i > 0) bar.Put(", ", theme.MutedStyle);
            bar.Put(RowKit.OneRow(_tabs[i].Name), i == _selected ? theme.AccentStyle : theme.MutedStyle).Put(i == _selected ? " " + Said("(open)") : string.Empty, theme.AccentStyle);
        }

        List<Row> rows = TextLayout.Wrap(bar, width);
        return _tabs[_selected].Content is { } content ? [.. rows, [], .. content.RowsFor(width)] : rows;
    }
}

public sealed partial class Split
{
    /// <summary>All areas below each other, in their order, each one as high as its content.</summary>
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        var rows = new List<Row>();
        Add(_root);
        return rows;

        void Add(SplitArea area)
        {
            foreach (SplitArea part in area.Shown()) Add(part);
            if (area.Shown().Count > 0) return;
            int mark = UiScreen.FocusMark;
            List<Row> own = area.Content?.RowsFor(width) ?? RowKit.Wrap(area.Name, theme.MutedStyle, width);
            if (area.Head?.Row(theme, theme.HeadingStyle) is { } head)
                own = [.. TextLayout.Wrap(UiScreen.SaysFocus && UiScreen.HasFocusSince(mark) ? PlainRows.Marked(head, theme) : head, width), .. own];
            if (own.Count == 0) return;
            if (rows.Count > 0) rows.Add([]);
            rows.AddRange(own);
        }
    }
}

public sealed partial class QrCode
{
    /// <summary>A code can only be seen, so its text stands here.</summary>
    private protected override List<Row> PlainLayout(int width, UiTheme theme) =>
        TextLayout.Wrap(PlainLooks.Pair(_caption?.Row(theme, theme.TextStyle) ?? [], RowKit.Of(RowKit.Clean(_text), theme.AccentStyle.Bold(false))), width);
}

public sealed partial class Picture
{
    private string _about = string.Empty;

    /// <summary>Says what the picture shows, for <see cref="UI.Plain"/>: <c>.Describe("The harbor at sunset")</c>.</summary>
    public Picture Describe(StyledLine text)
    {
        _about = text.Plain();
        return this;
    }

    private protected override List<Row> PlainLayout(int width, UiTheme theme) => PlainLooks.Line(Said("Picture"),
        _about.Length > 0 ? _about : Said($"{_data.Width} x {_data.Height} pixels"), width, theme);
}

public sealed partial class Canvas
{
    private string _about = string.Empty;

    /// <summary>Says what the drawing shows, for <see cref="UI.Plain"/>. The texts of the drawing are always shown there.</summary>
    public Canvas Describe(StyledLine text)
    {
        _about = text.Plain();
        return this;
    }

    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        List<Row> rows = _about.Length > 0 || _texts.Count == 0 ? PlainLooks.Line(Said("Drawing"),
            _about.Length > 0 ? _about : Said($"{_width} x {_height} points"), width, theme) : [];
        foreach ((_, _, StyledLine text) in _texts.OrderBy(text => text.Y).ThenBy(text => text.X)) rows.AddRange(TextLayout.Wrap(text.Row(theme, theme.TextStyle), width));
        return rows;
    }
}

public sealed partial class Section
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme) => _folds.Say(width, theme);
}

public sealed partial class Accordion
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme) => _folds.Say(width, theme);
}

internal sealed partial class Folds
{
    /// <summary>The names of the keys for a window that is only heard. Everybody else sees them in the sign before a title.</summary>
    public IEnumerable<(string Key, string Text)> Keys => !UI.Plain ? [] : sections.Count > 1 ? [("↑↓", "move"), ("→", "open"), ("←", "close")] : [("→", "open"), ("←", "close")];

    /// <summary>"Network, closed", and an open one has its content below the title.</summary>
    public List<Row> Say(int width, UiTheme theme)
    {
        int indent = width < 12 ? 0 : 2;
        var rows = new List<Row>();
        foreach (Section section in sections)
        {
            Row title = section.NameRow(theme, theme.TextStyle.Bold());
            if (section.NoteRow(theme) is { Count: > 0 } note) title.Put(", ", theme.MutedStyle).Put(note);
            if (!section.IsOpen) title.Put(", " + Said("closed"), theme.MutedStyle);
            PlainRows.Add(rows, TextLayout.Wrap(title, PlainRows.RoomFor(width)), HasFocus && sections.Count > 1 && section == sections[At], theme);
            if (section.IsOpen) rows.AddRange(section.ContentRows(width - indent).Select(row => PlainRows.Indented(row, indent)));
        }

        return rows;
    }
}

public sealed partial class Chips
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme)
    {
        if (_items.Count == 0) return RowKit.NoData(theme);
        var row = new Row();
        foreach ((StyledLine text, _) in _items)
            row.Put(row.Count > 0 ? ", " : string.Empty, theme.MutedStyle).Put(text.Row(theme, theme.TextStyle)).Put(_selected.Contains(text.PlainText) ? " " + Said("(on)") : string.Empty, theme.TextStyle);
        return TextLayout.Wrap(row, width);
    }
}

public sealed partial class Skeleton
{
    private protected override List<Row> PlainLayout(int width, UiTheme theme) => RowKit.Wrap(Said("loading") + " ...", theme.MutedStyle, width);
}
