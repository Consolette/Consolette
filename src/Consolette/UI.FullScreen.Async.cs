using System.Runtime.InteropServices;
using Consolette.Rendering;

namespace Consolette;

// The whole window for work with "await", and for new pictures from every thread.
public static partial class UI
{
    /// <summary>
    /// Gives the whole window to work that waits, and gives it back afterwards. Await the result; it is false after Ctrl+C.
    /// <code>
    /// await UI.FullScreen(async screen =>
    /// {
    ///     screen.Show("Loading …");
    ///     screen.Show(Page(await Load(screen.Stopped)));
    ///     await screen.ReadKeyAsync();
    /// });
    /// </code>
    /// While your code waits, the picture follows the size of the window.
    /// </summary>
    public static Task<bool> FullScreen(Func<UiScreen, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        _ = Theme; // it asks the terminal for its background, and later the keys belong to the screen
        KeyTurn? turn = Output.IsInteractive ? KeyTurn.AskForWindow(UiScreen.KeysOf(Output)) : null;
        return turn?.Enter() == false ? Later(turn, work) : FullScreen(turn, work);
    }

    /// <summary>Somebody has asked a question before, and it needs the keys until it is answered.</summary>
    private static async Task<bool> Later(KeyTurn turn, Func<UiScreen, Task> work)
    {
        try
        {
            while (!turn.Enter()) await Task.Delay(16).ConfigureAwait(false);
        }
        catch
        {
            turn.Dispose();
            throw;
        }

        return await FullScreen(turn, work).ConfigureAwait(false);
    }

    private static Task<bool> FullScreen(KeyTurn? turn, Func<UiScreen, Task> work)
    {
        var screen = new UiScreen(GuideOutput.Without(Output), turn: turn);
        screen.Watch();
        try
        {
            return Ended(Started(() =>
            {
                turn?.Begin();
                Redirected.Value = screen.Writer;
            }, () => work(screen), static () => { }), screen, turn);
        }
        catch (Exception e)
        {
            // Before the first "await". Without a catch the runtime would print the exception on the screen that disappears.
            using (turn)
            {
                turn?.WaitForOthers();
                if (IsEnd(e, screen)) return Task.FromResult(Finish(screen));
                screen.Dispose();
                throw;
            }
        }
        finally
        {
            turn?.Leave(); // only the work belongs to the window
        }
    }

    private static async Task<bool> Ended(Task work, UiScreen screen, KeyTurn? turn)
    {
        using (turn)
        {
            try
            {
                await work.ConfigureAwait(false);
            }
            catch (Exception e)
            {
                if (turn is not null) await turn.WaitForOthersAsync().ConfigureAwait(false);
                if (!IsEnd(e, screen))
                {
                    screen.Dispose();
                    throw;
                }
            }

            if (turn is not null) await turn.WaitForOthersAsync().ConfigureAwait(false);
            return Finish(screen);
        }
    }

    private static bool IsEnd(Exception e, UiScreen screen) => e is OperationCanceledException && (screen.HasEnded || screen.IsCtrlC);
}

public sealed partial class UiScreen
{
    private const int Pause = 16;

    private readonly Lock _drawing = new();
    private int _waits, _questions;
    private long _drawnAt;
    private bool _loads;
    private ITimer? _watch;

    /// <summary>How long somebody waits for a key.</summary>
    private readonly struct Waiting(TimeSpan? timeout)
    {
        private readonly long _start = Environment.TickCount64;

        /// <summary>The milliseconds that are left.</summary>
        public double Left => timeout is { } time && time != Timeout.InfiniteTimeSpan ? time.TotalMilliseconds - (Environment.TickCount64 - _start) : Pause;
    }

    /// <summary>
    /// Waits for a key without blocking the thread. After Ctrl+C it throws <see cref="OperationCanceledException"/>, and
    /// <see cref="UI.FullScreen(Func{UiScreen, Task})"/> ends.
    /// </summary>
    public async Task<ConsoleKeyInfo> ReadKeyAsync(CancellationToken cancellationToken = default) => (await NextAsync(null, cancellationToken).ConfigureAwait(false))!.Value;

