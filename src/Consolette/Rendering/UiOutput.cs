using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The place where the library writes to. Normally that is the console. <c>UI.Output = UiOutput.Error</c> writes to the
/// error stream instead, and <see cref="Record"/> collects everything as text, for files and tests.
/// </summary>
public abstract class UiOutput
{
    private protected UiOutput()
    {
    }

    /// <summary>The normal output of the program. A pipe or a file gets plain text.</summary>
    public static UiOutput Console { get; } = new ConsoleOutput(error: false);

    /// <summary>The error stream: for messages and questions of a program whose result goes into a pipe.</summary>
    public static UiOutput Error { get; } = new ConsoleOutput(error: true);

    /// <summary>Collects the output instead of showing it.</summary>
    public static UiRecorder Record(int width = 80, ColorMode colors = ColorMode.None) => new(width, colors);

    /// <summary>
    /// Writes into a writer of your own, for example the text of a mail or a file: <c>UI.WriteTo(UiOutput.To(writer), () => UI.Table(orders))</c>.
    /// It is like a pipe: nothing moves, and there are colors only when you ask for them.
    /// </summary>
    public static UiOutput To(TextWriter writer, int width = 80, ColorMode colors = ColorMode.None)
    {
        ArgumentNullException.ThrowIfNull(writer);
        return new WriterOutput(writer, width, colors);
    }

    /// <summary>Writes UTF-8 into a stream, for example a file. The stream stays open.</summary>
    public static UiOutput To(Stream stream, int width = 80, ColorMode colors = ColorMode.None)
    {
        ArgumentNullException.ThrowIfNull(stream);
        return new WriterOutput(stream, width, colors);
    }

