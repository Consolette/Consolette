namespace Consolette;

/// <summary>Takes a key that waits. False when there is none.</summary>
internal delegate bool KeyLook(out ConsoleKeyInfo key);

/// <summary>
/// Reads the keys of the terminal while something moves that wants them. It has a thread of its own, because another part of the program
/// may wait for a key too, and then it has to wait. The pictures and the work never do.
/// </summary>
internal sealed class KeyWatch : IDisposable
{
    private readonly Func<bool> _wants;
    private readonly KeyLook _look;
    private readonly Action<ConsoleKeyInfo> _press;
    private readonly StreamKeys? _remote;
    private volatile bool _ended;

    /// <summary>Begins to read.</summary>
    /// <param name="wants">True as long as the keys are for what moves.</param>
    /// <param name="look">Takes a key from the terminal.</param>
    /// <param name="press">Gets every key. It can take its time.</param>
    /// <param name="remote">The keys of a terminal at the other end of a connection. Null: the console of the program.</param>
    public KeyWatch(Func<bool> wants, KeyLook look, Action<ConsoleKeyInfo> press, StreamKeys? remote = null)
    {
        (_wants, _look, _press, _remote) = (wants, look, press, remote);
        new Thread(Watch) { IsBackground = true, Name = "Consolette keys" }.Start();
    }

    /// <summary>
    /// After this nobody looks for a key here any more. .NET gives a program that is started during such a look no normal terminal, so an editor
    /// would not show what is typed.
    /// </summary>
    public void Dispose()
    {
        _ended = true;
        KeyTurn.WaitForLook(_remote);
    }

    private void Watch()
    {
        while (!_ended)
        {
            try
            {
                // A question or a window has its own keys.
                ConsoleKeyInfo key = default;
                if (_wants() && KeyTurn.ReadWhenFree(_remote, () => !_ended && _look(out key))) _press(key);
                else if (_remote is { HasEnded: true }) return;
                else Thread.Sleep(30);
            }
            catch (Exception)
            {
                Thread.Sleep(30); // nobody can catch an error of this thread, and it would end the program
            }
        }
    }
}
