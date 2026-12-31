using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Reads lines of somebody at the other end of a connection. For a console the system collects the letters of a line and shows them. There nobody
/// does it, so it happens here: Backspace takes the last letter back and Ctrl+U all of them, and Ctrl+D in an empty line is the end of the input.
/// </summary>
internal static class RemoteLine
{
    /// <summary>A line ends somewhere on every system, on most of them after 4,096 signs. What comes behind that is not shown and does not count.</summary>
    private const int Longest = 65_536;

    /// <summary>The next line, or null at the end of the input. The keys of a secret one do not appear, not even as stars.</summary>
    /// <param name="output">Shows what is typed.</param>
    /// <param name="keys">Has the keys of this person.</param>
    /// <param name="secret">Nobody may see the line.</param>
    /// <param name="name">The name of the question, for the exception.</param>
    /// <param name="cancellationToken">Ends the wait.</param>
    public static string? Read(UiOutput output, StreamKeys keys, bool secret, string name, CancellationToken cancellationToken)
    {
        if (!secret) return ReadLine(output, keys, secret, name, cancellationToken);
        RemoteTerminal? page = RemoteTerminal.Of(output);
        page?.TellPage("\e]777;secret;1\e\\"); // a page for a screen reader has a field for the line, and there it would be read aloud
        try
        {
            return ReadLine(output, keys, secret, name, cancellationToken);
        }
        finally
        {
            page?.TellPage("\e]777;secret;0\e\\");
        }
    }

    private static string? ReadLine(UiOutput output, StreamKeys keys, bool secret, string name, CancellationToken cancellationToken)
    {
        var line = new StringBuilder();
        int shown = 0; // so many characters of it stand there
        while (keys.TryReadKey(out ConsoleKeyInfo key, cancellationToken))
        {
            bool control = (key.Modifiers & ConsoleModifiers.Control) != 0;
            if (PromptLoop.IsCtrlC(key)) throw PromptLoop.Quietly(name);
            if (key.Key == ConsoleKey.Enter)
            {
                if (key.KeyChar == '\r') keys.DropLineFeed(); // some programs send both for one Enter
                Show();
                output.WriteLine();
                return line.ToString();
            }

            if (control && key.Key == ConsoleKey.D)
            {
                if (line.Length == 0) return null;
            }
            else if (control && key.Key == ConsoleKey.U) TakeBack(0);
            else if (key.Key == ConsoleKey.Backspace) TakeBack(LastSign());
            else if (!char.IsControl(key.KeyChar) && line.Length < Longest) line.Append(key.KeyChar);

            // A pasted text comes at once, so it is shown at once. An emoji arrives as two halves, and half of it is nothing.
            if (!keys.PeekKey() && !(line.Length > 0 && char.IsHighSurrogate(line[^1]))) Show();
        }

        cancellationToken.ThrowIfCancellationRequested();
        throw PromptLoop.Quietly(name); // the connection has ended

        void Show()
        {
            if (!secret && shown < line.Length) output.WriteText(line.ToString(shown, line.Length - shown));
            shown = line.Length;
        }

        // Where the last sign begins. A long line is not read from its start for every Backspace: a letter of Europe always begins a sign.
        int LastSign()
        {
            int from = line.Length, last = 0;
            while (from > 0 && line.Length - from < 64 && (from == line.Length || line[from] >= 0x300)) from--;
            string end = line.ToString(from, line.Length - from);
            for (int at = 0; at < end.Length; at += CharacterWidth.NextCluster(end.AsSpan(at), out _)) last = at;
            return from + last;
        }

        void TakeBack(int from)
        {
            Show();
            int width = secret ? 0 : CharacterWidth.Width(line.ToString(from, line.Length - from));
            shown = line.Length = from;
            if (width > 0) output.WriteText(new string('\b', width) + new string(' ', width) + new string('\b', width));
        }
    }
}
