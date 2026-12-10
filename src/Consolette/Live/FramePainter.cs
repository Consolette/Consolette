using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Draws a picture again and again at the same place in the normal output. It only makes the codes, somebody else
/// writes them. Between two pictures the cursor stands at the start of the line below the picture. Everything is
/// relative to that line, so it never matters where on the screen the picture is.
/// </summary>
internal sealed class FramePainter(ColorMode colors)
{
    private readonly FrameDiff _diff = new() { ErasesLineEnds = true };
    private readonly List<byte> _codes = [];
    private ScreenBuffer? _shown;

    /// <summary>True when nothing of it is on the screen.</summary>
    public bool IsEmpty => _shown is null;

    /// <summary>The codes since the last <see cref="Take"/>.</summary>
    public int Length => _codes.Count;

    /// <summary>Hands over the codes and starts with none.</summary>
    public byte[] Take()
    {
        byte[] codes = [.. _codes];
        _codes.Clear();
        return codes;
    }

    public FramePainter Put(string codes)
    {
        _codes.AddRange(Encoding.UTF8.GetBytes(codes));
        return this;
    }

    public void Put(ReadOnlySpan<byte> codes) => _codes.AddRange(codes);

    /// <summary>
    /// Shows these rows instead of the ones before. Only cells that changed are written. In a window with another
    /// width the old rows are taken away first, because the terminal may have wrapped them.
    /// </summary>
    public void Draw(ScreenBuffer frame)
    {
        if (_shown is not null && _shown.Width != frame.Width) Erase(frame.Width);
        if (frame.Height == 0)
        {
            Erase(frame.Width);
            return;
        }

        int before = _shown?.Height ?? 0;
        _diff.Compute(Rows(_shown, frame.Width, frame.Height), frame, colors);
        if (_diff.Length > 0 || before != frame.Height)
        {
            if (before > 0) Put($"\x1b[{before}A\r");
            Put(_diff.Bytes);
            // A line feed also works in the last row of the window, where the cursor cannot simply go down.
            Put("\r" + new string('\n', frame.Height - (_diff.Length > 0 ? _diff.CursorRow : 0)));
            if (before > frame.Height) Put("\x1b[J");
        }

        _shown = frame;
    }

    /// <summary>Takes the picture away. The cursor stands where it began.</summary>
    public void Erase(int width)
    {
        if (_shown is null) return;
        int rows = Enumerable.Range(0, _shown.Height).Sum(y => Math.Max(1, (UsedColumns(_shown, y) + width - 1) / width));
        Put($"\x1b[{rows}A\r\x1b[J");
        _shown = null;
    }

    /// <summary>Leaves the picture on the screen. The next one stands below it.</summary>
    public void Forget() => _shown = null;

    private static ScreenBuffer Rows(ScreenBuffer? old, int width, int height)
    {
        if (old?.Height == height) return old;
        var rows = ScreenBuffer.Create(width, height);
        if (old is not null) Array.Copy(old.Cells, rows.Cells, width * Math.Min(height, old.Height));
        return rows;
    }

    /// <summary>The columns of a row up to the last cell that shows something.</summary>
    internal static int UsedColumns(ScreenBuffer frame, int row)
    {
        for (int column = frame.Width - 1; column >= 0; column--)
        {
            if (!frame.ReadCell(column, row).IsEmpty) return column + 1;
        }

        return 0;
    }
}
