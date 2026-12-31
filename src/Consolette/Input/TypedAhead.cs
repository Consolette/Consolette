namespace Consolette;

/// <summary>Keys that the user pressed while the terminal was asked, or while an answer was checked. The next question of the library gets them.</summary>
internal static class TypedAhead
{
    private static readonly KeyDecoder Keys = new() { TakesAnswers = true };

    /// <summary>True while a window of this terminal wants clicks.</summary>
    public static bool TellsMouse
    {
        get { lock (Keys) return Keys.TellsMouse; }
        set { lock (Keys) Keys.TellsMouse = value; }
    }

    /// <summary>A key is there.</summary>
    public static bool Any
    {
        get { lock (Keys) return Keys.HasKey; }
    }

    public static void Add(byte[] bytes)
    {
        if (bytes.Length == 0) return;
        lock (Keys)
        {
            Keys.Add(bytes);
            Keys.Finish();
        }
    }

    /// <summary>Gives back a key that was read too early.</summary>
    public static void Add(ConsoleKeyInfo key)
    {
        lock (Keys) Keys.Add(key);
    }

    /// <summary>Gives back keys that come before all others.</summary>
    public static void PutBack(IReadOnlyList<ConsoleKeyInfo> early)
    {
        lock (Keys) Keys.PutBack(early);
    }

    public static bool TryTake(out ConsoleKeyInfo key)
    {
        lock (Keys)
        {
            key = Keys.HasKey ? Keys.Next() : default;
            return key != default;
        }
    }
}
