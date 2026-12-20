using Consolette.Rendering;

namespace Consolette;

// What lies on top of a full screen picture: questions, short messages, and the parts of the picture that take keys.
public sealed partial class UiScreen
{
    /// <summary>A question that lies on the picture.</summary>
    internal sealed class Layer(OverlayStyle style, Spot spot, bool wide)
    {
        public List<Row> Rows { get; set; } = [];

        public OverlayStyle Style => style;

        public Spot Spot => spot;

        /// <summary>It goes from side to side, so it also touches the edge of the window.</summary>
        public bool Wide => wide;
    }

    [ThreadStatic] private static List<IKeyTaker>? _found;

    private readonly List<Layer> _layers = [];
    private List<IKeyTaker> _takers = [];
    private ToastPile? _toasts;
    private ITimer? _clock;
    private ScreenBuffer? _page; // the picture with the questions, without the short messages
    private int _used;

    /// <summary>The window that a program uses now, when questions can lie on it.</summary>
    internal static UiScreen? Of(UiOutput output) => output is Output { Screen: { _interactive: true, _plain: false } screen } ? screen : null;

    // ------------------------------------------------------------------ questions

    /// <summary>Draws the picture again with this layer on it.</summary>
    internal void Lay(Layer layer)
    {
        if (!_layers.Contains(layer)) _layers.Add(layer);
        Draw();
    }

    /// <summary>Takes the layer away. The picture looks as before.</summary>
    internal void Lift(Layer layer)
    {
        if (_layers.Remove(layer) && !IsCtrlC) Draw();
    }

    private void LayOver(ScreenBuffer frame)
    {
        // Only the last question dims the picture, else what is below three of them would be invisible.
        for (int i = 0; i < _layers.Count; i++)
        {
            Layer layer = _layers[i];
            OverlayStyle look = i == _layers.Count - 1 ? layer.Style : layer.Style with { Dims = false, Veil = null };
            Caret.Forget(frame); // the keys go to what lies on top
            Layers.Put(frame, layer.Rows, layer.Spot, look, ThemeManager.Current, sides: layer.Wide ? 0 : 2, above: layer.Wide || frame.Height < 12 ? 0 : 1);
        }
    }

    // ------------------------------------------------------------------ short messages

    /// <summary>
    /// Shows a short message in a corner for some seconds: <c>screen.Toast("Saved")</c>. It goes by itself, and several stand below
    /// each other. In a pipe it is one line of text.
    /// </summary>
    public void Toast(StyledLine message, Tone tone = Tone.Success) => Toast(new Toast(message, tone));

    /// <summary>Shows a message with your own look, place or time, or with any component in it.</summary>
    public void Toast(Toast toast)
    {
        ArgumentNullException.ThrowIfNull(toast);
        if (!_interactive || _plain)
        {
            _output.Print(toast.AsLine());
            return;
        }

        lock (_gate)
        {
            _toasts ??= new ToastPile(_output.Clock, isTest: _output is MemoryOutput);
            _toasts.Add(toast);
            _clock ??= _output.Clock.CreateTimer(_ => Tick(), null, ToastPile.Beat, ToastPile.Beat);
        }

        Refresh();
    }

    /// <summary>Draws the last picture again, without asking the program for a new one.</summary>
    private void Refresh()
    {
        lock (_gate)
        {
            _page ??= ScreenBuffer.Create(Width, Height);
            if ((_page.Width, _page.Height) == (Width, Height)) Write(_page, _used); // else a new picture comes soon
        }
    }

    private void Tick()
    {
        lock (_gate)
        {
            if (_toasts is null || !_open) return;
            bool changed = _toasts.Pass();
            if (_toasts.IsEmpty)
            {
                _clock?.Dispose();
                _clock = null;
            }

            if (!changed) return;
            try
            {
                Refresh();
            }
            catch (OperationCanceledException)
            {
                // The terminal is gone. The thread of the program notices it by itself.
            }
        }
    }

    private ScreenBuffer WithToasts(ScreenBuffer page)
    {
        if (_toasts is null || _toasts.IsEmpty) return page;
        var frame = ScreenBuffer.Create(page.Width, page.Height);
        page.Cells.CopyTo(frame.Cells, 0);
        _toasts.Cover(frame, ThemeManager.Current);
        return frame;
    }

    private void EndToasts()
    {
        lock (_gate)
        {
            _clock?.Dispose();
            (_clock, _toasts) = (null, null);
        }
    }

    // ------------------------------------------------------------------ parts of the picture that take keys

    /// <summary>
    /// Gives a key to the part of the picture that can use it: a <see cref="Section"/> or an <see cref="Accordion"/>, wherever it stands.
    /// Tab goes to the next one. Returns false when the key means nothing there, so the program can use it.
    /// </summary>
    public bool Use(ConsoleKeyInfo key)
    {
        int at = _takers.FindIndex(part => part.HasFocus);
        if (at < 0) return false;
        if (_takers[at].TakeKey(key)) return true;
        if (key.Key != ConsoleKey.Tab || _takers.Count < 2) return false;
        int step = (key.Modifiers & ConsoleModifiers.Shift) != 0 ? -1 : 1;
        _takers[at].HasFocus = false;
        _takers[(at + step + _takers.Count) % _takers.Count].HasFocus = true;
        return true;
    }

    /// <summary>A part says that it is in the picture that is drawn now. This works in every pane, stack and column.</summary>
    internal static void Meet(IKeyTaker part)
    {
        if (_found is { } found && !found.Contains(part)) found.Add(part);
    }

    private List<Row> Fill(UiComponent component, int width, int height)
    {
        List<IKeyTaker>? before = _found;
        List<IKeyTaker> found = _found = [];
        try
        {
            List<Row> rows = component.Fill(width, height);
            foreach (IKeyTaker part in _takers.Except(found)) part.HasFocus = false;
            // The part with the keys is drawn last, because it gets the free rows. The order for Tab must not change with that.
            _takers = [.. _takers.Where(found.Contains), .. found.Except(_takers)];
            if (_takers.Count == 0 || _takers.Exists(part => part.HasFocus)) return rows;
            _takers[0].HasFocus = true;
            return component.Fill(width, height); // now it shows where the user is
        }
        finally
        {
            _found = before;
        }
    }
}

/// <summary>A part of a picture that the user can work with.</summary>
internal interface IKeyTaker
{
    /// <summary>The keys go to this part, and it shows that.</summary>
    bool HasFocus { get; set; }

    /// <summary>Uses one key. Returns false when the key means nothing here.</summary>
    bool TakeKey(ConsoleKeyInfo key);
}
