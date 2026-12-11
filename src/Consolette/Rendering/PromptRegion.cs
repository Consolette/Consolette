using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// The lines of a question, a list or a progress bar that are drawn again and again at the same
/// place in the normal output. It remembers how wide every printed line was. When the window got
/// narrower, the terminal has wrapped these lines, so before the next frame their real number is
/// counted again with the new width.
/// </summary>
internal sealed class PromptRegion(UiOutput? output = null)
{
    private readonly List<int> _printed = new();
    private int _width = Math.Max(1, (output ?? UI.Output).Width);

    private UiOutput Output => output ?? UI.Output;

    /// <summary>True when the window has another width than at the last frame.</summary>
    public bool IsOutdated => Output.Width != _width;

    /// <summary>Draws <paramref name="frame"/> over the previous frame. The cursor ends on a new line below it.</summary>
    public void Print(ScreenBuffer frame)
    {
        _width = Output.Width;
        Write(() => Output.WriteFrame(frame, before: EraseCodes()));
        _printed.Clear();
        for (int row = 0; row < frame.Height; row++) _printed.Add(FramePainter.UsedColumns(frame, row));
    }

    /// <summary>Removes the last frame. The cursor ends where the frame began.</summary>
    public void Erase()
    {
        _width = Output.Width;
        WriteCodes(EraseCodes());
        _printed.Clear();
    }

    /// <summary>A question asked while something moves: the moving picture goes away until it is answered.</summary>
    private void Write(Action draw)
    {
        if (Output.Stage is { } stage) stage.DrawPrompt(draw);
        else draw();
    }

    /// <summary>Writes codes for the question, for example the ones that hide the cursor.</summary>
    public void WriteCodes(string codes) => Write(() => Output.WriteCodes(codes));

    /// <summary>Says that the question still waits, so what moved before it stays away.</summary>
    public void Waits() => Output.Stage?.PromptWaits();

    private string EraseCodes() => _printed.Count == 0
        ? string.Empty
        : $"\x1b[{_printed.Sum(columns => Math.Max(1, (columns + _width - 1) / _width))}A\r\x1b[J";
}
