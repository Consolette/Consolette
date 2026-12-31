using Consolette.Rendering;

namespace Consolette;

// What lies on top of a full screen picture: questions and short messages.
public sealed partial class UiScreen
{
    /// <summary>A question that lies on the picture.</summary>
    internal sealed class Layer(LayerPlace place)
    {
        public List<Row> Rows { get; set; } = [];

        public LayerPlace Place => place;

        /// <summary>What is below the pointer looks different here, so the terminal has to tell every movement.</summary>
        public bool Follows { get; init; }
    }

    private volatile Layer[] _layers = []; // a new array for every change, because another thread can draw at the same time
    private volatile ToastPile? _toasts;
    private ITimer? _clock;
    private ScreenBuffer? _page; // the picture with the questions, without the short messages
    private int _used;

    /// <summary>The window that a program uses now, when questions can lie on it. Also for a thread that was started before the window.</summary>
    internal static UiScreen? Of(UiOutput output) => Front(GuideOutput.Without(output)) is Output { Screen: { _interactive: true, _plain: false } screen } ? screen : null;

    /// <summary>
    /// The output that the user sees now. Work that was started before a window was opened knows only the normal output, and work that was
    /// started in a window can go on after it.
    /// </summary>
    internal static UiOutput Front(UiOutput output)
    {
        if (output is GuideOutput guide) return Front(guide.Below) is var below && ReferenceEquals(below, guide.Below) ? guide : guide.On(below);
        while (output is Output { Screen: { _isGone: true } gone }) output = gone._output;
        UiScreen? front = output is Output own ? own.Screen : output.Stage?.Screen;
        while (front?._inner is { } inner) front = inner;
        // Who has given the terminal to another program sees only the windows that were opened after that.
        return front is { IsLentHere: true } ? Front(front.Lowest._output) : front?.Writer ?? output;
    }

    /// <summary>What gives the keys of an output, or null for the console of the program.</summary>
    internal static object? KeysOf(UiOutput output)
    {
        if (UI.TestKeys is { } test) return test;
        output = GuideOutput.Without(output);
        while (output is Output window) output = window.Below;
        return output is RemoteTerminal remote ? remote.Keys : output is MemoryOutput or MemoryScreen ? output : null;
    }

    /// <summary>True when there is something that a question must not destroy. In an empty window it stands like in the normal output.</summary>
    internal bool HasPicture => _draw is not null;

    // ------------------------------------------------------------------ questions

    /// <summary>Draws the picture again with this layer on it.</summary>
    internal void Lay(Layer layer)
    {
        if (!_layers.Contains(layer))
        {
            _layers = [.. _layers, layer];
            Follow();
        }

        Draw(asks: true);
    }

    /// <summary>Takes the layer away. The picture looks as before.</summary>
    internal void Lift(Layer layer)
    {
        if (!_layers.Contains(layer)) return;
        _layers = [.. _layers.Where(other => other != layer)];
        Follow();
        if (!IsCtrlC) Draw(asks: true);
    }

    private void LayOver(ScreenBuffer frame)
    {
        // Only the last question that dims the picture does it, else what is below three of them would be invisible.
        Layer[] layers = _layers;
        int dims = Array.FindLastIndex(layers, layer => layer.Place.Look is { Dims: true } or { Veil: not null });
        for (int i = 0; i < layers.Length; i++)
        {
            (List<Row> rows, LayerPlace place) = (layers[i].Rows, layers[i].Place);
            OverlayStyle look = i >= dims ? place.Look : place.Look with { Dims = false, Veil = null };
            Caret.Forget(frame); // the keys go to what lies on top
            if (place.At is { } cell) Layers.PutBeside(frame, rows, cell, look, ThemeManager.Current);
            else Layers.Put(frame, rows, place.Spot, look, ThemeManager.Current, sides: place.Wide ? 0 : 2, above: place.Wide || frame.Height < 12 ? 0 : 1);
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

        ToastPile toasts;
        lock (_gate)
        {
            toasts = _toasts ??= new ToastPile(_output.Clock);
            if (!_open) toasts.Hold();
        }

        toasts.Add(toast, Width, Height, ThemeManager.Current); // not in the lock: the message can hold a component of the program
        toasts.Draw(Width, Height, ThemeManager.Current);
        lock (_gate) _clock ??= _output.Clock.CreateTimer(_ => Tick(), null, ToastPile.Beat, ToastPile.Beat);
        Repaint();
    }

    /// <summary>Draws the last picture again, without asking the program for a new one.</summary>
    private void Repaint()
    {
        lock (_gate)
        {
            _page ??= ScreenBuffer.Create(Width, Height);
            if ((_page.Width, _page.Height) == (Width, Height)) Write(_page, _used); // else a new picture comes soon
        }
    }

    /// <summary>The window is free again, after another one or another program. The code of this one can be busy, so it is not asked for a picture.</summary>
    private void ShowAgain()
    {
        if (_draw is null || _plain) return;
        try
        {
            Repaint();
        }
        catch (OperationCanceledException)
        {
            // The terminal is gone. The work notices it by itself.
        }
    }

    private void Tick()
    {
        try
        {
            if (_toasts is not { } toasts || !_open || !toasts.Pass()) return;
            toasts.Draw(Width, Height, ThemeManager.Current);
            lock (_gate)
            {
                if (_toasts is null || !_open) return;
                if (toasts.IsEmpty)
                {
                    _clock?.Dispose();
                    _clock = null;
                }

                Repaint();
            }
        }
        catch (Exception)
        {
            // The terminal is gone. The thread of the program notices it by itself, and nobody can catch an error of this one.
        }
    }

    private ScreenBuffer WithToasts(ScreenBuffer page)
    {
        if (_toasts is null or { IsEmpty: true } && _hint is not { At: not null }) return page;
        var frame = ScreenBuffer.Create(page.Width, page.Height);
        frame.Start(page);
        _toasts?.Cover(frame, ThemeManager.Current);
        DrawHint(frame);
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
}
