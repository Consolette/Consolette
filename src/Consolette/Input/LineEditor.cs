using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// A text with a cursor and every key that people know from their shell. All prompts with a text use it: one line, or
/// several with <see cref="Lines"/>. The cursor never stands inside an emoji and never between a letter and its accent.
/// </summary>
internal sealed partial class LineEditor
{
    /// <summary>One visible character: its text, its columns, where it starts in the string and how it looks.</summary>
    private readonly record struct Item(string Text, int Width, int Start, bool Quiet);

    // Letters that were typed one after the other. They go into the text together, so a long text can be pasted fast.
    private readonly StringBuilder _typed = new();
    private string _text = string.Empty;
    private int _cursor, _scroll;

    public string Text
    {
        get
        {
            Flush();
            return _text;
        }
    }

    /// <summary>The place of the cursor, counted in <c>char</c>s like the caret of a string.</summary>
    public int Cursor
    {
        get => _cursor;
        private set
        {
            Flush();
            _cursor = value;
        }
    }

    /// <summary>The text has several lines. The keys for the start and the end of a line stay in their line.</summary>
    public bool Lines { get; set; }

    public int MaxLength { get; set; } = int.MaxValue;

    /// <summary>Everything is one word. In a secret text a jump over one word would show where the words are.</summary>
    public bool OneWord { get; set; }

    /// <summary>What is typed must not be seen, so it is not copied either.</summary>
    public bool IsSecret { get; set; }

    /// <summary>Says which characters may be typed at the cursor. Null: all.</summary>
    public Func<char, LineEditor, bool>? Allows { get; set; }

    /// <summary>What a pasted new line becomes in a text with one line.</summary>
    public string Break { get; set; } = " ";

    /// <summary>The number of lines in the paste that has just come into one line, or 0.</summary>
    public int JoinedLines { get; private set; }

    private int _paste;
    private bool _breaks; // a new line waits: at the end of a paste it is nothing

    public bool AtEnd => Cursor == Text.Length;

    /// <summary>The number of <c>char</c>s in the text.</summary>
    public int Length => _text.Length + _typed.Length;

    /// <summary>Another number after every change. To compare the whole text after every letter would make a long paste slow.</summary>
    public int Changes { get; private set; }

    /// <summary>Starts with this text. Nothing can be taken back.</summary>
    public void Set(string text)
    {
        _undo.Clear();
        _redo.Clear();
        _last = Edit.None;
        _typed.Clear();
        _text = text ?? string.Empty;
        (_cursor, _anchor) = (_text.Length, -1);
        (JoinedLines, Note) = (0, string.Empty);
        Changes++;
    }

    private void Flush()
    {
        if (_typed.Length == 0) return;
        _text = _text.Insert(_cursor - _typed.Length, _typed.ToString());
        _typed.Clear();
    }

    private int LineStart => Lines ? Text.AsSpan(0, Cursor).LastIndexOf('\n') + 1 : 0;

    private int LineEnd => Lines && Text.AsSpan(Cursor).IndexOf('\n') is >= 0 and var end ? Cursor + end : Text.Length;

    /// <summary>Handles one key. Returns false when the key means nothing in a text or changed nothing.</summary>
    public bool Press(ConsoleKeyInfo key)
    {
        if (key == default) return false; // the end of a paste
        Note = string.Empty;
        if (!Lines && Joins(key.KeyChar)) return true;
        bool alt = (key.Modifiers & ConsoleModifiers.Alt) != 0, control = (key.Modifiers & ConsoleModifiers.Control) != 0;
        // AltGr is Alt and Control together and types characters such as @ and €.
        if (key.KeyChar >= ' ' && key.KeyChar != '\x7f' && alt == control) return Insert(key.KeyChar);

        if (TakeBack(key, alt, control) is { } done) return done;
        (string text, int cursor, (int, int) marked) = (Text, Cursor, Marked);
        if (MarksAll(key, alt, control)) return Cursor != cursor || Marked != marked;
        if (PlaceFor(key, alt, control) is { } place)
        {
            MoveTo(place, (key.Modifiers & ConsoleModifiers.Shift) != 0);
            _last = Edit.None; // after a move the next letter begins a new step
            return Cursor != cursor || Marked != marked;
        }

        switch (key.Key)
        {
            case ConsoleKey.Backspace when alt || control: Remove(WordLeft(), Cursor, keep: true); break;
            case ConsoleKey.Backspace: Remove(Step(-1), Cursor); break;
            case ConsoleKey.Delete when alt || control: Remove(Cursor, WordRight(), keep: true); break;
            case ConsoleKey.Delete: Remove(Cursor, Step(1)); break;
            case ConsoleKey.D when control: Remove(Cursor, Step(1)); break;
            // At the start or the end of a line these two take the break of the line.
            case ConsoleKey.U when control: Remove(Math.Min(LineStart, Lines && Cursor > 0 ? Cursor - 1 : Cursor), Cursor, keep: true); break;
            case ConsoleKey.K when control: Remove(Cursor, Math.Min(Text.Length, Math.Max(LineEnd, Cursor + 1)), keep: true); break;
            case ConsoleKey.W when control: Remove(WordLeft(), Cursor, keep: true); break;
            case ConsoleKey.D when alt: Remove(Cursor, WordRight(), keep: true); break;
            case ConsoleKey.C when control: return Copies();
            case ConsoleKey.X when control && IsMarked:
                if (Copy()) Remove(Marked.From, Marked.To);
                break;
            case ConsoleKey.V or ConsoleKey.Y when control: Paste(Kept); break;
            default: return false;
        }

        bool same = ReferenceEquals(Text, text);
        if (same) _last = Edit.None;
        return !same || Note.Length > 0;
    }

