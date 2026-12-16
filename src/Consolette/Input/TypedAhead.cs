namespace Consolette;

/// <summary>Keys that the user pressed while the terminal was asked. The next question of the library gets them.</summary>
internal static class TypedAhead
{
    private static readonly KeyDecoder Keys = new();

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

    public static bool TryTake(out ConsoleKeyInfo key)
    {
        lock (Keys)
        {
            key = Keys.HasKey ? Keys.Next() : default;
            return key != default;
        }
    }
}
