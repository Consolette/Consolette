using System.Text;
using Consolette.Input;

namespace Consolette.Rendering;

/// <summary>
/// The lines of a question, a list or a progress bar that are drawn again and again at the same
/// place in the normal output. It remembers how wide every printed line was. When the window got
/// narrower, the terminal has wrapped these lines, so before the next frame their real number is
/// counted again with the new width.
/// </summary>
internal sealed class PromptRegion
{
    private readonly List<int> _printed = new();
    private int _width = WindowWidth();

    public static int WindowWidth() => Math.Max(1, TerminalDetection.GetSize().Width);

    /// <summary>Draws <paramref name="frame"/> over the previous frame. The cursor ends on a new line below it.</summary>
    public void Print(ScreenBuffer frame)
    {
        _width = WindowWidth();
        if (_printed.Count > 0)
        {
            int rows = _printed.Sum(columns => Math.Max(1, (columns + _width - 1) / _width));
            using var output = new StreamTerminalOutput(Console.OpenStandardOutput());
            output.WriteAscii($"\x1b[{rows}A\r\x1b[J");
            output.Flush();
        }

        UI.PrintBuffer(frame);
        _printed.Clear();
        for (int row = 0; row < frame.Height; row++) _printed.Add(UsedColumns(frame, row));
    }

    /// <summary>
    /// Waits for a key. Returns false at once when the window has another width: draw again and call
    /// it again. ConsoleInputReader.TryReadKey alone never returns without a key, so a resize
    /// would only be seen after the next key.
    /// </summary>
    public bool WaitForKey(IInputReader reader, CancellationToken cancellationToken)
    {
        if (reader is not ConsoleInputReader console) return true;
        while (!console.PeekKey())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (WindowWidth() != _width) return false;
            Thread.Sleep(16);
        }

        return true;
    }

    private static int UsedColumns(ScreenBuffer frame, int row)
    {
        for (int column = frame.Width - 1; column >= 0; column--)
        {
            if (!frame.ReadCell(column, row).IsEmpty) return column + 1;
        }

        return 0;
    }
}