    /// <summary>Puts one character at the cursor or in the place of what is marked. Returns false when there is no room for it.</summary>
    public bool Insert(char c)
    {
        if (IsMarked) return Overwrite(c);
        if (!Fits(c)) return false;
        RememberTyping(c);
        Append(c);
        return true;
    }

    /// <summary>True when this character may stand at the cursor.</summary>
    private bool Fits(char c)
    {
        // An emoji arrives as two halves. A half alone must never stay in the text.
        bool second = char.IsLowSurrogate(c), first = char.IsHighSurrogate(c);
        if (second ? !char.IsHighSurrogate(CharBefore) : Length + (first ? 2 : 1) > MaxLength) return false;
        return Allows is not { } allows || allows(c, this);
    }

    private void Append(char c)
    {
        _typed.Append(c);
        _cursor++;
        _anchor = -1;
        Changes++;
    }

    /// <summary>A paste with several lines goes into one line, with <see cref="Break"/> between them. True for a key that is nothing more than the end of a line.</summary>
    private bool Joins(char c)
    {
        if (KeyBurst.Paste != _paste) (_paste, _breaks, JoinedLines) = (KeyBurst.Paste, false, 0);
        if (_paste == 0) return false;
        if (c == '\n') return _breaks = true;
        if (c == '\t') return Separate();
        if (!_breaks || c < ' ') return false;
        _breaks = false;
        if (Length == 0) return false;
        JoinedLines = Math.Max(1, JoinedLines) + 1;
        Separate();
        return false;
    }

    private bool Separate()
    {
        foreach (char c in Break) Insert(c);
        return true;
    }

    /// <summary>Puts in what was copied or cut, in the same way as a text that comes from the terminal.</summary>
    private void Paste(string text)
    {
        if (text.Length == 0) return;
        _last = Edit.None;
        KeyBurst.Tell(new KeyBurst.State(Begins: true, GoesOn: false, KeyBurst.NewPaste()), () =>
        {
            foreach (char c in text)
            {
                if (Lines || !Joins(c)) Insert(c);
                KeyBurst.GoesOn = true;
            }

            return true;
        });
    }

    /// <summary>The character before the cursor.</summary>
    private char CharBefore => _typed.Length > 0 ? _typed[^1] : _cursor > 0 ? _text[_cursor - 1] : '\0';

    /// <summary>Takes a part of the text away. When something is marked it is that, whatever the key takes away otherwise.</summary>
    private void Remove(int from, int to, bool keep = false)
    {
        bool marked = IsMarked;
        if (marked) (from, to) = Marked;
        if (to <= from) return;
        Remember(keep ? Edit.Cut : Edit.Erase, joins: !keep && !marked);
        if (keep) Kept = Text[from..to];
        _text = Text.Remove(from, to - from);
        (_cursor, _anchor) = (from, -1);
        if (marked) _last = Edit.None; // what goes after it is another step
        Changes++;
    }

    /// <summary>The next place for the cursor on the left (-1) or on the right (1).</summary>
    private int Step(int direction)
    {
        string text = Text;
        int before = LineStart;
        if (Lines && (direction < 0 ? Cursor == before && Cursor > 0 : Cursor < text.Length && text[Cursor] == '\n')) return Cursor + direction;
        for (int i = before; i < text.Length;)
        {
            int next = i + CharacterWidth.NextCluster(text.AsSpan(i), out _);
            if (direction < 0 && next >= Cursor) return Cursor == 0 ? 0 : i;
            if (direction > 0 && next > Cursor) return next;
            before = i = next;
        }

        return before;
    }

    private int WordLeft()
    {
        if (OneWord) return 0;
        string text = Text;
        int at = Cursor;
        while (at > 0 && !IsWord(text[at - 1])) at--;
        while (at > 0 && IsWord(text[at - 1])) at--;
        return at;
    }

    private int WordRight()
    {
        string text = Text;
        if (OneWord) return text.Length;
        int at = Cursor;
        while (at < text.Length && !IsWord(text[at])) at++;
        while (at < text.Length && IsWord(text[at])) at++;
        return at;
    }

    // Everything that is not ASCII belongs to a word, so that no accent and no emoji is cut in two.
    private static bool IsWord(char c) => char.IsLetterOrDigit(c) || c > 0x7f;

