using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The real pixels in a window. The window knows only this class: a picture makes the one that does the work, so a native program without pictures carries
/// nothing of it.
/// </summary>
internal abstract class PictureLayer
{
    /// <summary>
    /// Looks at a frame of the window and makes the pixels that it needs. The caller holds no lock, because that can take a moment.
    /// </summary>
    /// <param name="frame">The frame, with the marks of its pictures.</param>
    /// <param name="all">The window is drawn completely, for example in another size.</param>
    /// <param name="isLater">Nobody waits: the clock looks once more at a frame that everybody sees already.</param>
    public abstract void Prepare(ScreenBuffer frame, bool all, bool isLater);

    /// <summary>
    /// Takes the marks of the pictures out of a frame that is written now. Where real pixels are shown, its cells become blank. It does not ask the program for
    /// anything, so it can be done by every thread.
    /// </summary>
    /// <param name="frame">The finished frame.</param>
    /// <param name="shown">What the terminal shows now.</param>
    /// <param name="all">The terminal was cleared, and everything is drawn again.</param>
    /// <param name="colors">The colors of the terminal.</param>
    public abstract PictureCodes Take(ScreenBuffer frame, ScreenBuffer shown, bool all, ColorMode colors);

    /// <summary>The codes that take all pixels away, because something else comes on the screen now.</summary>
    public abstract string Leave();
}

/// <summary>What <see cref="PictureLayer.Take"/> has made of a frame.</summary>
/// <param name="Frame">The frame without marks.</param>
/// <param name="Shown">What the terminal shows. A cell that has to be written in any case has a sign here that stands nowhere.</param>
/// <param name="Before">Codes before the changes of the text. They change nothing that can be seen.</param>
/// <param name="After">Codes behind them.</param>
internal readonly record struct PictureCodes(ScreenBuffer Frame, ScreenBuffer Shown, byte[] Before, byte[] After);
