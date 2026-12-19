using System.Text;

namespace Consolette.Rendering;

/// <summary>
/// Knows who stands behind <see cref="Console.Out"/> and <see cref="Console.Error"/>: the terminal, this library, or a writer
/// of the program, which wants to catch the text with <see cref="Console.SetOut"/>. .NET does not say it.
/// </summary>
internal static class ConsoleWriters
{
    private static readonly Lock Gate = new();
    private static readonly TextWriter?[] Known = new TextWriter?[2], Foreign = new TextWriter?[2];
    private static Encoding? _encoding; // the one of the console, as it was at the first look

    /// <summary>True when the program has put a writer of its own in the place of the console.</summary>
    public static bool IsCaught(bool error)
    {
        int which = error ? 1 : 0;
        TextWriter now = error ? Console.Error : Console.Out;
        if (ReferenceEquals(now, Volatile.Read(ref Known[which]))) return false;
        if (ReferenceEquals(now, Volatile.Read(ref Foreign[which]))) return true;
        lock (Gate)
        {
            bool caught = !IsOfConsole(now) && StaysAfterReset(error);
            (caught ? Foreign : Known)[which] = error ? Console.Error : Console.Out;
            return caught;
        }
    }

    // The writers of the console have the encoding of the console, the very same object, or a copy without the bytes at its start.
    private static bool IsOfConsole(TextWriter writer)
    {
        Encoding now = Console.OutputEncoding, own = writer.Encoding;
        _encoding ??= now;
        return ReferenceEquals(own, now) || ReferenceEquals(own, _encoding) || own.GetType().Name == "ConsoleEncoding";
    }

    // To be sure: a new encoding makes the console forget the writers it made by itself. One of the program stays.
    private static bool StaysAfterReset(bool error)
    {
        TextWriter before = error ? Console.Error : Console.Out;
        try
        {
            Console.OutputEncoding = Console.OutputEncoding;
        }
        catch (IOException)
        {
            return false; // there is no console
        }

        return ReferenceEquals(before, error ? Console.Error : Console.Out);
    }

    /// <summary>Puts a writer of this library in the place of the console and returns it as the console sees it, with a lock around it.</summary>
    public static TextWriter Put(bool error, TextWriter writer)
    {
        lock (Gate)
        {
            if (error) Console.SetError(writer);
            else Console.SetOut(writer);
            return Known[error ? 1 : 0] = error ? Console.Error : Console.Out;
        }
    }
}
