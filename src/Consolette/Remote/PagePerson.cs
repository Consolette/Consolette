using System.Buffers.Text;
using System.Globalization;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Somebody who has opened the page: a terminal and a run of the program. The connection can break and come back, for example on a phone that
/// goes into a pocket, so the program does not end with it at once.
/// </summary>
#pragma warning disable CA1001 // The source of the token and the stream have nothing to give back: no timer, no file and no connection.
internal sealed class PagePerson
#pragma warning restore CA1001
{
    /// <summary>The largest window. A page that says more gets this.</summary>
    public const int MostColumns = 500, MostRows = 200;

    /// <summary>The largest message, so also the largest paste. The page says so before it sends one.</summary>
    public const int MostBytes = 1024 * 1024;

    /// <summary>In milliseconds: so long a page can be away, somebody has time to take a Ctrl+C, and a program can go on after its person has gone.</summary>
    private const int ComesBack = 10 * 60_000, TakesStop = 1000, GoesOn = 30_000;

    /// <summary>In milliseconds: a page that has lost its connection tries again after half a second, so a longer time is more than a hiccup.</summary>
    private const int Hiccup = 2000;

    private readonly TaskCompletionSource _over = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly CancellationTokenSource _left = new();
    private readonly StreamKeys _keys = new();
    private readonly PageStream _output = new();
    private readonly RemoteTerminal _terminal;
    private readonly Func<CancellationToken, Task?> _program;
    private readonly Action<Exception?> _tells;
    private readonly Lock _wakes = new();
    private readonly SemaphoreSlim _ear = new(1); // only one connection at a time is heard
    private Thread? _thread; // null: the program is over
    private volatile Tuple<int, int> _size;
    private volatile bool _isAwaited = true; // a page that has lost its connection can come back
    private volatile bool _isOver; // the program, but the page may not have read the end yet
    private volatile PageLink? _heard; // the newest connection
    private long _typed; // so many messages with keys have come
    private long _usedAt = Environment.TickCount64, _stopAt, _toldAt;
    private int _isGone, _ends;

    /// <param name="program">What runs for this person. The result is the rest of a program with "await".</param>
    /// <param name="tells">Gets the error that has ended the program. Null: it goes on, though its person has gone.</param>
    /// <param name="size">The size of the window at the beginning.</param>
    /// <param name="info">What is known about the page.</param>
    /// <param name="speaks">The language of the browser.</param>
    /// <param name="isPlain">The page is read aloud, so nothing should move and no sign should be a picture.</param>
    public PagePerson(Func<CancellationToken, Task?> program, Action<Exception?> tells, (int Columns, int Rows) size, TerminalInfo info, string? speaks, bool isPlain)
    {
        (_program, _tells, _size) = (program, tells, Fit(size.Columns, size.Rows));
        _terminal = new RemoteTerminal(_output, _keys, () => (_size.Item1, _size.Item2), ColorMode.TrueColor, info, speaks);
        _terminal.Person.Fails = Fail;
        if (isPlain) _terminal.Person.Plain = true;
    }

    /// <summary>With it a page that has lost its connection finds its program again. Nobody else knows it.</summary>
    public string Id { get; } = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16));

    /// <summary>Ends when the program is over and the page is gone.</summary>
    public Task Over => _over.Task;

    /// <summary>Starts the program on a thread of its own, because most programs wait for keys without giving their thread back.</summary>
    public void Start(Action<Thread> starts)
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "Consolette page" };
        try
        {
            starts(_thread);
        }
        catch (Exception e) when (e is OutOfMemoryException or ThreadStartException)
        {
            // The system gives no more threads, for example in a container with a limit. The others go on.
            _thread = null;
            IsDone(Tell(e));
        }
    }

    private void Run()
    {
        Task? rest = null;
        Exception? error = null;
        try
        {
            UI.RunIn(_terminal, _terminal, null, () =>
            {
                try
                {
                    _terminal.ShowTheme(UI.Theme);
                    rest = _program(_left.Token);
                    rest?.GetAwaiter().GetResult();
                }
                catch (Exception e)
                {
                    error = e;
                }

                LetSleep();
                _terminal.End(); // still for this person, because what moves gets a last picture with their theme and their words
            });
        }
        catch (Exception e)
        {
            error ??= e;
        }

        PageEnd why = error is null || IsQuiet(error) ? PageEnd.Done : Tell(error);
        if (rest is { IsCompleted: false }) Tell(null); // only this thread could be woken
        IsDone(why);
    }

    /// <summary>The program is over. The page gets what it has not read yet, and then the reason.</summary>
    private void IsDone(PageEnd why)
    {
        _isOver = true; // before the page knows it, because it can want the place at once for a new start
        _output.Finish(why, isOver: true);
        Ends();
    }

    /// <summary>The program is over, and the page reads the end at this moment. So the place is free soon.</summary>
    public bool IsLeaving(long now) => _isOver && _output.LostFor(now) <= Hiccup;

    /// <summary>
    /// So many milliseconds nobody has been here, though the place is taken. 0: somebody is there or can come back. The largest number: the program is over
    /// too, and only the page could come back to read the end.
    /// </summary>
    public long GoneFor(long now) => IsLeaving(now) ? 0 : _isOver ? long.MaxValue : _output.HasEnded ? Math.Max(1, now - Volatile.Read(ref _toldAt)) : 0;

    /// <summary>Somebody else needs the place. False: it does not become free.</summary>
    public bool GiveWay()
    {
        if (!_isOver) return Wake();
        Go(PageEnd.Gone);
        return true;
    }

    /// <summary>
    /// The person has gone, and the program has not noticed it, because it asks nothing and writes nothing. Now the place where it waits throws, for example
    /// <c>Thread.Sleep</c> in a loop. In a console it would have ended at once. False: it is over, or the person is there.
    /// </summary>
    public bool Wake()
    {
        lock (_wakes)
        {
            if (_thread is null || !_output.HasEnded) return false;
            Volatile.Write(ref _toldAt, Environment.TickCount64);
            try
            {
                _thread.Interrupt();
            }
            catch (PlatformNotSupportedException)
            {
                // A native program on some systems. Its place stays taken.
            }

            return true;
        }
    }

    /// <summary>The program is over, so nobody wakes this thread any more. A call that has come in the last moment ends here.</summary>
    private void LetSleep()
    {
        while (_thread is not null)
        {
            try
            {
                lock (_wakes)
                {
                    Thread.Sleep(0);
                    _thread = null;
                }
            }
            catch (ThreadInterruptedException)
            {
                // It has come.
            }
        }
    }

    /// <summary>True for an error that only says that somebody has gone or pressed Ctrl+C. A web request that takes too long is another one.</summary>
    private bool IsQuiet(Exception error) => error switch
    {
        TerminalGoneException => true,
        ThreadInterruptedException => _output.HasEnded,
        OperationCanceledException { InnerException: not TimeoutException } => true,
        AggregateException { InnerExceptions: { Count: > 0 } all } => all.All(IsQuiet),
        _ => false,
    };

    private PageEnd Tell(Exception? error)
    {
        try
        {
            _tells(error);
        }
        catch (Exception)
        {
            // Nobody can show it. The others go on.
        }

        return PageEnd.Failed;
    }

    /// <summary>A thread of the program has failed, and nobody has caught the error. In a console that ends the program.</summary>
    private void Fail(Exception error)
    {
        if (!IsQuiet(error)) End(Tell(error));
    }

    /// <summary>
    /// Brings the page and its program together and reads what the page sends, until this connection ends. <paramref name="got"/>: so many bytes
    /// the page has got over another connection before.
    /// </summary>
    public async Task Listen(PageLink link, long got)
    {
        // The connection before can be broken without knowing it. When nothing more comes from there, it is clear how many keys have come.
        Interlocked.Exchange(ref _heard, link)?.Cut();
        await _ear.WaitAsync().ConfigureAwait(false);
        try
        {
            await Hear(link, got).ConfigureAwait(false);
        }
        finally
        {
            _ear.Release();
        }
    }

    private async Task Hear(PageLink link, long got)
    {
        try
        {
            await link.Say($"id {Id} {_typed}").ConfigureAwait(false);
        }
        catch (Exception e) when (PageLink.IsLost(e))
        {
            if (!_output.WasRead) Go(PageEnd.Done); // a page that does not know its name cannot come back
            return;
        }

        if (!_output.Attach(link, got))
        {
            await link.Refuse(PageEnd.Gone).ConfigureAwait(false);
            return;
        }

        bool isClosed = false;
        try
        {
            isClosed = await Read(link).ConfigureAwait(false);
            await link.Answer().ConfigureAwait(false);
        }
        catch (Exception e) when (PageLink.IsLost(e))
        {
            // The page can come back.
        }

        if (_output.Detach(link) && (isClosed || !_isAwaited)) Go(PageEnd.Done);
    }

    /// <summary>
    /// Reads until the page closes the connection. A message counts only as a whole. When the connection breaks in the middle of a paste, its rest would
    /// have no mark at the beginning, and its lines would be answers. So the page sends all of it again.
    /// </summary>
    private async Task<bool> Read(PageLink link)
    {
        const int usual = 4096;
        var buffer = new byte[usual];
        int size = 0;
        while (true)
        {
            while (_keys.IsFull && !_output.HasEnded && _heard == link) await Task.Delay(50).ConfigureAwait(false);

            if (size == buffer.Length) Array.Resize(ref buffer, Math.Min(size * 4, MostBytes + 1));
            ValueWebSocketReceiveResult got = await link.Receive(buffer.AsMemory(size)).ConfigureAwait(false);
            if (got.MessageType == WebSocketMessageType.Close) return true;
            if (_output.HasEnded)
            {
                size = 0; // now only the answer to the last word counts
                continue;
            }

            size += got.Count;
            if (got.MessageType == WebSocketMessageType.Text)
            {
                if (size > 200 || (got.EndOfMessage && !Obey(link, Encoding.UTF8.GetString(buffer, 0, size)))) End(PageEnd.Wrong);
            }
            else
            {
                Volatile.Write(ref _usedAt, Environment.TickCount64);
                if (size > MostBytes) End(PageEnd.TooLarge);
                else if (got.EndOfMessage) Take(buffer.AsSpan(0, size));
            }

            if (!got.EndOfMessage) continue;
            size = 0;
            if (buffer.Length > usual) buffer = new byte[usual];
        }
    }

    private void Take(ReadOnlySpan<byte> keys)
    {
        _keys.Take(keys, whole: true);
        _typed++;
    }

    /// <summary>Does what the page says. False: no page of this server says that.</summary>
    private bool Obey(PageLink link, string words)
    {
        string[] parts = words.Split(' ');
        switch (parts)
        {
            case ["here"]: // somebody looks at the page, which is as good as a key
                Volatile.Write(ref _usedAt, Environment.TickCount64);
                return true;
            case ["copy" or "cut"]:
                _keys.Copy(cuts: parts[0] == "cut");
                return true;
            case ["got", var total]:
                return long.TryParse(total, NumberStyles.None, CultureInfo.InvariantCulture, out long bytes) && _output.Got(link, bytes);
            case ["size", var columns, var rows] when ReadSize(columns, rows) is { } size:
                _size = Fit(size.Columns, size.Rows);
                return true;
            default:
                return false;
        }
    }

    /// <summary>The size that a page says, or null.</summary>
    internal static (int Columns, int Rows)? ReadSize(string columns, string rows) =>
        int.TryParse(columns, NumberStyles.None, CultureInfo.InvariantCulture, out int width) && int.TryParse(rows, NumberStyles.None, CultureInfo.InvariantCulture, out int height)
            ? (width, height) : null;

    private static Tuple<int, int> Fit(int columns, int rows) => Tuple.Create(Math.Clamp(columns, 1, MostColumns), Math.Clamp(rows, 1, MostRows));

    /// <summary>The server calls it a few times in a second.</summary>
    /// <param name="maxIdle">So many milliseconds somebody can do nothing.</param>
    /// <param name="now">The time, as <see cref="Environment.TickCount64"/> says it.</param>
    public void Look(long maxIdle, long now)
    {
        _output.CutWhenStuck(now);
        if (_output.LostFor(now) > ComesBack) Go(PageEnd.Gone);
        if (_output.HasEnded)
        {
            if (now - Volatile.Read(ref _toldAt) > GoesOn) Wake();
            return;
        }

        if (now - Volatile.Read(ref _usedAt) > maxIdle) End(PageEnd.Idle);

        // In a console Ctrl+C ends a program that does not take the key. Here it can only be asked to go, and the page says at once that it has ended.
        if (!_keys.WantsEnd) _stopAt = 0;
        else if (_stopAt == 0) _stopAt = now;
        else if (now - _stopAt > TakesStop) End(PageEnd.Done);
    }

    /// <summary>
    /// Ends the program: the next question, the next text or the token tells it. The page gets the reason, also when it has to come back for it. Only
    /// a server that ends, and somebody who has done nothing for a long time, do not wait for that.
    /// </summary>
    public void End(PageEnd why)
    {
        if (why is PageEnd.Closed or PageEnd.Idle) _isAwaited = false;
        if (!_output.HasEnded) Volatile.Write(ref _toldAt, Environment.TickCount64);
        _output.Finish(why, isOver: false);
        _keys.End();
        _ = _left.CancelAsync();
        if (!_isAwaited && _output.LostFor(Environment.TickCount64) > 0) Go(why);
    }

    /// <summary>The page is gone for good.</summary>
    private void Go(PageEnd why)
    {
        if (Interlocked.Exchange(ref _isGone, 1) != 0) return;
        End(why);
        Ends();
    }

    /// <summary>The program and the page end one after the other. The last one closes the door.</summary>
    private void Ends()
    {
        if (Interlocked.Increment(ref _ends) == 2) _over.TrySetResult();
    }
}
