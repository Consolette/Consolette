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

    /// <summary>True while text has to wait. Before the first picture the window is empty, and text can stand there too.</summary>
    private bool KeepsText => _interactive && !_plain && _open;

    bool ITextCatcher.KeepsText => KeepsText;

    bool ITextCatcher.Take(TextWriter writer, string text)
    {
        if (!KeepsText) return false;
        Keep(_ =>
        {
            writer.Write(text);
            writer.Flush();
        });
        if (_draw is not null) return true;
        writer.Write(text);
        writer.Flush();
        return true;
    }

    private void Keep(Action<UiOutput> write)
    {
        lock (_texts)
        {
            _texts.Enqueue(write);
            if (_texts.Count <= MostTexts) return;
            _texts.Dequeue();
            _forgotten++;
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
            (texts, forgotten) = ([.. _texts], _forgotten);
            _texts.Clear();
            _forgotten = 0;
        }

        if (forgotten > 0) _output.Print(new StyledLine(string.Empty).Muted($"… {forgotten} earlier texts are left out"));
        foreach (Action<UiOutput> write in texts) write(_output);
    }

    internal sealed partial class Output
    {
        /// <summary>What the program prints. The picture of a question is drawn with the other methods, and it belongs into the window.</summary>
        internal override int Print(UiComponent component, bool wide = false)
        {
            if (!screen.KeepsText) return base.Print(component, wide);
            ScreenBuffer frame = PlainText.Draw(Colors == ColorMode.None, () => component.Draw(Width));
            if (frame.Height == 0) return 0;
            screen._console?.FlushRest(); // a line without an end is a line of its own
            screen.Keep(output => output.WriteFrame(frame));
            if (screen._draw is null) WriteFrame(frame);
            return frame.Height;
        }

        internal override void WriteText(string text)
        {
            if (screen.KeepsText)
            {
                screen._console?.FlushRest();
                screen.Keep(output => output.WriteText(text));
                if (screen._draw is not null) return;
            }

            screen._dirty = true;
            screen.LeaveField();
            below.WriteText(text);
        }
    }
}
