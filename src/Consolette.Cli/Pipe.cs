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