    /// <summary>The question that this text belongs to. With it a click puts the cursor somewhere.</summary>
    public IKeyTaker? Owner { get; set; }

    /// <summary>Puts the cursor where the user has clicked, or at the end for a click behind the text. False when another thing was hit.</summary>
    public bool Click(UiClick click)
    {
        if (ClickMap.IndexOf(click.Item) is not { } at) return false;
        MoveTo(click.IsBehind ? Text.Length : at, (click.Modifiers & ConsoleModifiers.Shift) != 0);
        return true;
    }

    /// <summary>
    /// The line in at most <paramref name="room"/> columns. A longer text scrolls so that the cursor is always
    /// visible, and … marks every side where text is hidden. The text stands still while the cursor moves in the
    /// visible part.
    /// </summary>
    /// <param name="after">Quiet text behind the typed one: a placeholder or a suggestion. The cursor stands on it.</param>
    /// <param name="colors">The color of every <c>char</c>, for code.</param>
    /// <param name="mask">Shows this instead of every character. Empty: shows nothing at all.</param>
    public Row Show(int room, bool active, UiStyle normal, UiStyle quiet, UiStyle cursor, string after = "", string? mask = null, UiStyle[]? colors = null)
    {
        room = Math.Max(1, room);
        Flush();
        List<Item> items = mask is { Length: 0 } ? [] : Split(_text, 0, false, mask);
        int at = !active ? -1 : mask is { Length: 0 } ? 0 : items.FindLastIndex(item => item.Start <= Cursor);
        int typed = items.Count;
        if (after.Length > 0) items.AddRange(Split(after, _text.Length, true, null));

        int width = items.Sum(item => item.Width);
        if (active && Cursor >= _text.Length) at = typed;
        if (active && (at >= items.Count || width > room))
        {
            // Behind the last character the cursor stands on a blank of its own. A text that scrolls
            // always has this blank, so it does not jump when the cursor leaves the end.
            items.Add(new Item(" ", 1, _text.Length, false));
            width++;
        }

        if (items.Count == 0) return [];
        int first = 0, last = items.Count - 1;
        if (width > room)
        {
            first = active ? Math.Clamp(_scroll, 0, items.Count - 1) : 0;
            if (at >= 0 && at < first) first = at;
            while (first < at && LastVisible(items, first, room) < at) first++;
            while (first > 0 && LastVisible(items, first - 1, room) == items.Count - 1) first--;
            last = LastVisible(items, first, room);
            _scroll = first;
        }

        var row = new Row();
        (int from, int to) = active ? Marked : default;
        IKeyTaker? owner = Owner is { } mine && UiScreen.TakesClicks(mine) ? mine : null;
        if (last < first) return at >= 0 ? row.Put("…", cursor) : row.Put("…", normal); // no room for even one character
        if (first > 0) Dots(items[first - 1], normal);
        var text = new StringBuilder();
        UiStyle style = normal;
        for (int i = first; i <= last; i++)
        {
            UiStyle own = items[i].Quiet ? quiet : colors is null || items[i].Start >= colors.Length ? normal : colors[items[i].Start];
            if (IsIn(items[i])) own = own.AsMarked(ThemeManager.Current);
            if (i == at) own = IsIn(items[i]) ? Caret.On(own) : cursor;
            if (owner is not null)
            {
                row.Put(ClickMap.Mark(RowKit.Of(items[i].Text, own), owner, ClickMap.TextAt(items[i].Start)));
                continue;
            }

            if (own != style && text.Length > 0)
            {
                row.Put(text.ToString(), style);
                text.Clear();
            }

            style = own;
            text.Append(items[i].Text);
        }

        row.Put(text.ToString(), style);
        if (last < items.Count - 1) Dots(items[last + 1], items[last].Quiet ? quiet : normal);
        return row;

        bool IsIn(Item item) => item.Start >= from && item.Start < to && !item.Quiet;

        void Dots(Item hidden, UiStyle look)
        {
            Row dots = RowKit.Of("…", IsIn(hidden) ? look.AsMarked(ThemeManager.Current) : look);
            row.Put(owner is null ? dots : ClickMap.Mark(dots, owner, ClickMap.TextAt(hidden.Start)));
        }
    }

    private static int LastVisible(List<Item> items, int first, int room)
    {
        int used = first > 0 ? 1 : 0;
        int last = first - 1;
        for (int i = first; i < items.Count; i++)
        {
            int marker = i < items.Count - 1 ? 1 : 0;
            if (used + items[i].Width + marker > room) break;
            used += items[i].Width;
            last = i;
        }

        return last;
    }

    private static List<Item> Split(string text, int offset, bool quiet, string? mask)
    {
        var items = new List<Item>(text.Length + 1);
        for (int i = 0; i < text.Length;)
        {
            int length = CharacterWidth.NextCluster(text.AsSpan(i), out int width);
            items.Add(mask is null
                ? new Item(text.Substring(i, length), Math.Max(1, width), offset + i, quiet)
                : new Item(mask, CharacterWidth.Width(mask), offset + i, quiet));
            i += length;
        }

        return items;
    }
}
