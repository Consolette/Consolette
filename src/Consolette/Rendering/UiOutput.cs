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
    /// Everything works there, also questions, what moves and a full screen. Several connections at once do not mix: what the program sets there, such
    /// as <see cref="UI.Theme"/>, is for this terminal alone. The connection itself is your part: the bytes of the keys come as the terminal sends them.
    /// </summary>
    /// <param name="output">Gets the text and the codes.</param>
    /// <param name="keys">Has the bytes of the keys. It can be the same stream.</param>
    /// <param name="size">The size of the window at this moment. Without it the window has 80 columns and 24 rows.</param>
    /// <param name="colors">The colors that the terminal can show.</param>
    public static UiOutput Terminal(Stream output, Stream keys, Func<(int Width, int Height)>? size = null, ColorMode colors = ColorMode.TrueColor)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(keys);
        return new RemoteTerminal(output, new StreamKeys(keys), size, colors);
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

    /// <summary>
    /// What was copied or cut last in a text field of the program, or null. It belongs to the person at this terminal, so nobody at another connection
    /// gets it.
    /// </summary>
    internal virtual string? Copied { get; set; }

    /// <summary>The same for the console of the program, whichever way leads to it.</summary>
    private protected static string? CopiedHere { get; set; }

    /// <summary>False for a console whose character set does not know all characters.</summary>
    internal virtual bool HasSigns => true;

    /// <summary>True for a terminal that understands codes. The shell window of some editors shows them as text.</summary>
    internal virtual bool TakesCodes => IsInteractive;

    /// <summary>The place that draws moving pictures. Null: nothing moves here, for example in a pipe.</summary>
    internal LiveStage? Stage => OwnStage?.Here;

    /// <summary>True when the text goes to the console of the program, whatever lies between.</summary>
    internal virtual bool IsConsole => false;

    /// <summary>The output for the code that asks: below a window when it has given the terminal to another program.</summary>
    internal virtual UiOutput Here => this;

    /// <summary>The place where a person can be asked. With <c>--json</c> another program can read the result.</summary>
    internal virtual UiOutput ForPeople => this;

    /// <summary>True when the component goes to another program as data and not to a person as a picture.</summary>
    internal virtual bool TakesData(UiComponent component) => false;

    /// <summary>The one for everybody who has not lent the terminal, see <see cref="LiveStage.Here"/>.</summary>
    internal virtual LiveStage? OwnStage => null;

    /// <summary>Tells the terminal what the program does. Null: it does not want to know it.</summary>
    internal virtual StateTeller? Teller => OwnStage?.Teller;

    /// <summary>The title of the window. Null: it has none, for example in a pipe.</summary>
    internal virtual WindowTitle? Title => null;

    /// <summary>The columns at the left side that belong to a <see cref="Guide"/>. They are not a part of <see cref="Size"/>.</summary>
    internal virtual int Inset => 0;

    /// <summary>True for a terminal, which has a cursor of its own. A recording needs the cursor in the picture.</summary>
    internal virtual bool HasCursor => IsInteractive;

    /// <summary>Puts the line of a guide before the rows of a moving picture.</summary>
    internal virtual List<Row> Dress(List<Row> rows) => rows;

    /// <summary>True when a printed picture can have real pixels here: in a terminal, and when nothing moves below it.</summary>
    internal virtual bool ShowsPixels => false;

    /// <summary>The same for a picture in a window.</summary>
    internal virtual bool HasPixels => false;

    /// <summary>False for a terminal that is known to ignore a text for the clipboard. Nobody knows that of the other end of a connection.</summary>
    internal virtual bool CanCopy => true;

    /// <summary>Writes past the moving pictures. Only they do this.</summary>
    internal virtual void WriteRaw(ReadOnlySpan<byte> bytes) => WriteBytes(bytes);

    /// <summary>
    /// Writes a code that changes nothing on the screen, for example a text for the clipboard. It waits for no picture, and no picture is drawn again
    /// because of it.
    /// </summary>
    internal virtual void WriteUnseen(ReadOnlySpan<byte> code) => WriteRaw(code);

    internal abstract void WriteText(string text);

    internal abstract void WriteBytes(ReadOnlySpan<byte> bytes);

    /// <summary>
    /// Writes control codes. Only a terminal that understands them gets them. <paramref name="unseen"/>: they change nothing on the screen, see
    /// <see cref="WriteUnseen"/>.
    /// </summary>
    internal void WriteCodes(string codes, bool unseen = false)
    {
        if (!TakesCodes || codes.Length == 0) return;
        byte[] bytes = Encoding.UTF8.GetBytes(codes);
        try
        {
            if (unseen) WriteUnseen(bytes);
            else WriteBytes(bytes);
        }
        catch (IOException)
        {
            // The terminal was closed. It needs no codes any more.
        }
    }

    /// <summary>
    /// Writes a text and stays in the line. It goes through the writers of the console, so below a moving picture it waits for the end of
    /// the line like the text of <c>Console.Write</c>.
    /// </summary>
    internal void Write(StyledLine text)
    {
        UiTheme theme = ThemeManager.Current;
        WriteText((Colors == ColorMode.None ? ScreenText.Visible(text.PlainText) : ScreenText.Ansi(text.Row(theme, theme.TextStyle), Colors)).ReplaceLineEndings());
    }

    internal void WriteLine(string text = "") => WriteText(text + Environment.NewLine);

    /// <summary>
    /// Writes a component or a text at the current position. Returns the number of rows. <paramref name="wide"/>: takes
    /// all columns it needs, for the lines of a log in a file.
    /// </summary>
    internal virtual int Print(UiComponent component, bool wide = false)
    {
        if (component.AsText is { } line && !IsInteractive && Colors == ColorMode.None)
        {
            WriteLine(ScreenText.Visible(line.PlainText).ReplaceLineEndings()); // a log file has no width, so a sentence stays in one row
            return 1;
        }

        if (!IsInteractive && this is not MemoryOutput && PlainText.Draw(Colors, component.LinesForFile) is { } lines)
        {
            WriteLine(string.Join(Environment.NewLine, lines.ConvertAll(LineOf)));
            return lines.Count;
        }

        ScreenBuffer frame = PictureSheet.Draw(this, () => PlainText.Draw(Colors, () => component.Draw(wide && !IsInteractive ? int.MaxValue : Width)), out byte[]? pixels);
        if (frame.Height > 0) WriteFrame(frame, after: pixels);
        return frame.Height;
    }

    /// <summary>One row as text, with color codes when this output shows them.</summary>
    internal string LineOf(Row row) =>
        Colors == ColorMode.None ? ScreenText.Visible(string.Concat(row.ConvertAll(part => part.Text))).TrimEnd() : ScreenText.Ansi(row, Colors);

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
        if (!TakesCodes || (UI.Plain && before.Length == 0 && after is null))
        {
            // One write for all rows, so nothing of another thread comes between them. In the plain look without codes that move the cursor: who
            // reads the bytes and not the screen would find no gap between two columns.
            WriteLine(ScreenText.Ansi(frame, Colors).Replace("\n", Environment.NewLine));
            return;
        }

        var diff = new FrameDiff();
        diff.SetEndWithNewline(true);
        diff.Compute(ScreenBuffer.Create(frame.Width, frame.Height), frame, Colors);
        // One row can go on in the line of the program. A program that reads the screen aloud gets no blanks.
        if (before.Length == 0 && frame.Height > 1 && !UI.Plain) before = FreshLine(Size.Width);
        if (diff.Bytes.Length == 0) before += new StringBuilder().Insert(0, "\r\n", frame.Height); // only blank rows
        byte[] codes = Encoding.UTF8.GetBytes(before);
        var all = new byte[codes.Length + diff.Bytes.Length + (after?.Length ?? 0)];
        codes.CopyTo(all, 0);
        diff.Bytes.CopyTo(all.AsSpan(codes.Length));
        after?.CopyTo(all, codes.Length + diff.Bytes.Length);
        WriteBytes(all);
    }

    private sealed class ConsoleOutput(bool error) : UiOutput
    {
        private static LiveStage? _moving; // both streams are the same window
        private Stream? _stream;

        /// <summary>In a program that runs for somebody at the other end of a connection their terminal is the console.</summary>
        private UiOutput? Theirs => RemoteTerminal.IsUsed ? UI.Theirs(error) : null;

        internal override bool IsConsole => Theirs is null;

        internal override bool TakesCodes => Theirs?.TakesCodes ?? (IsInteractive && !PromptTerminal.IsDumb());

        internal override string? Copied
        {
            get => Theirs is { } theirs ? theirs.Copied : CopiedHere;
            set
            {
                if (Theirs is { } theirs) theirs.Copied = value;
                else CopiedHere = value;
            }
        }

        internal override bool CanCopy => Theirs?.CanCopy ?? TerminalDetection.CanCopy();

        internal override WindowTitle? Title => Theirs is { } theirs ? theirs.Title : IsInteractive && TerminalDetection.HasTitle() ? WindowTitle.OfConsole : null;

        internal override bool HasSigns => Theirs?.HasSigns ?? ConsoleCharset.HasSigns(System.Console.OutputEncoding);

        internal override LiveStage? OwnStage
        {
            get
            {
                if (Theirs is { } theirs) return theirs.OwnStage;
                if (IsInteractive && TerminalDetection.CanMove) return Moving();
                _ = Teller; // somebody can wait for the work also when nothing moves
                return null;
            }
        }

        internal override StateTeller? Teller => Theirs is { } theirs ? theirs.Teller : IsInteractive ? StateTeller.OfConsole : null;

        internal override bool ShowsPixels => HasPixels && Volatile.Read(ref _moving)?.Here is not { KeepsText: true } && !TerminalSession.IsActive;

        internal override bool HasPixels => Theirs is null && IsInteractive && TerminalDetection.CanMove;

        // A program that catches its text with Console.SetOut gets it as plain lines, like a pipe.
        public override bool IsInteractive => Theirs?.IsInteractive ?? !(error ? System.Console.IsErrorRedirected : System.Console.IsOutputRedirected) && !ConsoleWriters.IsCaught(error);

        public override ColorMode Colors => Theirs?.Colors ?? TerminalDetection.DetectColorMode(IsInteractive);

        public override (int Width, int Height) Size => Theirs?.Size ?? TerminalDetection.GetSize();

        // Text goes through the writers of the console, so a program that replaced them with SetOut gets it too.
        internal override void WriteText(string text)
        {
            if (Theirs is { } theirs)
            {
                theirs.WriteText(text);
                return;
            }

            ConsoleCharset.Prepare(error);
            TextWriter writer = error ? System.Console.Error : System.Console.Out;
            writer.Write(ConsoleCharset.Fit(text, writer.Encoding));
        }

        internal override void WriteBytes(ReadOnlySpan<byte> bytes)
        {
            if (Theirs is { } theirs) theirs.WriteBytes(bytes);
            else if (!IsInteractive || Volatile.Read(ref _moving)?.Take(this, bytes) != true) WriteRaw(bytes);
        }

        /// <summary>It is made for the first thing that moves, so a program without one has nothing of it in its memory.</summary>
        private static LiveStage Moving()
        {
            if (Volatile.Read(ref _moving) is { } there) return there;
            var made = new LiveStage(drawsByItself: true);
            return Interlocked.CompareExchange(ref _moving, made, null) ?? made;
        }

        internal override void WriteRaw(ReadOnlySpan<byte> bytes)
        {
            if (Theirs is { } theirs)
            {
                theirs.WriteRaw(bytes);
                return;
            }

            ConsoleCharset.Prepare(error);
            (error ? System.Console.Error : System.Console.Out).Flush(); // what the program wrote before comes first
            _stream ??= error ? System.Console.OpenStandardError() : System.Console.OpenStandardOutput();
            Encoding encoding = System.Console.OutputEncoding;
            if (ConsoleCharset.HasSigns(encoding)) _stream.Write(bytes);
            else _stream.Write(encoding.GetBytes(ConsoleCharset.Fit(Encoding.UTF8.GetString(bytes), encoding)));
            _stream.Flush();
        }
    }
}
