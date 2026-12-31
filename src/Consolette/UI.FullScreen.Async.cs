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
                turn?.End();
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
                if (turn is not null) await turn.EndAsync().ConfigureAwait(false);
                if (!IsEnd(e, screen))
                {
                    screen.Dispose();
                    throw;
                }
            }

            if (turn is not null) await turn.EndAsync().ConfigureAwait(false);
            return Finish(screen);
        }
    }

    private static bool IsEnd(Exception e, UiScreen screen) => e is OperationCanceledException && (screen.HasEnded || screen.IsCtrlC);
}

public sealed partial class UiScreen
{
    private const int Beat = 16; // milliseconds between two looks

    private readonly Lock _drawing = new();
    private int _waits, _questions, _reads; // reads: those who wait for a key, and not only for some time
    private volatile int _keysThread; // the one that looked for a key last
    private volatile bool _asked; // the same as _stale, but it cannot wait until somebody waits for a key
    private long _drawnAt;
    private long _changesAt = long.MaxValue; // on the clock of the output
    private long? _movesSince; // the first picture with something that moves
    private bool _loads;
    private ITimer? _watch, _late;

    /// <summary>How long somebody waits for a key.</summary>
    internal readonly struct Waiting(TimeSpan? timeout)
    {
        private readonly long _start = Environment.TickCount64;

        /// <summary>
        /// The milliseconds until the next look, 0 when the time is over. Ask only once for each look: the clock goes on between two questions, and a
        /// rest below zero is an error, or for ever.
        /// </summary>
        public int Rest => RestAfter(Environment.TickCount64 - _start);

        internal int RestAfter(long passed) =>
            timeout is { } time && time != Timeout.InfiniteTimeSpan ? (int)Math.Ceiling(Math.Clamp(time.TotalMilliseconds - passed, 0, Beat)) : Beat;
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
        if (ReaderFor(timeout) is not IKeySource keys) return Next(timeout, cancellationToken);
        var wait = new Waiting(timeout);
        Interlocked.Increment(ref _waits);
        Interlocked.Increment(ref _reads);
        try
        {
            while (!Looks(keys, wait))
            {
                if (wait.Rest is not (> 0 and var rest)) return null;
                await Task.Delay(rest, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            Interlocked.Decrement(ref _waits);
            Interlocked.Decrement(ref _reads);
            CopyKey.Release(this);
        }

        return Taken();
    }

    /// <summary>One look while somebody waits: true when it has taken a key. The picture is drawn again when it is old.</summary>
    private bool Looks(IKeySource? keys, in Waiting wait)
    {
        _keysThread = Environment.CurrentManagedThreadId;
        ThrowIfStopped();
        KeepQuiet();
        KeepMark(reads: keys is not null);
        if (keys is not null && TakesKey(keys)) return true;
        _burst = default; // nothing waits, so the next key is typed
        bool loads = Load();
        // What loads has a moving sign, and at the end the new items have to appear.
        bool moves = _loads != loads || (loads && Environment.TickCount64 - _drawnAt >= 80);
        _loads = loads;
        if (_draw is not null && !_plain && _open && (moves || IsOutdated)) Draw();
        return false;
    }

    /// <summary>
    /// Asks for a new picture, from any thread: <c>screen.Show(() => Page(items)); … items.Add(next); screen.Refresh();</c>. The function that you gave to
    /// <see cref="Show(Func{UiComponent})"/> is called again.
    /// </summary>
    public void Refresh()
    {
        if (_drawing.IsHeldByCurrentThread) return; // from the function that makes the picture
        _stale = _asked = true;
        if (!_interactive || _plain || !_open || _draw is null) return;
        // Somebody who waits for a key sees it in a moment. So thousands of calls in a second do no harm. And the thread that reads the keys draws
        // only once, or it would never come back to them while the others ask again and again.
        while (_asked && Volatile.Read(ref _waits) == 0 && Draw() && _keysThread != Environment.CurrentManagedThreadId)
        {
        }
    }

    /// <summary>
    /// Marks the picture as old. Whoever waits for a key draws it. What the function for the picture changes itself is in this picture or comes with
    /// the next one: asking for it at once would never end, so then it returns false.
    /// </summary>
    internal bool Wake()
    {
        if (_drawing.IsHeldByCurrentThread) return false;
        _stale = true;
        return true;
    }

    /// <summary>A list of this window alone, so that nobody makes one for every component of every picture.</summary>
    internal UiScreen[] Itself => field ??= [this];

    /// <summary>True when the window is closed for good.</summary>
    internal bool IsGone => _isGone;

    /// <summary>
    /// The picture that is drawn now has a part that looks different after this time without a word of the program, such as a clock that runs. Then
    /// it is drawn again, as soon as the program waits for something.
    /// </summary>
    internal void ChangesIn(TimeSpan time)
    {
        TimeProvider clock = _output.Clock;
        long at = clock.GetTimestamp() + (long)Math.Ceiling(time.TotalSeconds * clock.TimestampFrequency);
        if (at < Volatile.Read(ref _changesAt)) Volatile.Write(ref _changesAt, at);
    }

    /// <summary>
    /// The time for a part of this picture that moves by itself, such as a spinner. The picture is drawn again when its next step begins. Null when the
    /// part stands still: for a screen reader, and in a text that somebody scrolls.
    /// </summary>
    internal TimeSpan? MotionTime(TimeSpan step)
    {
        if (_plain || _isStill) return null;
        TimeProvider clock = _output.Clock;
        TimeSpan time = clock.GetElapsedTime(_movesSince ??= clock.GetTimestamp());
        ChangesIn(TimeSpan.FromTicks(step.Ticks - time.Ticks % step.Ticks));
        return time;
    }

    /// <summary>A picture that takes long to make leaves as much time for the keys and the program before the next one that comes by itself.</summary>
    private void Rest(long began)
    {
        long now = _output.Clock.GetTimestamp(), next = now + (now - began);
        if (Volatile.Read(ref _changesAt) < next) Volatile.Write(ref _changesAt, next);
    }

    /// <summary>True when the time of <see cref="ChangesIn"/> is over.</summary>
    private bool HasChanged => Volatile.Read(ref _changesAt) is < long.MaxValue and var at && _output.Clock.GetTimestamp() >= at;

    // ------------------------------------------------------------------ tests and films, where the keys say how much time passes

    /// <summary>The time until the picture changes by itself, but not more than <paramref name="most"/>.</summary>
    internal TimeSpan? UntilChange(TimeSpan? most)
    {
        if (Volatile.Read(ref _changesAt) is not (< long.MaxValue and var at)) return most;
        TimeProvider clock = _output.Clock;
        TimeSpan rest = clock.GetElapsedTime(clock.GetTimestamp(), at);
        if (rest < TimeSpan.FromMilliseconds(1)) rest = TimeSpan.FromMilliseconds(1);
        return most < rest ? most : rest;
    }

    /// <summary>Some time has passed without a key: what is old is drawn again, and the next click is not the second one of two.</summary>
    internal void Passed()
    {
        _quiet = _output.Clock.GetTimestamp();
        if (_draw is not null && !_plain && _open && IsOutdated) Draw();
    }

    /// <summary>The program waits for a time and not for a key.</summary>
    private void PassIn(MemoryOutput memory, TimeSpan time)
    {
        long least = time.Ticks / 1000; // nobody looks at more pictures than this
        while (time > TimeSpan.Zero)
        {
            TimeSpan step = TimeSpan.FromTicks(Math.Min(time.Ticks, Math.Max(UntilChange(time)!.Value.Ticks, least)));
            memory.Pass(step);
            time -= step;
            Passed();
        }
    }

    /// <summary>Lets the time pass that the test waits before its next key. False when the time of the program, which <paramref name="began"/> then, is over first.</summary>
    private bool WaitsFor(UiKeys keys, TimeSpan? timeout, long began, CancellationToken cancellationToken)
    {
        TimeProvider clock = _output.Clock;
        // Who only looks whether there is a key does something else meanwhile, and that takes some time too.
        TimeSpan? limit = timeout is not { } time || time == Timeout.InfiniteTimeSpan ? null : time.TotalMilliseconds < Beat ? TimeSpan.FromMilliseconds(Beat) : time;
        while (limit - clock.GetElapsedTime(began) is not { Ticks: <= 0 })
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!keys.LetTimePass(UntilChange(limit - clock.GetElapsedTime(began)))) return true;
            Passed();
        }

        return false;
    }

