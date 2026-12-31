using System.Diagnostics;
using Consolette.Playground;
using Consolette.Rendering;

namespace Consolette.Showcase;

/// <summary>
/// A component to try out: the living component, its code and the knobs. Everything changes at once. Enter gives the keys to a
/// question, a pager or a tab bar, so that it works like in a real program, and the answer stands below it.
/// </summary>
internal sealed class PlayPanel
{
    private const int KnobColumns = 38, WideFrom = 92;

    private readonly PlaySession _session;
    private readonly KnobList _knobs;
    private readonly ScrolledView _scroll = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private double _shownAt;
    private bool _hasKeys, _wasEscape, _hasMark;
    private string? _news;

    /// <param name="component">The name of the component in the catalog.</param>
    /// <param name="example">The example that was open. When it is a look, the play begins with it.</param>
    public PlayPanel(string component, string example)
    {
        _session = Playbook.Open(component);
        _knobs = new KnobList(_session);
        if (_session.Knobs.FirstOrDefault(knob => knob.Name == "Style") is { } style && style.Choices.Contains(example)) _session.Set("Style", example);
    }

    /// <summary>True when there is something to try out for this component.</summary>
    public static bool Has(string component) =>
        Playbook.Components.Contains(component) && Playbook.Open(component) is var session && (session.Knobs.Count > 0 || session.TakesKeys);

    /// <summary>True while letters go to the component or into a text.</summary>
    public bool IsTyping => _hasKeys || _knobs.IsTyping;

    /// <summary>True while a text is marked in the component. Ctrl+C belongs to it then.</summary>
    public bool HasMark => _hasKeys && _hasMark;

    /// <summary>True while the component moves.</summary>
    public bool IsMoving => _session.Moves && !_session.IsDone;

    /// <summary>The columns that the panel needs to stand beside the list of the examples.</summary>
    public static int WidthBesideList => WideFrom;

    /// <summary>Handles a key. Returns false when the user goes back to the examples.</summary>
    public bool HandleKey(ConsoleKeyInfo key)
    {
        _news = null;
        if (_hasKeys)
        {
            GiveKey(key);
            return true;
        }

        if (!_knobs.IsOpen)
        {
            switch (key.Key)
            {
                case ConsoleKey.Escape or ConsoleKey.Tab: return false;
                case ConsoleKey.Enter: Use(); return true;
                case ConsoleKey.PageUp: _scroll.Row -= 5; return true;
                case ConsoleKey.PageDown: _scroll.Row += 5; return true;
                case ConsoleKey.R when !_knobs.IsTyping: _knobs.Reset(); return true;
                case ConsoleKey.C when !_knobs.IsTyping: Copy(); return true;
            }
        }

        _knobs.HandleKey(key);
        return true;
    }

    /// <summary>Enter: the component gets the keys, or it runs again.</summary>
    private void Use()
    {
        if (_session.TakesKeys) (_hasKeys, _wasEscape) = (true, false);
        if (_session.IsDone || _session.Moves) _session.Restart();
    }

    private void GiveKey(ConsoleKeyInfo key)
    {
        bool isEscape = key.Key == ConsoleKey.Escape;
        bool goesBack = key.Key == ConsoleKey.E && key.Modifiers.HasFlag(ConsoleModifiers.Control) || isEscape && (_wasEscape || _session.IsDone);
        if (goesBack) _hasKeys = false;
        else if (_hasMark && key is { Modifiers: ConsoleModifiers.Control, Key: ConsoleKey.C or ConsoleKey.X }) CopyMarked(cuts: key.Key == ConsoleKey.X);
        else if (!_session.IsDone) _session.Press(key);
        else if (key.Key == ConsoleKey.Enter) _session.Restart();
        _wasEscape = isEscape && !goesBack;
        _hasMark = _hasKeys && _session.HasMark;
    }

    /// <summary>The component runs in memory, where nobody has a clipboard. So the page copies for it.</summary>
    private void CopyMarked(bool cuts)
    {
        if (_session.Copy(cuts) is not { } text) return;
        _news = UI.Copy(text) ? "The marked text is in the clipboard" : "This terminal cannot copy, but Ctrl+V has the text";
    }

    private void Copy() => _news = UI.Copy(_session.Code) ? "The code is in the clipboard" : "This terminal cannot copy, use the mouse";

    // ------------------------------------------------------------------ the picture

