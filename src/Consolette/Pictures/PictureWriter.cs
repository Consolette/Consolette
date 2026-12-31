using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Shows the pixels of the pictures in a window, for one kind of terminal. It knows what the terminal shows now and writes only what is different.</summary>
internal abstract class PictureWriter
{
    private protected const int MostPixels = 4_000_000; // of one picture

    /// <summary>A blank that is not taken for the empty end of a row. That would be erased, and in some terminals the pixels with it.</summary>
    private protected static readonly Rune Blank = new('\u00a0');

    public abstract PictureMode Mode { get; }

    /// <summary>The size of a character in pixels.</summary>
    public (double Width, double Height) Cell { get; set; }

    /// <summary>True when a picture that only moves needs no new pixels, because the terminal keeps them.</summary>
    public abstract bool CanMove { get; }

    /// <summary>False when a picture in the last row would move the whole window up.</summary>
    public abstract bool CanBeLast { get; }

    /// <summary>True when a text can stand on the pixels.</summary>
    public abstract bool CanBeBelow { get; }

    /// <summary>What stands in the cells of this picture below its pixels, or null when its blocks can stay there because nobody sees them.</summary>
    public abstract Rune? Below(PicturePlace place);

    /// <summary>The size of a picture in pixels, or null when it is too large.</summary>
    public abstract (int Width, int Height)? SizeOf(PictureMark mark);

    /// <summary>True when the pixels can be shown at this place without more work.</summary>
    public abstract bool Knows(PicturePlace place);

    /// <summary>True when the pixels of this picture have been made already, for any place.</summary>
    public abstract bool Has(PictureMark mark);

    /// <summary>Makes the pixels of a picture. It uses nothing that another thread can change, so it needs no lock.</summary>
    public abstract PictureImage Make(PictureMark mark, int width, int height);

    /// <summary>Gets ready to show a picture at a new place. <paramref name="image"/> has its pixels when they are new.</summary>
    public abstract void Learn(PicturePlace place, PictureImage? image);

    /// <summary>
    /// Makes the codes for the pictures of a frame. <paramref name="places"/> are only known ones, <paramref name="frame"/> has no marks any more, and
    /// <paramref name="shown"/> is what the terminal shows now, or an empty frame after it was cleared (<paramref name="all"/>).
    /// </summary>
    public abstract PictureCodes Write(List<PicturePlace> places, ScreenBuffer frame, ScreenBuffer shown, bool all, ColorMode colors);

    /// <summary>The codes that take everything away. The terminal has no pixels of this window then.</summary>
    public abstract string Leave();

    private protected static void Write(Stream to, string codes) => to.Write(Encoding.ASCII.GetBytes(codes));

    /// <summary>The cursor goes to a cell of the window.</summary>
    private protected static string At(int column, int row) => $"\e[{row + 1};{column + 1}H";
}

/// <summary>The pixels of a picture, as a terminal needs them.</summary>
internal abstract class PictureImage(PictureMark mark)
{
    /// <summary>The same number for a picture that looks the same.</summary>
    public ulong Print { get; } = mark.Print;
}

/// <summary>A rectangle of cells. With <paramref name="HasSigns"/> a character stands on the picture in each of them, else in none.</summary>
internal readonly record struct CellBox(int Column, int Row, int Across, int Down, bool HasSigns = false);
