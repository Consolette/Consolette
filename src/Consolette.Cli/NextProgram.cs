using System.IO.Pipes;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Consolette.Cli;

/// <summary>
/// The program behind this one in a pipe: <c>cui progress … | head</c>. The normal stream of the console does not say when
/// that program has ended, so a command that passes lines on would never stop.
/// </summary>
internal sealed class NextProgram
{
    /// <summary>The exit code of every shell for a program that ended because nobody read its output any more.</summary>
    public const int EndedCode = 141;

    // Never disposed: it keeps no text back, and a pipe of Windows would then wait until everything is read.
    private readonly Stream _output = (OperatingSystem.IsWindows() ? WindowsPipe() : null) ?? Console.OpenStandardOutput();

    private NextProgram()
    {
    }

    /// <summary>What gets the output in a pipe, in <c>x=$(cui …)</c> or in a file. Null when a person sees it.</summary>
    public static NextProgram? Find() => Console.IsOutputRedirected && !UI.Output.IsInteractive ? new NextProgram() : null;

    /// <summary>True when it reads no more.</summary>
    public bool HasEnded { get; private set; }

    /// <summary>Passes one line on. False when nobody reads it.</summary>
    public bool Write(string line) => Write(Encoding.UTF8.GetBytes(line + Environment.NewLine));

    /// <summary>Passes everything on, until one of the two sides ends.</summary>
    public async Task CopyAsync(Stream from)
    {
        var part = new byte[16 * 1024];
        while (await from.ReadAsync(part).ConfigureAwait(false) is > 0 and int length && Write(part.AsSpan(0, length)))
        {
        }
    }

    /// <summary>Passes bytes on. False when nobody reads them.</summary>
    public bool Write(ReadOnlySpan<byte> text)
    {
        try
        {
            _output.Write(text);
            HasEnded = !OperatingSystem.IsWindows() && IsClosed();
        }
        catch (IOException) when (_output is PipeStream { IsConnected: false })
        {
            HasEnded = true;
        }

        return !HasEnded;
    }

    // Asks the system about the standard output. A file and a device are never closed.
    private static bool IsClosed()
    {
        const short closed = 0x8 | 0x10; // POLLERR of Linux, POLLHUP of macOS, which only answers when it is asked
        var output = new Polled { File = 1, Wanted = closed };
        return Poll(ref output, 1, 0) > 0 && (output.Happened & closed) != 0;
    }

    // Null for a file: the stream of the console is right for it.
    private static AnonymousPipeClientStream? WindowsPipe()
    {
        try
        {
            return new AnonymousPipeClientStream(PipeDirection.Out, new SafePipeHandle(GetStdHandle(-11), ownsHandle: false));
        }
        catch (Exception e) when (e is IOException or ArgumentException)
        {
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Polled
    {
        public int File;
        public short Wanted, Happened;
    }

    [DllImport("libc", EntryPoint = "poll")]
    private static extern int Poll(ref Polled files, nuint count, int milliseconds);

    [DllImport("kernel32.dll")]
    private static extern nint GetStdHandle(int which);
}
