using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The part of the screen that <see cref="UI.Live"/> draws again and again. It stays at the current
/// position, follows the size of the window and leaves the last picture on the screen.
/// </summary>
public sealed class LiveArea
{
    private readonly PromptRegion _region = new();
    private readonly bool _interactive = UI.Output.IsInteractive;
    private readonly object _lock = new();
    private UiComponent? _last;
    private List<Row>? _shown;
    private int _shownWidth;

    internal LiveArea()
    {
    }

    /// <summary>Shows this component instead of the one before. Can be called from any thread.</summary>
    public void Show(UiComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        lock (_lock)
        {
            _last = component;
            if (!_interactive) return;

            (int width, int height) = UI.Output.Size;
            width = Math.Max(1, width);
            // A screen layout gets the window, everything else is as high as it needs.
            List<Row> rows = component.WantsHeight ? component.Fill(width, Math.Max(1, height - 1)) : component.RowsFor(width);
            // What scrolled out of the window cannot be drawn again, so the area is never higher than the window.
            if (rows.Count > height - 1) rows.RemoveRange(Math.Max(1, height - 1), rows.Count - Math.Max(1, height - 1));
            if (width == _shownWidth && _shown is not null && Same(rows, _shown)) return;

            var frame = ScreenBuffer.Create(width, Math.Max(1, rows.Count));
            TextLayout.Draw(frame, 0, 0, rows, frame.Height);
            _region.Print(frame);
            (_shown, _shownWidth) = (rows, width);
        }
    }

    private static bool Same(List<Row> a, List<Row> b) =>
        a.Count == b.Count && !a.Where((row, i) => !row.SequenceEqual(b[i])).Any();

    /// <summary>A pipe or a file gets only the last picture.</summary>
    internal void Finish()
    {
        if (!_interactive && _last is not null) UI.Print(_last);
    }
}
