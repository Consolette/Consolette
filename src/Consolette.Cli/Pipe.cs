using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Consolette.Cli;

/// <summary>What comes into cui from a pipe or a file: <c>git branch | cui select</c>.</summary>
internal static class Pipe
{
    private const int ReadAndWrite = 2;

    private static Stream? _moved;

    /// <summary>True when the input is no keyboard.</summary>
    public static bool IsThere => _moved is not null || Console.IsInputRedirected;

    public static Stream Open() => _moved ?? Console.OpenStandardInput();

    /// <summary>Reads text. The bytes come as soon as the other program writes them.</summary>
    public static StreamReader Read() => new(Open(), new UTF8Encoding(false));

    /// <summary>Every line when it comes.</summary>
    public static IEnumerable<string> Lines()
    {
        using StreamReader reader = Read();
        while (reader.ReadLine() is { } line) yield return line;
    }

    /// <summary>What has come since the last time: the bytes as they are, and the lines that are whole now. A fast program sends many lines at once.</summary>
    public static IEnumerable<(ReadOnlyMemory<byte> Bytes, IReadOnlyList<string> Lines)> Parts()
    {
        using Stream stream = Open();
        foreach (var part in Parts(stream)) yield return part;
    }

    internal static IEnumerable<(ReadOnlyMemory<byte> Bytes, IReadOnlyList<string> Lines)> Parts(Stream stream)
    {
        var encoding = new UTF8Encoding(false);
        Decoder decoder = encoding.GetDecoder(); // the bytes of one letter can come in two parts
        var bytes = new byte[32 * 1024];
        var letters = new char[encoding.GetMaxCharCount(bytes.Length)];
        var rest = new StringBuilder();
        var lines = new List<string>();
        bool afterReturn = false; // a "\n" that comes now belongs to the "\r" before
        while (stream.Read(bytes) is > 0 and int length)
        {
            lines.Clear();
            Cut(letters.AsSpan(0, decoder.GetChars(bytes, 0, length, letters, 0)), rest, lines, ref afterReturn);
            yield return (bytes.AsMemory(0, length), lines);
        }

        if (rest.Length > 0) yield return (default, [rest.ToString()]);
    }

    private static void Cut(ReadOnlySpan<char> text, StringBuilder rest, List<string> lines, ref bool afterReturn)
    {
        if (text.IsEmpty) return;
        if (afterReturn && text[0] == '\n') text = text[1..];
        afterReturn = text is [.., '\r'];
        while (text.IndexOfAny('\r', '\n') is >= 0 and int end)
        {
            lines.Add(rest.Append(text[..end]).ToString());
            rest.Clear();
            text = text[(text[end..] is ['\r', '\n', ..] ? end + 2 : end + 1)..];
        }

        rest.Append(text);
    }

    /// <summary>
    /// Puts the keyboard in the place of the pipe, and keeps the pipe under another number. A question with <c>--plain</c> and a
    /// pager that follows read keys from the normal input, and the data still comes. It has to run before the first use of the console.
    /// </summary>
    public static void MoveAside()
    {
        if (OperatingSystem.IsWindows() || IsTerminal(0) == 1) return;
        // macOS cannot say whether a key waits in "/dev/tty", so the terminal is opened by its own name: /dev/ttys001.
        string name = Marshal.PtrToStringUTF8(NameOf(2)) ?? Marshal.PtrToStringUTF8(NameOf(1)) ?? "/dev/tty";
        int keyboard = OpenFile(name, ReadAndWrite); // what is typed is also shown through it
        if (keyboard < 0) return; // nobody sits there
        int pipe = Copy(0);
        if (pipe >= 0 && CopyTo(keyboard, 0) == 0) _moved = new FileStream(new SafeFileHandle(pipe, ownsHandle: true), FileAccess.Read, bufferSize: 0);
        _ = Close(keyboard);
    }

    /// <summary>
    /// Makes one pipe for the output and the errors of the program that <paramref name="start"/> starts, and returns the end to read. .NET
    /// only knows two pipes, so for this moment the pipe stands in the place of the own streams, and the new program gets them.
    /// </summary>
    public static Stream ForBoth(Action start)
    {
        var pipe = new AnonymousPipeServerStream(PipeDirection.In);
        int end = (int)pipe.ClientSafePipeHandle.DangerousGetHandle(), output = Copy(1), errors = Copy(2);
        try
        {
            _ = CopyTo(end, 1);
            _ = CopyTo(end, 2);
            start();
        }
        finally
        {
            PutBack(output, 1);
            PutBack(errors, 2);
            pipe.DisposeLocalCopyOfClientHandle(); // else the end of the program would not be the end of the text
        }

        return pipe;

        static void PutBack(int copy, int number)
        {
            _ = copy < 0 ? Close(number) : CopyTo(copy, number); // it was closed before
            if (copy >= 0) _ = Close(copy);
        }
    }

    [DllImport("libc", EntryPoint = "isatty")]
    private static extern int IsTerminal(int file);

    [DllImport("libc", EntryPoint = "ttyname")]
    private static extern nint NameOf(int file);

    [DllImport("libc", EntryPoint = "open", CharSet = CharSet.Ansi, BestFitMapping = false, ThrowOnUnmappableChar = true)]
    private static extern int OpenFile(string path, int how);

    [DllImport("libc", EntryPoint = "dup")]
    private static extern int Copy(int file);

    [DllImport("libc", EntryPoint = "dup2")]
    private static extern int CopyTo(int file, int number);

    [DllImport("libc", EntryPoint = "close")]
    private static extern int Close(int file);
}
