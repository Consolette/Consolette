using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// .NET gives a key code that it does not know letter by letter: Esc, "[", "5", "7" and so on. The Esc would cancel the question,
/// and the letters would stand in the text. This reads such a code to its end and gives it to <see cref="KeyDecoder"/>.
/// </summary>
internal static class KeyCodes
{
    internal static readonly ConsoleKeyInfo Escape = new('\x1b', ConsoleKey.Escape, false, false, false);

    /// <summary>No code is longer. What comes then is text.</summary>
    private const int Longest = 40;

    /// <summary>
    /// The key that begins with <paramref name="first"/>: the same one, or the one that the whole code means. A code without a meaning is a
    /// key without a name and without a character, so nothing happens. What was read too much waits in <see cref="TypedAhead"/>.
    /// </summary>
    public static ConsoleKeyInfo Whole(ConsoleKeyInfo first, Func<bool> isWaiting, Func<ConsoleKeyInfo> read) => Whole(first, isWaiting, read, number: 1);

    /// <param name="number">The first Esc, the second one right behind it, and so on.</param>
    private static ConsoleKeyInfo Whole(ConsoleKeyInfo first, Func<bool> isWaiting, Func<ConsoleKeyInfo> read, int number)
    {
        if (TypedAhead.TellsMouse)
        {
            if (first is { KeyChar: '[', Modifiers: 0 }) return WithoutBeginning(first, "", isWaiting, read);
            if (first is { Key: ConsoleKey.F7, Modifiers: ConsoleModifiers.Shift | ConsoleModifiers.Control }) return WithoutBeginning(first, "<", isWaiting, read);
        }

        ConsoleKeyInfo? other = null, after = null; // what was read too much
        // Esc and "[" can also arrive as one key with Alt.
        bool both = Begins(first) && (first.Modifiers & ConsoleModifiers.Alt) != 0;
        if (!both && first.Key != ConsoleKey.Escape) return first;
        var code = new List<byte>(8) { 0x1b };
        if (both) code.Add((byte)first.KeyChar);
        // Who holds the key Esc sends one after the other and does not wait for the last one.
        if (!both && number > 2 ? !isWaiting() : !Follows(isWaiting, code)) return first;

        ConsoleKeyInfo next = first;
        if (!both)
        {
            next = read();
            if (!Begins(next) || next.Modifiers.HasFlag(ConsoleModifiers.Alt))
            {
                Behind(next);
                return first;
            }

            code.Add((byte)next.KeyChar);
        }

        ConsoleKeyInfo sign = next;
        bool isAnswer = sign.KeyChar is ']' or '_';
        while (other is null && !KeyDecoder.IsWhole(code) && (isAnswer || code.Count < Longest) && Follows(isWaiting, code))
        {
            next = read();
            bool isAlt = isAnswer && next.Modifiers.HasFlag(ConsoleModifiers.Alt);
            if (isAnswer && next.KeyChar != '\\' && (isAlt || code[^1] == 0x1b))
            {
                // The end of the answer got lost, and this Esc begins something else.
                other = next;
                if (code[^1] != 0x1b) break;
                code.RemoveAt(code.Count - 1);
                (other, after) = (Escape, next);
                break;
            }

            // The end of an answer: Esc and a backslash, maybe as one key with Alt, or BEL.
            if (isAlt) code.Add(0x1b);
            if (next.KeyChar is >= ' ' and <= '~' || (isAnswer && next.KeyChar is '\a' or '\x1b')) code.Add((byte)next.KeyChar);
            else other = next; // the code was cut off, and this is a key of its own
            if (!isAnswer || code.Count != 3 || KeyDecoder.BeginsAnswer(code)) continue;
            code.RemoveAt(2);
            other = next;
        }

        if (isAnswer && code.Count == 2)
        {
            // Typed by hand.
            if (other is { } typed) Behind(typed);
            if (!both) TypedAhead.PutBack([sign]);
            return first;
        }

        TypedAhead.Add([.. code]);
        ConsoleKeyInfo key = TypedAhead.TryTake(out ConsoleKeyInfo known) ? known : default;
        if (other is { } cut) Behind(cut);
        return key;

        // A code can begin right behind another key too, for example of the pointer that moves at the moment of an Esc.
        void Behind(ConsoleKeyInfo second)
        {
            if (number < 9) second = Whole(second, () => after is not null || isWaiting(), Next, number + 1);
            if (after is { } unread) TypedAhead.PutBack([unread]);
            if (second != default) TypedAhead.PutBack([second]);
        }

        ConsoleKeyInfo Next()
        {
            if (after is not { } early) return read();
            after = null;
            return early;
        }
    }

    /// <summary>
    /// .NET reads 1,024 bytes at once, and they can end in the middle of a message about the mouse. After "Esc [" it gives a plain "[", after "Esc [ &lt;"
    /// the key Ctrl+Shift+F7. The rest would stand in the text or press keys, so three numbers and M or m behind them belong to such a message.
    /// </summary>
    /// <param name="text">What <paramref name="first"/> stands for, without "Esc [".</param>
    private static ConsoleKeyInfo WithoutBeginning(ConsoleKeyInfo first, string text, Func<bool> isWaiting, Func<ConsoleKeyInfo> read)
    {
        List<byte> begun = [0x1b];
        var later = new List<ConsoleKeyInfo>();
        while (text.Length < Longest && Follows(isWaiting, begun))
        {
            ConsoleKeyInfo next = read();
            char c = next.KeyChar;
            if (c is 'M' or 'm' && text.Split(';').Length == 3 && char.IsAsciiDigit(text[^1]))
                return MouseReport.Read(text, c) is { } report ? report.ToKey() : default;

            // Another key can follow a "[" that somebody typed, and it can be a code too.
            later.Add(next.Key == ConsoleKey.Escape ? Whole(next, isWaiting, read) : next);
            if (text.Length == 0 ? c != '<' : !char.IsAsciiDigit(c) && c != ';') break;
            text += c;
        }

        if (later.Count > 0) TypedAhead.PutBack(later);
        return first;
    }

    /// <summary>This sign behind an Esc begins a code. The last two only begin what the terminal says about itself, see <see cref="TerminalQuestion.IsMissing"/>.</summary>
    private static bool Begins(ConsoleKeyInfo sign) => sign.KeyChar is '[' or 'O' || (sign.KeyChar is ']' or '_' && TerminalQuestion.IsMissing);

    private static bool Follows(Func<bool> isWaiting, List<byte> code)
    {
        int most = KeyDecoder.Patience(code, TypedAhead.TellsMouse || TerminalQuestion.IsExpected);
        for (int waited = 0; !isWaiting(); waited += 5)
        {
            if (waited >= most) return false;
            Thread.Sleep(5);
        }

        return true;
    }
}
