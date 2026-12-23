namespace Consolette.Rendering;

/// <summary>
/// One picture, from the outermost component to the last one inside of it. A container measures a component and draws it then: what reads
/// data keeps it until the picture is done, so both see the same and the data is read once.
/// </summary>
internal readonly struct DrawPass : IDisposable
{
    private static long _last;

    [ThreadStatic] private static int _depth;
    [ThreadStatic] private static long _number;

    /// <summary>The number of the picture that this thread draws now, or 0.</summary>
    public static long Number => _depth > 0 ? _number : 0;

    /// <summary>Begins a picture, or goes on with the one that is drawn already.</summary>
    public static DrawPass Begin()
    {
        if (_depth++ == 0) _number = Interlocked.Increment(ref _last);
        return default;
    }

    public void Dispose() => _depth--;
}
