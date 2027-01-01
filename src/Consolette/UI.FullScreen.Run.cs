using Consolette.Rendering;

namespace Consolette;

// A window that runs by itself: the program gives the picture and says what its keys do.
public static partial class UI
{
    /// <summary>
    /// Shows a picture in the whole window with keys of your own, each one said once: it works, it stands in the last line, ? shows all keys and
    /// Ctrl+P finds them by name.
    /// <code>
    /// UI.FullScreen(() => Page(), keys => keys.On("r", "reload", Reload).On("Ctrl+S", "save", Save));
    /// </code>
    /// Lists, fields, tables and all other parts in the picture work, and Tab goes from one to the next. q and Esc close the window. Returns
    /// false after Ctrl+C.
    /// </summary>
    public static bool FullScreen(Func<UiComponent> draw, Action<ScreenKeys> keys, TimeSpan? every = null)
    {
        ArgumentNullException.ThrowIfNull(draw);
        ArgumentNullException.ThrowIfNull(keys);
        return FullScreen(screen => screen.Run(draw, keys, every));
    }

    /// <summary>
    /// Shows one component in the whole window, for example a <see cref="Split"/> with lists and texts that work:
    /// <c>UI.FullScreen(layout, keys => keys.On("r", "reload", Reload))</c>. Its parts can change at any time. Without keys of your own there is no
    /// line with their names, only <see cref="UI.Plain"/> always says how to close the window.
    /// </summary>
    public static bool FullScreen(UiComponent content, Action<ScreenKeys>? keys = null, TimeSpan? every = null)
    {
        ArgumentNullException.ThrowIfNull(content);
        return FullScreen(screen => screen.Run(() => content, keys, every));
    }
}

public sealed partial class UiScreen
{
    private ScreenKeys? _keys;
    private Layer? _allKeys;

    /// <summary>
    /// Shows a picture with working parts until the user closes it with q or Esc, for example after something was loaded:
    /// <c>screen.Run(() => Page(data), keys => keys.On("r", "reload", Reload))</c>. See
    /// <see cref="UI.FullScreen(Func{UiComponent}, Action{ScreenKeys}, TimeSpan?)"/>.
    /// </summary>
    public void Run(Func<UiComponent> draw, Action<ScreenKeys>? keys = null, TimeSpan? every = null)
    {
        ArgumentNullException.ThrowIfNull(draw);
        var known = new ScreenKeys();
        if (keys is null) known.ShowKeys(_plain && UI.Plain); // who only listens has to hear how it is closed
        else keys(known);
        (ScreenKeys? before, bool handedOut, bool mouse, bool changed) = (_keys, _handsOut, _mouse, false);
        (_keys, _handsOut) = (known, true);
        try
        {
            while (!known.IsClosed)
            {
                if (known.WantsMouse is { } wanted)
                {
                    (known.WantsMouse, changed) = (null, true);
                    Mouse(wanted);
                }

                _turn?.EndForgotten(); // a key of the program has given the terminal away and has not taken it back
                Show(() => new KeyLine(draw(), this, known));
                TimeSpan? wait = known.IsBusy ? TimeSpan.FromMilliseconds(80) : Often(every);
                if ((wait is { } time ? ReadKey(time) : ReadKey()) is { } key) Press(key, known);
                known.Settle();
            }

            known.Finish();
            if (_plain) Draw(); // what the last key has changed is said while the parts still have the keys
        }
        finally
        {
            (_ended, _keys, _handsOut) = (_draw, before, handedOut);
            if (changed) Mouse(mouse);
        }
    }

    /// <summary>The same with a function that gets every key that no part of the picture has used.</summary>
    internal void Run(Func<UiComponent> draw, Func<ConsoleKeyInfo, bool>? key, TimeSpan? every)
    {
        if (key is null)
        {
            Run(draw, (Action<ScreenKeys>?)null, every);
            return;
        }

        _handsOut = true;
        do
        {
            _turn?.EndForgotten();
            Show(draw);
        }
        while ((Often(every) is { } pause ? ReadKey(pause) : ReadKey()) is not { } pressed || Use(pressed) || pressed == default || key(pressed));
    }

