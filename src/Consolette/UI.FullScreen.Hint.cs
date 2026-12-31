using Consolette.Rendering;

namespace Consolette;

// Hints: what a component is for, beside the pointer that rests on it. They lie on the finished picture, so the program is not asked for a new one.
public sealed partial class UiScreen
{
    private static readonly TimeSpan HintAfter = TimeSpan.FromMilliseconds(500), HintStays = TimeSpan.FromSeconds(10);

    private const int WidestHint = 48;

    /// <summary>The hint of the component below the pointer.</summary>
    /// <param name="Text">What it says.</param>
    /// <param name="Pointer">The last place of the pointer.</param>
    /// <param name="At">The place where it stands, or null as long as it waits.</param>
    private sealed record PointedHint(StyledLine Text, (int Column, int Row) Pointer, (int Column, int Row)? At);

    private bool _hints; // the last picture has a component with a hint
    private PointedHint? _hint;
    private ITimer? _hintClock;

    /// <summary>The pointer was moved while no button was down.</summary>
    private void Hover(MouseReport report)
    {
        if (!_hints && _hint is null) return;
        lock (_gate)
        {
            (int, int) pointer = (report.Column, report.Row);
            if (HintBelow(pointer) is not { } text) DropHint();
            else if (_hint is not { At: not null } shown)
            {
                _hint = new PointedHint(text, pointer, null);
                WaitForHint(HintAfter); // it begins anew with every movement
            }
            else if (text.PlainText == shown.Text.PlainText) _hint = shown with { Pointer = pointer };
            else
            {
                _hint = new PointedHint(text, pointer, pointer); // whoever reads one after the other does not wait for each of them
                WaitForHint(HintStays);
                Repaint();
            }
        }
    }

    /// <summary>There is a new picture. Nothing with a hint can be below the pointer any more, or the same component says something else now.</summary>
    private void SettleHint()
    {
        Follow();
        if (_hint is null) return;
        lock (_gate)
        {
            if (_hint is not { } hint) return;
            if (HintBelow(hint.Pointer) is { } text) _hint = hint with { Text = text };
            else ForgetHint();
        }
    }

    /// <summary>The hint of the component in this place, or of the nearest one around it. A question on the window has the pointer for itself.</summary>
    private StyledLine? HintBelow((int Column, int Row) place) =>
        _hints && HasMouse && _layers.Length == 0 && _clicks?.At(place.Column, place.Row) is var (seen, _, _) ? HintOf(seen) : null;

    private StyledLine? HintOf(IKeyTaker seen) => Nearest(seen, static one => one.Hint is not null)?.Hint;

    private void WaitForHint(TimeSpan time)
    {
        _hintClock ??= _output.Clock.CreateTimer(_ => HintIsDue(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _hintClock.Change(time, Timeout.InfiniteTimeSpan);
    }

    /// <summary>The pointer has rested long enough, or the hint was there long enough.</summary>
    private void HintIsDue()
    {
        try
        {
            lock (_gate)
            {
                if (_hint is not { } hint || !_open) return;
                if (hint.At is null)
                {
                    _hint = hint with { At = hint.Pointer };
                    WaitForHint(HintStays);
                }
                else ForgetHint();

                Repaint();
            }
        }
        catch (Exception)
        {
            // The terminal is gone. The thread of the program notices it by itself, and nobody can catch an error of this one.
        }
    }

    /// <summary>Takes the hint away: after a key, after a click and when the pointer has left the component. It comes again after the next movement.</summary>
    private void DropHint()
    {
        if (_hint is null) return;
        lock (_gate)
        {
            bool shown = _hint is { At: not null };
            ForgetHint();
            if (shown) Repaint();
        }
    }

    private void ForgetHint()
    {
        _hint = null;
        _hintClock?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    private void EndHints()
    {
        lock (_gate)
        {
            _hintClock?.Dispose();
            (_hint, _hintClock) = (null, null);
        }
    }

    /// <summary>Puts the hint on the picture, below the pointer or above it. In a small window it has no frame.</summary>
    private void DrawHint(ScreenBuffer frame)
    {
        if (_hint is not { At: { } at } hint) return;
        UiTheme theme = ThemeManager.Current;
        bool ascii = UI.Prompts.Style.Ascii || theme.Glyphs == ThemeGlyphs.Ascii, framed = frame.Width >= 16 && frame.Height >= 8;
        var box = new Frame(ascii ? PaneStyles.Ascii : PaneStyles.Rounded, theme) { Border = theme.BorderStyle };
        List<Row> rows = hint.Text.RowsFor(Math.Max(1, Math.Min(WidestHint, frame.Width) - (framed ? box.Across : 0)));
        int widest = RowKit.Widest(rows);
        rows = framed ? box.Around(rows, widest + box.Across) : [.. rows.Select(row => row.Pad(widest).OnSelection(theme))];
        Layers.PutBeside(frame, rows, at, ascii ? OverlayStyles.Ascii : framed ? OverlayStyles.Soft : new OverlayStyle { Shadow = ShadowKind.None }, theme);
    }
}