    /// <summary>Waits for a key without blocking the thread, but not longer than this. The result is null when no key was pressed.</summary>
    public Task<ConsoleKeyInfo?> ReadKeyAsync(TimeSpan timeout, CancellationToken cancellationToken = default) => NextAsync(timeout, cancellationToken);

    private async Task<ConsoleKeyInfo?> NextAsync(TimeSpan? timeout, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (ReaderFor(timeout) is not IKeySource keys) return Next(timeout);
        var wait = new Waiting(timeout);
        Interlocked.Increment(ref _waits);
        try
        {
            while (!Looks(keys, wait))
            {
                if (wait.Left <= 0) return null;
                await Task.Delay((int)Math.Ceiling(Math.Min(Pause, wait.Left)), cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _waits);
        }

        return Taken();
    }

    /// <summary>One look while somebody waits: true when it has taken a key. The picture is drawn again when it is old.</summary>
    private bool Looks(IKeySource? keys, in Waiting wait)
    {
        ThrowIfStopped();
        if (keys is not null && TakeFrom(keys)) return true;
        bool loads = Load();
        // What loads has a moving sign, and at the end the new items have to appear.
        bool moves = _loads != loads || (loads && Environment.TickCount64 - _drawnAt >= 80);
        _loads = loads;
        if (_draw is not null && !_plain && (moves || IsOutdated)) Draw();
        return false;
    }

    /// <summary>
    /// Asks for a new picture, from any thread: <c>screen.Show(() => Page(items)); … items.Add(next); screen.Refresh();</c>. The function that you gave to
    /// <see cref="Show(Func{UiComponent})"/> is called again.
    /// </summary>
    public void Refresh()
    {
        if (_drawing.IsHeldByCurrentThread) return; // from the function that makes the picture
        _stale = true;
        // Somebody who waits for a key sees it in a moment. So thousands of calls in a second do no harm.
        if (_interactive && !_plain && _open && _draw is not null && Volatile.Read(ref _waits) == 0) Draw();
    }

    /// <summary>Marks the picture as old. Whoever waits for a key draws it.</summary>
    internal void Wake() => _stale = true;

    /// <summary>
    /// Draws now. When another thread draws at this moment, that one draws once more, so nobody waits here: a program can call this
    /// while it holds a lock that the function for the picture needs too.
    /// </summary>
    /// <param name="asks">A question comes or goes. It has to be seen, also when a key of the program waits for its answer.</param>
    private void Draw(bool asks = false)
    {
        if (_drawing.IsHeldByCurrentThread) return;
        _stale = true;
        if (Volatile.Read(ref _questions) > 0) return; // the picture would cover the question below it
        while (_stale && _drawing.TryEnter())
        {
            try
            {
                if (!asks && _handing is not 0 and var thread && thread != Environment.CurrentManagedThreadId) return; // it draws after the key
                _stale = false;
                _drawnAt = Environment.TickCount64;
                DrawNow();
            }
            finally
            {
                _drawing.Exit();
            }
        }
    }

    /// <summary>A question stands below the picture. Until it is answered no picture is drawn.</summary>
    internal void AskBelow(bool begins) => Interlocked.Add(ref _questions, begins ? 1 : -1);

    // ------------------------------------------------------------------ a new size while the work waits for something else

    /// <summary>Follows the size of the window and draws what somebody asked for, also when nobody waits for a key.</summary>
    internal void Watch()
    {
        if (!_interactive || _plain || _output is MemoryOutput) return;
        _watch = _output.Clock.CreateTimer(_ => LookAround(), null, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(100));
    }

    private void LookAround()
    {
        if (!_open || _inner is not null || _draw is null || Volatile.Read(ref _waits) > 0 || _shown is not { } shown) return;
        try
        {
            if (_stale || (shown.Width, shown.Height) != (Width, Height)) Draw();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // The program changes its data at this moment. The next look tries it again, and the program sees the error in its own call.
        }
    }

    private void EndWatch()
    {
        _watch?.Dispose();
        _watch = null;
    }
}
