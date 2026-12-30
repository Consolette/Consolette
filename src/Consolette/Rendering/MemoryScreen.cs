using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// A terminal in memory, for tests of your own program: it shows what a user would see, also while something moves.
/// Its clock stands still until <see cref="Wait"/>, so a test never depends on the speed of the computer.
/// <code>
/// var screen = new MemoryScreen(60, 10);
/// screen.Run(() => UI.Progress("Copy", 4, task => { task.Advance(); screen.Wait(1); … }));
/// </code>
/// </summary>
public sealed class MemoryScreen : UiOutput
{
    private readonly TestTerminal _terminal;
    private readonly StringBuilder _codes = new();
    private readonly LiveStage _stage = new(drawsByItself: false);
    private readonly HandClock _clock = new();

    /// <summary>An empty window of this size.</summary>
    public MemoryScreen(int width = 80, int height = 24, ColorMode colors = ColorMode.TrueColor) : this(width, height, colors, terminal: true)
    {
    }

    private MemoryScreen(int width, int height, ColorMode colors, bool terminal)
    {
        _terminal = new TestTerminal(width, height);
        Colors = colors;
        IsInteractive = terminal;
    }

    /// <summary>Not a window but a pipe, a file or a build server: nothing moves, every line stays.</summary>
    public static MemoryScreen Pipe(int width = 80) => new(width, 24, ColorMode.None, terminal: false);

    /// <summary>What is on the screen: every row without the spaces at its end, without the empty rows at the end.</summary>
    public string Text
    {
        get
        {
            lock (_terminal) return (IsInteractive ? _terminal.GetScreenText() : _codes.ToString()).Replace("\r\n", "\n").TrimEnd();
        }
    }

    /// <summary>Everything that was written, with all codes.</summary>
    public string Codes
    {
        get
        {
            lock (_terminal) return _codes.ToString();
        }
    }

    /// <summary>False while the program hides the cursor.</summary>
    public bool CursorVisible => _terminal.CursorVisible;

    /// <summary>The place of the cursor, counted from 0. In a question it stands where the user types.</summary>
    public (int Column, int Row) Cursor
    {
        get
        {
            lock (_terminal) return (_terminal.CursorColumn, _terminal.CursorRow);
        }
    }

    /// <summary>What the tab of the terminal shows, for example "1;40" for 40 percent. Null is nothing.</summary>
    public string? TabProgress => _terminal.TabProgress;

    /// <inheritdoc/>
    public override bool IsInteractive { get; }

    /// <inheritdoc/>
    public override ColorMode Colors { get; }

    /// <inheritdoc/>
    public override (int Width, int Height) Size => (_terminal.Width, _terminal.Height);

    /// <summary>The clock of this screen. Hand it to your own code when it needs the time too.</summary>
    public override TimeProvider Clock => _clock;

    internal override LiveStage? OwnStage => IsInteractive && !UI.Plain ? _stage : null;

    internal override bool CanCopy => TerminalDetection.CanCopy();

    /// <summary>
    /// Runs <paramref name="work"/> with this screen instead of the console, also for the threads it starts. That is for
    /// everything of this library; <c>Console.WriteLine</c> still writes to the real console.
    /// </summary>
    public void Run(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        UI.WriteTo(this, work);
    }

    /// <summary>Runs <paramref name="work"/> with this screen instead of the console. Await the result.</summary>
    public Task Run(Func<Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return UI.WriteTo(this, work);
    }

    /// <summary>Lets this time pass: everything that moves is drawn 20 times for every second.</summary>
    public void Wait(double seconds)
    {
        long end = _clock.GetTimestamp() + (long)Math.Round(seconds * TimeSpan.TicksPerSecond); // 0.2 + 0.4 is 0.6, not a little less
        while (_clock.GetTimestamp() < end)
        {
            _clock.Move(Math.Min(end - _clock.GetTimestamp(), TimeSpan.TicksPerMillisecond * 50));
            _clock.Ring();
            _stage.Here.Tick();
        }
    }

    /// <summary>Presses keys for what moves on it now, for example for <see cref="Progress.On(string, StyledLine, Action)"/>: <c>screen.Type("p")</c>.</summary>
    public void Type(string text)
    {
        foreach (char c in text ?? string.Empty)
        {
            if (_stage.Here is { WantsKeys: true } stage) stage.Press(new ConsoleKeyInfo(c, KeyDecoder.KeyOf(c), char.IsAsciiLetterUpper(c), false, false));
        }
    }

    /// <summary>Gives the window another size. Rows that are too long wrap, as in a real terminal.</summary>
    public void Resize(int width, int height)
    {
        lock (_terminal) _terminal.Resize(width, height);
    }

    /// <summary>The rows on the screen with their colors, as a component.</summary>
    public UiComponent Picture()
    {
        lock (_terminal) return _terminal.Picture();
    }

    internal override void WriteText(string text) => WriteBytes(Encoding.UTF8.GetBytes(text));

    internal override void WriteBytes(ReadOnlySpan<byte> bytes)
    {
        if (!_stage.Take(this, bytes)) WriteRaw(bytes);
    }

    internal override void WriteRaw(ReadOnlySpan<byte> bytes)
    {
        lock (_terminal)
        {
            string text = Encoding.UTF8.GetString(bytes);
            _codes.Append(text);
            // The terminal of an operating system also starts a new line at its first column.
            _terminal.Write(text.Replace("\r\n", "\n").Replace("\n", "\r\n"));
        }
    }

    /// <summary>A clock that is moved by hand. Its timers ring when their time comes, so Task.Delay works with it too.</summary>
    private sealed class HandClock : TimeProvider
    {
        private readonly List<Timer> _timers = [];
        private long _ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

        public override long GetTimestamp() => Interlocked.Read(ref _ticks);

        public override DateTimeOffset GetUtcNow() => new DateTimeOffset(2026, 1, 1, 9, 0, 0, TimeSpan.Zero).AddTicks(GetTimestamp());

        public void Move(long ticks) => Interlocked.Add(ref _ticks, ticks);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new Timer(this, callback, state);
            timer.Change(dueTime, period);
            return timer;
        }

        /// <summary>Calls every timer whose time has come.</summary>
        public void Ring()
        {
            Timer[] due;
            lock (_timers) due = [.. _timers.Where(t => t.At <= GetTimestamp()).OrderBy(t => t.At)];
            foreach (Timer timer in due) timer.Ring();
        }

        private sealed class Timer(HandClock clock, TimerCallback callback, object? state) : ITimer
        {
            private TimeSpan _period = Timeout.InfiniteTimeSpan;

            public long At { get; private set; }

            public bool Change(TimeSpan dueTime, TimeSpan period)
            {
                lock (clock._timers)
                {
                    clock._timers.Remove(this);
                    _period = period;
                    if (dueTime < TimeSpan.Zero) return true;
                    At = clock.GetTimestamp() + dueTime.Ticks;
                    clock._timers.Add(this);
                }

                return true;
            }

            public void Ring()
            {
                Change(_period > TimeSpan.Zero ? _period : Timeout.InfiniteTimeSpan, _period);
                callback(state);
            }

            public void Dispose() => Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);

            public ValueTask DisposeAsync()
            {
                Dispose();
                return ValueTask.CompletedTask;
            }
        }
    }
}
