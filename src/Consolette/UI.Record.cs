using System.Text;
using Consolette.Rendering;

namespace Consolette;

// The output of a whole program: as a picture for a document, and for tests.
public static partial class UI
{
    private static readonly AsyncLocal<UiKeys?> Keys = new();

    /// <summary>The keys of <see cref="Test"/> while a program runs in it.</summary>
    internal static UiKeys? TestKeys => Keys.Value;

    /// <summary>
    /// What stands for the two streams of the program while it is recorded or tested, and the output of a command whose data is wanted as JSON.
    /// </summary>
    private readonly record struct Places(UiOutput? Out, UiOutput? Error, DataOutput? Data = null);

    private static readonly AsyncLocal<Places> Streams = new();

    /// <summary>
    /// A test runs a command line, see <see cref="UiCommandBase.Test(string)"/>, and it has no keys. So there is nobody to ask, also when
    /// somebody started the test in a terminal.
    /// </summary>
    internal static bool IsTestWithoutKeys => Keys.Value is null && Streams.Value.Error is UiRecorder;

    private static readonly Lock WriterGate = new();
    private static TextWriter? _consoleWriter, _errorWriter, _guard;
    private static int _recordings;

    /// <summary>
    /// Runs <paramref name="work"/> and returns a picture of everything it wrote, also with <c>Console.WriteLine</c> and on the error
    /// stream. Nothing is shown. <c>UI.Record(() => Report()).Save("report.svg")</c>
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
    /// <c>UI.Test(() => Program.Run(), keys => keys.Type("Ann").Enter()).Contains("Hello Ann")</c>. As in every terminal the error
    /// stream is a part of it.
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
        (UiOutput? before, Visit? visit) = (Redirected.Value, Visit.Now);
        Turn(output);
        try
        {
            work();
        }
        finally
        {
            (Redirected.Value, Visit.Now) = (before, visit);
        }
    }

    /// <summary>From now on this code writes there. When somebody sits there, it runs for that person and has their settings.</summary>
    private static void Turn(UiOutput? output)
    {
        output = Reached(output);
        if (RemoteTerminal.IsUsed && output is not null && RemoteTerminal.Of(output) is { } remote && Visitor.Now != remote.Person)
        {
            Visit.Now = new Visit(remote.Person);
            if (output == remote) output = null; // so that the program can set another one
        }

        Redirected.Value = output;
    }

    /// <summary>The console and its error stream are somewhere else while a program is recorded. Every other place is itself.</summary>
    private static UiOutput? Reached(UiOutput? output) =>
        ReferenceEquals(output, UiOutput.Error) ? Streams.Value.Error ?? output
        : ReferenceEquals(output, UiOutput.Console) ? Streams.Value.Data ?? Streams.Value.Out ?? output : output;

    /// <summary>What stands for a stream of the console in a program that runs for somebody at the other end of a connection.</summary>
    internal static UiOutput? Theirs(bool error) => Streams.Value is { Out: RemoteTerminal } streams ? error ? streams.Error : streams.Out : null;

    /// <summary>Where a command says what goes wrong. The error stream of the server is no place for somebody at the other end of a connection.</summary>
    internal static UiOutput ErrorStream => Streams.Value.Error is null && RemoteTerminal.Now is { } remote ? remote : UiOutput.Error;

    private static void RunIn(MemoryOutput output, UiKeys? keys, Action work) => RunIn(output, output, keys, work);

    /// <summary>Runs a program with other places for its two streams.</summary>
    internal static void RunIn(UiOutput output, UiOutput errors, UiKeys? keys, Action work)
    {
        (UiOutput? before, UiKeys? keysBefore, var streamsBefore, Visit? visit) = (Redirected.Value, Keys.Value, Streams.Value, Visit.Now);
        CatchConsole();
        (Keys.Value, Streams.Value) = (keys ?? keysBefore, new Places(output, errors));
        Turn(output);
        try
        {
            work();
        }
        finally
        {
            (Redirected.Value, Keys.Value, Streams.Value, Visit.Now) = (before, keysBefore, streamsBefore, visit);
            LeaveConsole();
        }
    }

    /// <summary>What the recorded code writes with Console.WriteLine is recorded too, until <see cref="LeaveConsole"/>.</summary>
    private static void CatchConsole()
    {
        lock (WriterGate)
        {
            if (_recordings++ > 0) return;
            (_consoleWriter, _errorWriter) = (Console.Out, Console.Error);
            RecordedWriter.Put(_consoleWriter, error: false);
            RecordedWriter.Put(_errorWriter, error: true);
        }
    }

    private static void LeaveConsole()
    {
        lock (WriterGate)
        {
            if (--_recordings > 0) return;
            Console.SetOut(_consoleWriter!);
            Console.SetError(_errorWriter!);
        }
    }

    /// <summary>
    /// The end of a server. Threads of the people who were there can go on until the process ends, and what they write is not for its console. So our
    /// writer stays there, once. Everybody else writes through it to the console.
    /// </summary>
    private static void GuardConsole()
    {
        lock (WriterGate)
        {
            if (_recordings == 1 && !ReferenceEquals(_consoleWriter, _guard)) (_guard, _recordings) = (Console.Out, 0);
            else LeaveConsole();
        }
    }

    /// <summary>
    /// The writer of the console while something is recorded. Only the code that runs in the recording is recorded; other threads
    /// still write to the console.
    /// </summary>
    private sealed class RecordedWriter(TextWriter console, bool error) : TextWriter
    {
        private volatile TextWriter _seen = Null; // this one as the console sees it, with a lock around it

        public static void Put(TextWriter console, bool error)
        {
            var writer = new RecordedWriter(console, error);
            writer._seen = ConsoleWriters.Put(error, writer);
        }

        public override Encoding Encoding => console.Encoding;

        public override void Write(char value) => Write(value.ToString());

        public override void Write(char[] buffer, int index, int count) => Write(new string(buffer, index, count));

        public override void Write(string? value)
        {
            if (Recorded(Redirected.Value) is not { } output) console.Write(value);
            else if (RemoteTerminal.Of(output) is { } remote) remote.WriteOfConsole(output, value ?? string.Empty, _seen);
            else output.WriteText(value ?? string.Empty);
        }

        /// <summary>
        /// The place in memory that this code writes to, or the terminal of somebody at the other end of a connection. A guide draws its line only
        /// for this library, as on a real console.
        /// </summary>
        private UiOutput? Recorded(UiOutput? output) => output switch
        {
            MemoryOutput or UiScreen.Output { Below: MemoryOutput } => output,
            GuideOutput guide => Recorded(guide.Below),
            DataOutput data => Recorded(data.Result),
            _ when Theirs(error) is { } theirs => output is UiScreen.Output && RemoteTerminal.Of(output) == theirs ? output : theirs,
            _ when Streams.Value is { Out: { } normal, Error: { } errors } && (ReferenceEquals(output, normal) || ReferenceEquals(output, errors)) => error ? errors : normal,
            _ => null,
        };

        public override void WriteLine(string? value) => Write(value + NewLine);

        public override void Flush() => console.Flush();
    }
}