    /// <summary>
    /// A terminal at the other end of a connection, for example of ssh or a web page: <c>UI.WriteTo(UiOutput.Terminal(stream, stream), Program)</c>.
    /// Everything works there, also questions, what moves and a full screen, and several connections at once do not mix. The connection itself
    /// is your part: the bytes of the keys come as the terminal sends them.
    /// </summary>
    /// <param name="output">Gets the text and the codes.</param>
    /// <param name="keys">Has the bytes of the keys. It can be the same stream.</param>
    /// <param name="size">The size of the window at this moment. Without it the window has 80 columns and 24 rows.</param>
    /// <param name="colors">The colors that the terminal can show.</param>
    public static UiOutput Terminal(Stream output, Stream keys, Func<(int Width, int Height)>? size = null, ColorMode colors = ColorMode.TrueColor)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(keys);
        return new RemoteTerminal(output, keys, size, colors);
    }

    /// <summary>True for a terminal, where pictures can be drawn again at the same place.</summary>
    public abstract bool IsInteractive { get; }

    /// <summary>The colors that the output can show.</summary>
    public abstract ColorMode Colors { get; }

    /// <summary>The size of the window. A pipe has 80 columns, or what the variable COLUMNS says.</summary>
    public abstract (int Width, int Height) Size { get; }

    /// <summary>The columns of the window.</summary>
    public int Width => Math.Max(1, Size.Width);

    /// <summary>The same output with other colors, for example <see cref="ColorMode.TrueColor"/> for a pipe.</summary>
    public UiOutput WithColors(ColorMode colors) => new RecoloredOutput(this, colors);

    /// <summary>The clock for moving pictures and for the times in a log.</summary>
    public virtual TimeProvider Clock => TimeProvider.System;

    /// <summary>True for a terminal that understands codes. The shell window of some editors shows them as text.</summary>
    internal virtual bool TakesCodes => IsInteractive;

    /// <summary>The place that draws moving pictures. Null: nothing moves here, for example in a pipe.</summary>
    internal virtual LiveStage? Stage => null;

    /// <summary>The columns at the left side that belong to a <see cref="Guide"/>. They are not a part of <see cref="Size"/>.</summary>
    internal virtual int Inset => 0;

    /// <summary>True for a terminal, which has a cursor of its own. A recording needs the cursor in the picture.</summary>
    internal virtual bool HasCursor => IsInteractive;

    /// <summary>Puts the line of a guide before the rows of a moving picture.</summary>
    internal virtual List<Row> Dress(List<Row> rows) => rows;

    /// <summary>True when a printed picture can have real pixels here: in a terminal, and when nothing moves below it.</summary>
    internal virtual bool ShowsPixels => false;

    /// <summary>Writes past the moving pictures. Only they do this.</summary>
    internal virtual void WriteRaw(ReadOnlySpan<byte> bytes) => WriteBytes(bytes);

    internal abstract void WriteText(string text);

    internal abstract void WriteBytes(ReadOnlySpan<byte> bytes);

    /// <summary>Writes control codes. Only a terminal that understands them gets them.</summary>
    internal void WriteCodes(string codes)
    {
        if (!TakesCodes || codes.Length == 0) return;
        try
        {
            WriteBytes(Encoding.UTF8.GetBytes(codes));
        }
        catch (IOException)
        {
            // The terminal was closed. It needs no codes any more.
        }
    }

    internal void WriteLine(string text = "") => WriteText(text + Environment.NewLine);

    /// <summary>
    /// Writes a component or a text at the current position. Returns the number of rows. <paramref name="wide"/>: takes
    /// all columns it needs, for the lines of a log in a file.
    /// </summary>
    internal virtual int Print(UiComponent component, bool wide = false)
    {
        if (component is StyledLine line && !IsInteractive && Colors == ColorMode.None)
        {
            WriteLine(line.PlainText); // a log file has no width, so a sentence stays in one row
            return 1;
        }

        ScreenBuffer frame = PictureSheet.Draw(this, () => PlainText.Draw(Colors == ColorMode.None, () => component.Draw(wide && !IsInteractive ? int.MaxValue : Width)), out byte[]? pixels);
        if (frame.Height > 0) WriteFrame(frame, after: pixels);
        return frame.Height;
    }

    /// <summary>
    /// Goes to a new line when the program wrote something without a line end before, and nowhere when the line is empty. Nobody knows
    /// where the cursor is, but blanks for a whole row reach the next one only when it is not in the first column.
    /// </summary>
    internal static string FreshLine(int width) => new string(' ', width) + "\r\e[K";

    /// <summary>
    /// Writes a picture at the current position and ends on a new line below it. <paramref name="before"/> are codes
    /// that erase the picture before it; they are sent in the same write, because two writes flicker.
    /// <paramref name="after"/> are the codes of pictures with real pixels.
    /// </summary>
    internal virtual void WriteFrame(ScreenBuffer frame, string before = "", byte[]? after = null)
    {
        if (!TakesCodes)
        {
            // One write for all rows, so nothing of another thread comes between them.
            WriteLine(ScreenText.Ansi(frame, Colors).Replace("\n", Environment.NewLine));
            return;
        }

        var diff = new FrameDiff();
        diff.SetEndWithNewline(true);
        diff.Compute(ScreenBuffer.Create(frame.Width, frame.Height), frame, Colors);
        // One row can go on in the line of the program. A program that reads the screen aloud gets no blanks.
        if (before.Length == 0 && frame.Height > 1 && !UI.Plain) before = FreshLine(Size.Width);
        if (diff.Bytes.Length == 0) before += string.Concat(Enumerable.Repeat("\r\n", frame.Height)); // only blank rows
        byte[] codes = Encoding.UTF8.GetBytes(before);
        var all = new byte[codes.Length + diff.Bytes.Length + (after?.Length ?? 0)];
        codes.CopyTo(all, 0);
        diff.Bytes.CopyTo(all.AsSpan(codes.Length));
        after?.CopyTo(all, codes.Length + diff.Bytes.Length);
        WriteBytes(all);
    }

    private sealed class ConsoleOutput(bool error) : UiOutput
    {
        private static readonly LiveStage Moving = new(drawsByItself: true); // both streams are the same window
        private Stream? _stream;

        internal override bool TakesCodes => IsInteractive && !PromptTerminal.IsDumb();

        internal override LiveStage? Stage => IsInteractive && TerminalDetection.CanMove ? Moving : null;

        internal override bool ShowsPixels => Stage is { KeepsText: false } && !TerminalSession.IsActive;

        // A program that catches its text with Console.SetOut gets it as plain lines, like a pipe.
        public override bool IsInteractive => !(error ? System.Console.IsErrorRedirected : System.Console.IsOutputRedirected) && !ConsoleWriters.IsCaught(error);

        public override ColorMode Colors => TerminalDetection.DetectColorMode(IsInteractive);

        public override (int Width, int Height) Size => TerminalDetection.GetSize();

        // Text goes through the writers of the console, so a program that replaced them with SetOut gets it too.
        internal override void WriteText(string text)
        {
            ConsoleCharset.Prepare(error);
            TextWriter writer = error ? System.Console.Error : System.Console.Out;
            writer.Write(ConsoleCharset.Fit(text, writer.Encoding));
        }

        internal override void WriteBytes(ReadOnlySpan<byte> bytes)
        {
            if (IsInteractive && Moving.Take(this, bytes)) return;
            WriteRaw(bytes);
        }

        internal override void WriteRaw(ReadOnlySpan<byte> bytes)
        {
            ConsoleCharset.Prepare(error);
            (error ? System.Console.Error : System.Console.Out).Flush(); // what the program wrote before comes first
            _stream ??= error ? System.Console.OpenStandardError() : System.Console.OpenStandardOutput();
            Encoding encoding = System.Console.OutputEncoding;
            if (ConsoleCharset.HasSigns(encoding)) _stream.Write(bytes);
            else _stream.Write(encoding.GetBytes(AsciiGlyphs.Map(Encoding.UTF8.GetString(bytes))));
            _stream.Flush();
        }
    }
}

/// <summary>Output that is kept in memory: <c>var log = UiOutput.Record(); … log.Text</c>.</summary>
public sealed class UiRecorder : UiOutput
{
    private readonly StringBuilder _text = new();
    private readonly int _width;

    internal UiRecorder(int width, ColorMode colors)
    {
        _width = Math.Max(1, width);
        Colors = colors;
    }

    /// <summary>Everything that was written so far.</summary>
    public string Text
    {
        get
        {
            lock (_text) return _text.ToString().Replace("\r\n", "\n");
        }
    }

    /// <inheritdoc/>
    public override bool IsInteractive => false;

    /// <inheritdoc/>
    public override ColorMode Colors { get; }

    /// <inheritdoc/>
    public override (int Width, int Height) Size => (_width, 24);

    internal override void WriteText(string text)
    {
        lock (_text) _text.Append(text);
    }

    internal override void WriteBytes(ReadOnlySpan<byte> bytes) => WriteText(Encoding.UTF8.GetString(bytes));

    /// <summary>The recorded text.</summary>
    public override string ToString() => Text;
}