    /// <summary>More pictures than a screen can show help nobody, and without a pause the program would only draw.</summary>
    private static TimeSpan? Often(TimeSpan? every) => every is { Ticks: >= 0 } time && time.TotalMilliseconds < Beat ? TimeSpan.FromMilliseconds(Beat) : every;

    /// <summary>
    /// Who gets the key: Ctrl and Alt and the F keys belong to the program, and letters too as long as nobody writes a text. The arrows, Enter, Esc and
    /// Tab belong to the part with the focus, and the program gets them when they mean nothing there.
    /// </summary>
    private void Press(ConsoleKeyInfo key, ScreenKeys keys)
    {
        if (_allKeys is { } open)
        {
            _allKeys = null;
            Lift(open);
            return;
        }

        if (ReportIn(key) is not null || _burst.Paste != 0 || key == default)
        {
            Use(key); // a click, or a pasted text: its letters are no keys of the program
            return;
        }

        // Ctrl+C and Ctrl+X are for what is marked as long as something is.
        if (key is { Modifiers: ConsoleModifiers.Control, Key: ConsoleKey.C or ConsoleKey.X } && Marked is not null && Use(key)) return;
        bool typing = Focused() is { IsTyping: true }, sign = key.KeyChar > ' ' && key.KeyChar != '\x7f' && (key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) == 0;
        bool first = typing ? !sign && IsChord(key) : sign || IsChord(key);
        if (first && Command(key, keys)) return;
        if (!typing && key.KeyChar == '/' && keys.HasLetters && Focused() is IFilteredByTyping list && list.BeginFilter()) return;
        if (Use(key) || first || (typing && sign)) return;
        Command(key, keys);
    }

    private static bool IsChord(ConsoleKeyInfo key) =>
        (key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) != 0 || key.Key is >= ConsoleKey.F1 and <= ConsoleKey.F24;

    /// <summary>A key of the program, or one that every window has.</summary>
    private bool Command(ConsoleKeyInfo key, ScreenKeys keys)
    {
        if (keys.Run(key)) return true;
        if (key.Key == ConsoleKey.Escape || KeyText.Matches("q", key)) keys.Close();
        else if (keys.IsShown && (key.Key == ConsoleKey.F1 || KeyText.Matches("?", key))) ShowAllKeys(keys);
        else if (keys.Any && KeyText.Matches("Ctrl+P", key)) keys.AsPalette().Run();
        else if (_plain && KeyText.Matches("Ctrl+L", key)) SayAgain();
        else return false;
        return true;
    }

    private void ShowAllKeys(ScreenKeys keys)
    {
        UiComponent names = KeyHelp.Own([.. NamesOf(keys), .. OfPart(keys), .. General(keys, all: true)]).ShowAll();
        if (Focused() is { } here && HintOf(here) is { } hint) names = new Stack(hint, names).Gap(1);
        List<Row> rows = new Pane(names).Title(Said("Keys")).Style(PaneStyles.Rounded).RowsFor(Overlay.Room(Width));
        if (_plain) _output.Print(names);
        else Lay(_allKeys = new Layer(new LayerPlace(OverlayStyles.Focus, Spot.Center)) { Rows = rows });
    }

    /// <summary>The keys of the program, without the ones that something marked needs now.</summary>
    private (string Key, string Text)[] NamesOf(ScreenKeys keys) => Marked is { } marked ? [.. keys.Names().ExceptBy(marked.MarkKeys.Select(key => key.Key), key => key.Key)] : [.. keys.Names()];

    /// <summary>The keys of the active part, without the ones that the program uses for something else.</summary>
    private IEnumerable<(string Key, string Text)> OfPart(ScreenKeys keys)
    {
        if (Focused() is not { } here) return [];
        if (Marked is not null) return here.Keys;
        bool slash = keys.HasLetters && !here.IsTyping; // "type" would start the commands of the program
        return here.Keys.Select(key => slash && key.Key == "type" ? ("/", key.Text) : key).Where(key => !keys.Uses(key.Item1));
    }

