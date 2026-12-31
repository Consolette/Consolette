using System.Globalization;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The base of every question that is answered by typing. All keys of a shell work: arrows, Home, End, jumps over words,
/// Ctrl+A/E/U/K/W/Y, Delete, and pasting. Ctrl+_ or Alt+Z takes back the last word or paste, Alt+Shift+Z does it again.
/// Shift with an arrow, Home or End marks a part, Ctrl+A twice everything. Then Ctrl+C copies, Ctrl+X cuts, and Ctrl+V puts it in again.
/// A text that is longer than the window scrolls.
/// </summary>
public abstract class TextPrompt<TSelf, TResult> : Prompt<TSelf, TResult> where TSelf : TextPrompt<TSelf, TResult>
{
    private string _placeholder = string.Empty, _start = string.Empty;
    private TypedPattern? _shape;

    private protected TextPrompt(StyledLine? label, IInputReader? reader) : base(label, reader) => Editor.CanMark = true;

    private protected LineEditor Editor { get; } = new();

    /// <summary>The texts of <see cref="StartWith"/> and <see cref="Placeholder"/>.</summary>
    private protected (string Start, string Example) Given => (_start, _placeholder);

    /// <summary>Makes a text of the program or of a pipe fit into the field.</summary>
    private protected virtual string Clean(string text) => text;

    /// <summary>What is typed now.</summary>
    public string Text => Shape is null ? Editor.Text : Shape.Full(Editor.Text);

    /// <summary>The place of the cursor in <see cref="Text"/>.</summary>
    public int CursorPosition => Shape is null ? Editor.Cursor : Shape.Cursor(Editor.Text, Editor.Cursor);

    /// <summary>Shows a quiet example as long as nothing is typed.</summary>
    public TSelf Placeholder(StyledLine text)
    {
        _placeholder = Clean(text.Plain());
        return (TSelf)this;
    }

    /// <summary>Starts with a text that the user can change.</summary>
    public TSelf StartWith(string text)
    {
        _start = Clean(text ?? string.Empty);
        Editor.Set(_start);
        return (TSelf)this;
    }

    /// <summary>Sets the largest number of characters.</summary>
    public TSelf MaxLength(int characters)
    {
        Editor.MaxLength = Math.Max(1, characters);
        return (TSelf)this;
    }

    /// <summary>Shown instead of every character, or null.</summary>
    private protected virtual string? MaskText => null;

    /// <summary>The quiet rest of the best suggestion.</summary>
    private protected virtual string Ghost => string.Empty;

    /// <summary>What to say when nothing is typed, or null when the field may stay empty.</summary>
    private protected string? Needed { get; set; }

    /// <summary>An empty default is none where something has to be typed.</summary>
    private protected override bool HasDefault => base.HasDefault && !(Needed is not null && DefaultValue is string text && string.IsNullOrWhiteSpace(text));

    private protected override bool ShowsAnswer => HasDefault && !TakesLines;

    /// <summary>The quiet text of an empty field.</summary>
    private protected virtual string QuietText => _placeholder;

    /// <summary>Text that stands behind the field, for example a unit.</summary>
    private protected virtual string Behind => string.Empty;

    /// <summary>The colors of the typed text, for code. Null: all of it looks the same.</summary>
    private protected TypedColors? Colors { get; set; }

    /// <summary>The form that the text must have, or null. Its signs do not move, so nothing is marked there.</summary>
    private protected TypedPattern? Shape
    {
        get => _shape;
        set => (_shape, Editor.CanMark) = (value, value is null);
    }

    private protected override IMarking? Marking => Editor;

    private protected override (string Key, string Text) AnswerKey => ("Enter", "done");

    /// <summary>What hangs below the field while the user types, for example suggestions, at most <paramref name="left"/> rows.</summary>
    private protected virtual List<Row> Below(UiTheme theme, bool active, int room, int left) => [];

    private protected override bool Use(ConsoleKeyInfo key) => Editor.Press(key);

    /// <summary>A click puts the cursor into the text. One beside the text puts it at the end.</summary>
    private protected override bool Clicked(UiClick click)
    {
        if (Shape is not null && Shape.Click(Editor, click)) return true;
        if (Editor.Click(click)) return true;
        if (click.Item != ClickMap.Nothing) return false;
        Editor.PointAt(Editor.Text.Length, click with { IsDouble = false, Times = 1, IsBehind = true });
        return true;
    }

    private protected override bool Dragged(MarkDrag drag) => ClickMap.IndexOf(drag.Item) is { } at && Editor.DragTo(at, drag.Side, drag.Rests);

    private protected override int WheelSteps => 0;

    private protected override bool IsTyping => true;

    private protected override string? ReadLine(string line)
    {
        Editor.Set(Clean(line));
        return null;
    }

    private protected override void Clear() => Editor.Set(_start);

    private protected override PromptParts Inside(UiTheme theme, bool active) => With(theme, field: room => Field(theme, active, room), typed: true, below: (room, rows) => Noted(theme, active, room, rows));

    /// <summary>What the user should know about the last key: a pasted text with several lines stands in one line now, or a text was not copied.</summary>
    private protected List<Row> Noted(UiTheme theme, bool active, int room, int left)
    {
        string note = Editor.Note.Length > 0 ? Editor.Note : Editor.JoinedLines > 1 ? Said($"{Editor.JoinedLines} lines became one") : string.Empty;
        if (!active || note.Length == 0 || left < 1) return Below(theme, active, room, left);
        return [RowKit.Of(RowKit.Shorten("! " + note, room), theme.WarningStyle.Bold(false)), .. Below(theme, active, room, left - 1)];
    }

    private protected Row Field(UiTheme theme, bool active, int room)
    {
        Editor.Owner = this;
        if (Shape is not null && !(UI.Plain && Editor.Text.Length == 0)) return Shape.Show(Editor, room, active, theme, Caret.Style(theme));
        string behind = Behind.Length > 0 && Behind.Length + 6 < room ? " " + Behind : string.Empty;
        string after = Editor.Text.Length > 0 ? active && !Editor.IsMarked ? Ghost : string.Empty : QuietText is { Length: > 0 } quiet ? quiet : InForm && !UI.Plain ? Aside : string.Empty;
        // Without colors nobody could tell it from the typed text.
        if (PlainText.HidesQuiet && after.Length > 0) after = Editor.Text.Length == 0 ? $"({after})" : string.Empty;
        Row row = Editor.Show(room - CharacterWidth.Width(behind), active, theme.TextStyle, theme.MutedStyle, Caret.Style(theme), after, MaskText, Colors?.Of(Editor.Text, theme));
        return row.Put(behind, theme.MutedStyle);
    }
}
