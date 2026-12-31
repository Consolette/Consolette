namespace Consolette.Showcase;

/// <summary>
/// Ctrl+C ends the program, as everywhere. Only while a page has a marked text it is a key of the page, which copies the text. The questions of the
/// library do the same by themselves, but here the program has a loop of its own.
/// </summary>
internal sealed class CtrlC : IDisposable
{
    /// <summary>True: the page gets Ctrl+C as a key.</summary>
    public bool IsKey
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            try
            {
                Console.TreatControlCAsInput = value;
            }
            catch (IOException)
            {
                // Nobody sits at a terminal, for example in a test on Windows.
            }
        }
    }

    public void Dispose() => IsKey = false;
}