    public UiComponent Draw(int width, int rows)
    {
        double now = _clock.Elapsed.TotalSeconds;
        _session.Pass(now - _shownAt);
        _shownAt = now;

        if (width >= WideFrom)
        {
            int shown = width - KnobColumns - 3;
            return Split.Columns("play", "knobs").Style(SplitStyles.None).Height(rows)
                .Area("knobs", area => area.Size(KnobColumns + 3))
                .Show("play", Component(shown, rows))
                .Show("knobs", new Place(_knobs.Draw(KnobColumns, rows - 1, !_hasKeys)).Pad(3, 1, 0, 0));
        }

        int below = Math.Min(_knobs.IsOpen ? 8 : _knobs.Rows(width), Math.Max(2, rows / 3));
        return new Split("play", "knobs").Style(SplitStyles.None).Height(rows)
            .Area("knobs", area => area.Size(below + 1))
            .Show("play", Component(width, rows - below - 1))
            .Show("knobs", new Place(_knobs.Draw(width, below, !_hasKeys)).Pad(0, 1, 0, 0));
    }

    /// <summary>The living component in its frame, the answer and the code.</summary>
    private Stack Component(int width, int rows)
    {
        const int Frame = 4;
        int inside = Math.Max(1, width - Frame);
        UiComponent? answer = Answer();
        rows -= 2 + (answer is null ? 0 : 1); // the border and the answer

        ScreenBuffer picture = BufferView.Draw(_session.Picture(inside, Math.Clamp(rows * 2 / 3, 5, 16)), inside);
        ScreenBuffer code = Code(_session.Code, width);
        int least = Math.Min(code.Height, Math.Max(3, rows / 4)); // of the code one always sees something
        int high = Math.Min(picture.Height, Math.Max(2, rows - least)), low = rows - high;

        var frame = new Pane(_scroll.Show(picture, high)).Expand().Border(_hasKeys ? Tone.Accent : Tone.Muted);
        if (_hasKeys && _session.IsDone) frame.Title("Done");
        else if (_hasKeys) frame.Title("This has the keys").Footer("Ctrl+E gives them back").FooterAt(TextAlignment.Right);
        var all = new Stack(frame);
        if (answer is not null) all.Add(answer);
        if (code.Height < low)
        {
            all.Add("");
        }
        else if (code.Height > low && low >= 3 && _session.CodeStart > 0)
        {
            // The component is more important than its data.
            code = Code(_session.Code[_session.CodeStart..], width);
            all.Add(UI.Line().Muted("the data stands above this code, c copies all").Shorten());
            low--;
        }

        if (low >= Math.Min(code.Height, 3)) all.Add(new ScrolledView().Show(code, low, "c copies all"));
        return all;
    }

    private static ScreenBuffer Code(string code, int width) => BufferView.Draw(new CodeBlock(code, "csharp").Style(CodeStyles.Plain), width);

    /// <summary>What the program gets, and how it goes on.</summary>
    private StyledLine? Answer()
    {
        if (_news is not null) return UI.Line().Info("ℹ ").Text(_news).Shorten();
        if (_session.Problem is not null || !_session.TakesKeys || !_session.IsDone) return null;
        if (_session.IsCancelled) return UI.Line().Warning("! ").Text("Left with Esc, the program gets no answer").Shorten();
        return (_session.Answer is { } answer ? UI.Line().Success("✓ ").Muted("The program gets  ").Accent(answer) : UI.Line().Success("✓ ").Muted("The program has ended")).Shorten();
    }

    /// <summary>The keys that work now.</summary>
    public (string Key, string Text)[] Keys()
    {
        if (_hasKeys)
        {
            return _session.IsDone ? [("Enter", _session.Answer is null ? "start again" : "ask again"), ("Esc", "back to the knobs")]
                : _wasEscape ? [("Esc", "back to the knobs"), ("any key", "goes to the component")]
                : [("Ctrl+E", "back to the knobs"), ("Esc Esc", "back too"), ("any key", "goes to the component")];
        }

        if (_knobs.IsOpen) return [("↑/↓", "look"), ("type", "filter"), ("Enter", "take"), ("Esc", "as before")];
        var keys = new List<(string, string)> { ("Esc", "back"), ("↑/↓", $"knob {_knobs.Place} of {_knobs.Count}") };
        keys.Add(_knobs.Chosen.Kind switch
        {
            KnobKind.Text => ("type", "change"),
            KnobKind.Toggle => ("Space", "switch"),
            _ => ("←/→", "change"),
        });
        if (_knobs.Chosen.Choices.Count > 0) keys.Add(("/", "all"));
        if (_session.TakesKeys) keys.Add(("Enter", "use it"));
        else if (_session.Moves) keys.Add(("Enter", "start again"));
        if (!_knobs.IsTyping) keys.AddRange([("c", "copy code"), ("r", "reset"), ("t", "theme"), ("q", "quit")]);
        return [.. keys];
    }
}
