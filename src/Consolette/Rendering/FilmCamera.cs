namespace Consolette.Rendering;

/// <summary>
/// Watches a terminal in memory while a program runs in it, and keeps what its window shows and when. The work takes the time it
/// takes. A key is there at once, but in the film it comes after the moment that a person needs for it.
/// </summary>
internal sealed class FilmCamera
{
    private const int FrameMs = 50;

    // The output calls Write and Take one after the other, so these need no lock of their own.
    private readonly List<(TimeSpan At, Recording Window)> _pictures = [];
    private readonly List<(TimeSpan At, string Codes)> _written = [];
    private readonly FilmClock _clock = new();
    private TimeSpan? _changed; // the time of the last change that is in no picture yet
    private bool _types;

    /// <summary>The time in the film.</summary>
    public TimeProvider Clock => _clock;

    /// <summary>
    /// Keeps what the program writes, with all codes. The window is still as it was before. When that stood for a while, it is a
    /// picture of the film, also when the computer had no time for the thread that watches.
    /// </summary>
    public void Write(string codes, Func<Recording> window)
    {
        TimeSpan now = _clock.Time;
        if (now - _changed >= TimeSpan.FromMilliseconds(FrameMs)) Take(window);
        _written.Add((now, codes));
        _changed = now;
    }

    /// <summary>Takes a picture when there is something new.</summary>
    public void Take(Func<Recording> window)
    {
        if (_changed is not { } at) return;
        _changed = null;
        _pictures.Add((at, window()));
    }

    /// <summary>Watches until the result is disposed.</summary>
    public static IDisposable Watch(MemoryOutput output)
    {
        var end = new ManualResetEventSlim();
        var thread = new Thread(() =>
        {
            while (!end.Wait(FrameMs))
            {
                output.Tick();
                output.Look();
            }
        })
        { IsBackground = true, Name = "Consolette film" };
        thread.Start();
        return new Stop(() =>
        {
            end.Set();
            thread.Join();
            end.Dispose();
            output.Look();
        });
    }

    /// <summary>The program waits for a key: the moment before it is pressed.</summary>
    public void BeforeKey(MemoryOutput output, ConsoleKeyInfo key)
    {
        MouseAction? mouse = MouseReport.Of(key)?.Action;
        bool types = mouse is null && !char.IsControl(key.KeyChar);
        // Typing is quick and a little uneven, and so is a hand that moves. Before everything else a person looks first.
        double seconds = mouse is MouseAction.Drag or MouseAction.Release ? 0.08 : !types ? 0.45 : _types ? 0.09 + key.KeyChar % 5 * 0.015 : 0.7;
        _types = types;
        Pass(output, TimeSpan.FromSeconds(seconds));
    }

    /// <summary>Lets time pass in the film, without waiting.</summary>
    public void Pass(MemoryOutput output, TimeSpan time)
    {
        output.Tick();
        output.Look();
        _clock.Pass(time);
    }

    /// <summary>The film from the first picture that shows something.</summary>
    public Film Develop(MemoryOutput output)
    {
        TimeSpan end = _clock.Time;
        int first = Math.Max(0, _pictures.FindIndex(picture => picture.Window.Height > 0));
        TimeSpan start = _pictures.Count > 0 ? _pictures[first].At : end;
        return new Film([.. _pictures.Skip(first).Select(picture => (picture.At - start, picture.Window))],
            [.. _written.Select(part => (part.At > start ? part.At - start : TimeSpan.Zero, part.Codes))], end - start, output.Size);
    }

    private sealed class Stop(Action stop) : IDisposable
    {
        public void Dispose() => stop();
    }

    /// <summary>The time of the computer, and the moments that only pass in the film.</summary>
    private sealed class FilmClock : TimeProvider
    {
        private readonly long _start = System.GetTimestamp();
        private long _more;

        public TimeSpan Time => System.GetElapsedTime(_start, GetTimestamp());

        public void Pass(TimeSpan time) => Interlocked.Add(ref _more, (long)(time.TotalSeconds * TimestampFrequency));

        public override long GetTimestamp() => System.GetTimestamp() + Interlocked.Read(ref _more);

        public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + TimeSpan.FromSeconds((double)Interlocked.Read(ref _more) / TimestampFrequency);
    }
}
