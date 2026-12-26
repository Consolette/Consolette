using Consolette.Rendering;

namespace Consolette;

// What a program prints while its picture fills the window. It would destroy the picture and be gone with it, so it waits here
// and comes when the normal screen is back.
public sealed partial class UiScreen : ITextCatcher
{
    /// <summary>A program that runs for days must not fill the memory. The last texts are the interesting ones.</summary>
    private const int MostTexts = 1000;

    private readonly Queue<Action<UiOutput>> _texts = [];
    private CaughtConsole? _console;
    private int _forgotten;
    private bool _isWritten;

    /// <summary>True while text has to wait. Before the first picture the window is empty, and text can stand there too.</summary>
    private bool KeepsText => _interactive && !_plain && _open;

    bool ITextCatcher.KeepsText => KeepsText;

    bool ITextCatcher.Take(TextWriter writer, string text)
    {
        if (!Keep(_ =>
        {
            writer.Write(text);
            writer.Flush();
        }))
        {
            return false;
        }

        if (_draw is not null) return true;
        writer.Write(text);
        writer.Flush();
        return true;
    }

    /// <summary>Keeps what a thread writes to the normal output that knows nothing of the window. False when the window does not need it.</summary>
    internal bool Catch(UiOutput output, ReadOnlySpan<byte> codes)
    {
        if (!KeepsText) return false;
        byte[] copy = codes.ToArray();
        return Keep(_ => output.WriteBytes(copy));
    }

    /// <summary>Keeps a text for the time after the window. False when it can be written at once.</summary>
    private bool Keep(Action<UiOutput> write)
    {
        lock (_texts)
        {
            if (!KeepsText || _isWritten) return false;
            _texts.Enqueue(write);
            if (_texts.Count <= MostTexts) return true;
            _texts.Dequeue();
            _forgotten++;
            return true;
        }
    }

    /// <summary>Writes everything that waited. The normal screen is back.</summary>
    private void WriteTexts()
    {
        _console?.Dispose();
        _console = null;
        Action<UiOutput>[] texts;
        int forgotten;
        lock (_texts)
        {
            (texts, forgotten, _isWritten) = ([.. _texts], _forgotten, true);
            _texts.Clear();
            _forgotten = 0;
        }

        if (forgotten > 0) _output.Print(new StyledLine(string.Empty).Muted(Said($"… {forgotten} earlier texts are left out")));
        foreach (Action<UiOutput> write in texts)
        {
            if (_outer?.Keep(write) != true) write(_output); // below another window it goes on waiting
        }
    }

    internal sealed partial class Output
    {
        /// <summary>What the program prints. The picture of a question is drawn with the other methods, and it belongs into the window.</summary>
        internal override int Print(UiComponent component, bool wide = false)
        {
            if (!screen.KeepsText) return base.Print(component, wide);
            ScreenBuffer frame = PlainText.Draw(Colors == ColorMode.None, () => component.Draw(Width), asked: true);
            if (frame.Height == 0) return 0;
            screen._console?.FlushRest(); // a line without an end is a line of its own
            bool kept = screen.Keep(output => output.WriteFrame(frame));
            if (!kept || screen._draw is null) base.WriteFrame(frame);
            return frame.Height;
        }

        /// <summary>Rows of a guide, for example. A question on a picture is not drawn with this.</summary>
        internal override void WriteFrame(ScreenBuffer frame, string before = "", byte[]? after = null)
        {
            if (screen._draw is null || !screen.Keep(output => output.WriteFrame(frame, before, after))) base.WriteFrame(frame, before, after);
        }

        internal override void WriteText(string text)
        {
            if (screen.KeepsText)
            {
                screen._console?.FlushRest();
                if (screen.Keep(output => output.WriteText(text)))
                {
                    // Past the console, or the text would be caught there a second time.
                    if (screen._draw is null) WriteBytes(System.Text.Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\r\n")));
                    return;
                }
            }

            screen._dirty = true;
            screen.LeaveField();
            below.WriteText(text);
        }
    }
}
