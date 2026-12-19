namespace Consolette;

/// <summary>
/// Reads the keys of the terminal while something moves that wants them. It has a thread of its own, because another part of the program
/// may wait for a key too, and then it has to wait. The pictures and the work never do.
/// </summary>
internal sealed class KeyWatch : IDisposable
{
    private readonly LiveStage _stage;
    private volatile bool _ended;

    public KeyWatch(LiveStage stage)
    {
        _stage = stage;
        new Thread(Watch) { IsBackground = true, Name = "Consolette keys" }.Start();
    }

    public void Dispose() => _ended = true;

    private void Watch()
    {
        while (!_ended)
        {
            // A question has its own keys.
            if (_stage.WantsKeys && QuietKeys.TryRead(out ConsoleKeyInfo key)) _stage.Press(key);
            else Thread.Sleep(30);
        }
    }
}
