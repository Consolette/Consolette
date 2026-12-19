using System.Text;
using Consolette.Rendering;

namespace Consolette;

// The output of a whole program: as a picture for a document, and for tests.
public static partial class UI
{
    private static readonly AsyncLocal<UiKeys?> Keys = new();

    /// <summary>The keys of <see cref="Test"/> while a program runs in it.</summary>
    internal static UiKeys? TestKeys => Keys.Value;
    private static readonly Lock WriterGate = new();
    private static TextWriter? _consoleWriter;
    private static int _recordings;

    /// <summary>
    /// Runs <paramref name="work"/> and returns a picture of everything it wrote, also with <c>Console.WriteLine</c>. Nothing is
    /// shown. <c>UI.Record(() => Report()).Save("report.svg")</c>
    /// </summary>
    public static Recording Record(Action work, int width = 80)
    {
        ArgumentNullException.ThrowIfNull(work);
        var output = new MemoryOutput(width, 24, interactive: false);
        RunIn(output, null, work);
        return output.All();
    }

    /// <summary>
    /// Runs a program or a part of it in a terminal in memory, with the keys of <paramref name="keys"/>, and returns what it showed:
    /// <c>UI.Test(() => Program.Run(), keys => keys.Type("Ann").Enter()).Contains("Hello Ann")</c>.
    /// It works in every test framework, and several tests can run at the same time.
    /// </summary>
    public static Recording Test(Action program, Action<UiKeys>? keys = null, int width = 80, int height = 24)
    {
        ArgumentNullException.ThrowIfNull(program);
        var output = new MemoryOutput(width, height, interactive: true);
        var pressed = new UiKeys(output, Redirected.Value);
        keys?.Invoke(pressed);
        RunIn(output, pressed, program);
        return Shown(output, pressed);
    }

    private static Recording Shown(MemoryOutput output, UiKeys pressed)
    {
        pressed.End();
        return new Recording(output.All().Draw(output.Width)) { FullScreen = output.FullScreen };
    }

    /// <summary>Runs something with another output, null is <see cref="Output"/> as the program set it.</summary>
    internal static void With(UiOutput? output, Action work)
    {
        UiOutput? before = Redirected.Value;
        Redirected.Value = output;
        try
        {
            work();
        }
        finally
        {
            Redirected.Value = before;
        }
    }

    private static void RunIn(MemoryOutput output, UiKeys? keys, Action work)
    {
        (UiOutput? before, UiKeys? keysBefore) = (Redirected.Value, Keys.Value);
        CatchConsole();
        (Redirected.Value, Keys.Value) = (output, keys ?? keysBefore);
        try
        {
            work();
        }
        finally
        {
            (Redirected.Value, Keys.Value) = (before, keysBefore);
            LeaveConsole();
        }
    }

    /// <summary>What the recorded code writes with Console.WriteLine is recorded too, until <see cref="LeaveConsole"/>.</summary>
    private static void CatchConsole()
    {
        lock (WriterGate)
        {
            if (_recordings++ > 0) return;
            _consoleWriter = Console.Out;
            ConsoleWriters.Put(error: false, new RecordedWriter(_consoleWriter));
        }
    }

    private static void LeaveConsole()
    {
        lock (WriterGate)
        {
            if (--_recordings == 0) Console.SetOut(_consoleWriter!);
        }
    }

    /// <summary>
    /// The writer of the console while something is recorded. Only the code that runs in the recording is recorded; other threads
    /// still write to the console.
    /// </summary>
    private sealed class RecordedWriter(TextWriter console) : TextWriter
    {
        public override Encoding Encoding => console.Encoding;

        public override void Write(char value) => Write(value.ToString());

        public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));

        public override void Write(string? value)
        {
            if (Recorded(Redirected.Value) is { } output) output.WriteText(value ?? string.Empty);
            else console.Write(value);
        }

        /// <summary>The place in memory that this code writes to. A guide draws its line only for this library, as on a real console.</summary>
        private static UiOutput? Recorded(UiOutput? output) => output switch
        {
            MemoryOutput or UiScreen.Output { Below: MemoryOutput } => output,
            GuideOutput guide => Recorded(guide.Below),
            _ => null,
        };

        public override void WriteLine(string? value) => Write(value + NewLine);

        public override void Flush() => console.Flush();
    }
}
