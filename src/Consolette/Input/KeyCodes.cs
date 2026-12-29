namespace Consolette;

/// <summary>
/// .NET gives a key code that it does not know letter by letter: Esc, "[", "5", "7" and so on. The Esc would cancel the question,
/// and the letters would stand in the text. This reads such a code to its end and gives it to <see cref="KeyDecoder"/>.
/// </summary>
internal static class KeyCodes
{
    /// <summary>So long an Esc waits for the rest of a code. Nobody presses two keys so fast.</summary>
    private const int Milliseconds = 25;

    /// <summary>No code is longer. What comes then is text.</summary>
    private const int Longest = 40;

    /// <summary>
    /// The key that begins with <paramref name="first"/>: the same one, or the one that the whole code means. A code without a meaning is a
    /// key without a name and without a character, so nothing happens. What was read too much waits in <see cref="TypedAhead"/>.
    /// </summary>
    public static ConsoleKeyInfo Whole(ConsoleKeyInfo first, Func<bool> isWaiting, Func<ConsoleKeyInfo> read)
    {
        // Esc and "[" can also arrive as one key with Alt.
        bool both = first is { KeyChar: '[' or 'O' } && (first.Modifiers & ConsoleModifiers.Alt) != 0;
        if (!both && first.Key != ConsoleKey.Escape) return first;
        if (!Follows(isWaiting)) return first;

        var code = new List<byte>(8) { 0x1b };
        ConsoleKeyInfo next = both ? first : read();
        if (next.KeyChar is not ('[' or 'O') || (!both && next.Modifiers.HasFlag(ConsoleModifiers.Alt)))
        {
            TypedAhead.Add(next);
            return first;
        }

        code.Add((byte)next.KeyChar);
        ConsoleKeyInfo? other = null;
        while (other is null && !KeyDecoder.IsWhole(code) && code.Count < Longest && Follows(isWaiting, KeyDecoder.HasBegun(code) ? KeyDecoder.Rest : Milliseconds))
        {
            next = read();
            if (next.KeyChar is >= ' ' and <= '~') code.Add((byte)next.KeyChar);
            else other = next; // the code was cut off, and this is a key of its own
        }

        TypedAhead.Add([.. code]);
        if (other is { } key) TypedAhead.Add(key);
        return TypedAhead.TryTake(out ConsoleKeyInfo known) ? known : default;
    }

    private static bool Follows(Func<bool> isWaiting, int milliseconds = Milliseconds)
    {
        for (int waited = 0; !isWaiting(); waited += 5)
        {
            if (waited >= milliseconds) return false;
            Thread.Sleep(5);
        }

        return true;
    }
}