    /// <summary>
    /// Draws one picture now. When another thread draws at this moment nobody waits here: a program can call this while it holds a lock that the
    /// function for the picture needs too. What was asked for meanwhile comes a moment later, so the keys are read between two pictures.
    /// </summary>
    /// <param name="asks">A question comes or goes. It has to be seen, also when a key of the program waits for its answer.</param>
    /// <returns>False when nothing was drawn.</returns>
    private bool Draw(bool asks = false)
    {
        if (_drawing.IsHeldByCurrentThread) return false;
        _stale = _asked = true;
        if (Volatile.Read(ref _questions) > 0) return false; // the picture would cover the question below it
        if (!_drawing.TryEnter()) return false;
        try
        {
            if (!asks && _handing is not 0 and var thread && thread != Environment.CurrentManagedThreadId) return false; // it draws after the key
            _stale = _asked = false;
            _drawnAt = Environment.TickCount64;
            Volatile.Write(ref _changesAt, long.MaxValue);
            long began = _output.Clock.GetTimestamp();
            DrawNow();
            Rest(began);
        }
        finally
        {
            _drawing.Exit();
        }

        if (_asked) DrawLater();
        return true;
    }

    /// <summary>Somebody asked for a picture while another one was drawn, and maybe nobody waits for a key soon.</summary>
    private void DrawLater()
    {
        lock (_gate)
        {
            if (_isGone) return;
            _late ??= _output.Clock.CreateTimer(_ => LookAround(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _late.Change(TimeSpan.FromMilliseconds(Beat), Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>A question stands below the picture. Until it is answered no picture is drawn.</summary>
    internal void AskBelow(bool begins) => Interlocked.Add(ref _questions, begins ? 1 : -1);

    // ------------------------------------------------------------------ a new size while the work waits for something else

    /// <summary>
    /// Follows the size of the window and draws what somebody asked for, also when nobody waits for a key. Work without "await" does not expect that
    /// another thread asks it for a picture, so there it <paramref name="draws"/> nothing.
    /// </summary>
    internal void Watch(bool draws = true)
    {
        if (!_interactive || _plain || _output is MemoryOutput || !(draws || _hidesKeys)) return;
        _watch = _output.Clock.CreateTimer(_ =>
        {
            KeepQuiet();
            if (draws) LookAround();
        }, null, TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(100));
    }

    private void LookAround()
    {
        if (!_open || _inner is not null || _draw is null || Volatile.Read(ref _waits) > 0 || _shown is not { } shown) return;
        try
        {
            if (_stale || HasChanged || (shown.Width, shown.Height) != (Width, Height)) Draw();
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // The program changes its data at this moment. The next look tries it again, and the program sees the error in its own call.
            _stale = true;
        }
    }

    private void EndWatch()
    {
        lock (_gate)
        {
            _watch?.Dispose();
            _late?.Dispose();
            (_watch, _late) = (null, null);
        }

        lock (_looking)
        {
            _looks?.Dispose();
            _looks = null;
        }
    }
}