    /// <summary>The keys that every window has. The shortest way out is the last one, at the right side.</summary>
    internal IEnumerable<(string Key, string Text)> General(ScreenKeys keys, bool all)
    {
        IKeyTaker? here = Focused();
        bool typing = here is { IsTyping: true };
        if (HasTab && !Takes("Tab")) yield return ("Tab", "next part");
        if (all && keys.Any) yield return ("Ctrl+P", "find a command");
        if (all && _plain && !keys.Uses("Ctrl+L")) yield return ("Ctrl+L", "say all of it again");
        if (typing || !keys.Uses("?")) yield return (typing ? "F1" : "?", "all keys");
        if (!typing && !keys.Uses("q")) yield return ("q", "close");
        else if (!keys.Uses("Esc") && !Takes("Esc") && Marked is null) yield return ("Esc", "close");

        bool Takes(string name) => here?.Keys.Any(key => key.Key == name) == true;
    }

    /// <summary>A picture with the names of the keys in its last line. The line is only for a window, a pipe gets the picture alone.</summary>
    private sealed class KeyLine(UiComponent content, UiScreen screen, ScreenKeys keys) : UiComponent
    {
        private const int LeastHeight = 3;

        public override (int Width, int Height) Measure(int availableWidth) => content.Measure(availableWidth);

        public override int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height) => content.RenderComponent(buffer, x, y, width, height);

        internal override List<Row> RowsFor(int width) => content.RowsFor(width);

        internal override IEnumerable<UiComponent> Nested => [content];

        // The keys of the active part have a line of their own: when only they are new, only they are said.
        internal override ScreenBuffer Draw(int width)
        {
            if (!screen._plain || !keys.IsShown) return content.Draw(width);
            ScreenBuffer page = content.Draw(width); // first, because a part knows its keys only when it is drawn
            var names = new Stack();
            if (screen.OfPart(keys) is var part && part.Any()) names.Add(Help([.. part]));
            ScreenBuffer below = names.Add(Help([.. screen.NamesOf(keys), .. screen.General(keys, all: false)])).Draw(width);
            var all = ScreenBuffer.Create(width, page.Height + below.Height);
            all.Copy(page, 0, 0, 0, page.Height);
            all.Copy(below, 0, page.Height, 0, below.Height);
            return all;
        }

        internal override List<Row> Fill(int width, int height)
        {
            if (!keys.IsShown || height < LeastHeight) return content.Fill(width, height);
            UiTheme theme = ThemeManager.Current;
            List<Row> rows = content.Fill(width, height - 1);
            Areas.Limit(rows, width, height - 1, theme);
            rows = Areas.Down(rows, height - 1, TextAlignment.Left);
            rows.Add(Line(width, theme));
            return rows;
        }

        /// <summary>The keys of the program and of the active part at the left side, the ones that every window has at the right.</summary>
        private Row Line(int width, UiTheme theme)
        {
            bool band = keys.Look.Band;
            int room = Math.Max(1, width - 2);
            (string, string)[] own = screen.NamesOf(keys), mine = [.. own, .. screen.OfPart(keys)], general = [.. screen.General(keys, all: false)];
            // In a narrow window the names of the program are more important than the ones that are the same everywhere.
            int most = own.Length == 0 ? room : Math.Max(room / 2, room - Widest(own) - 3);
            while (general.Length > 1 && Widest(general) > most) general = general[1..];
            Row right = Widest(general) <= most || mine.Length == 0 ? One(general, room) : [];
            int left = room - (right.Count > 0 ? right.Columns() + 3 : 0);
            Row line = RowKit.Of(" ", default).Put(mine.Length > 0 && left >= 4 ? One(mine, left) : []);
            line = line.Pad(width - 1 - right.Columns()).Put(right).Cut(width);
            return band ? line.Pad(width).On(theme.Surface) : line;
        }

        private KeyHelp Help((string Key, string Text)[] names) => KeyHelp.Own(names).Style(keys.Look.Band ? keys.Look with { Band = false } : keys.Look);

        private Row One((string, string)[] names, int width) => Help(names).RowsFor(width) is [var row, ..] ? row : [];

        private int Widest((string, string)[] names) => RowKit.Widest(Help(names).RowsFor(short.MaxValue));
    }
}
