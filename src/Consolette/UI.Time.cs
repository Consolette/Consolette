using Consolette.Rendering;

namespace Consolette;

// Time while a program works: how long something takes, and how much is left.
public static partial class UI
{
    /// <summary>
    /// Runs <paramref name="work"/> and shows how long it takes: <c>UI.Time("Build", () => Build());</c>. The time runs beside the text,
    /// and one line such as "✓ Build  3.2 s" stays.
    /// </summary>
    public static void Time(StyledLine text, Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        Time(text, _ => work());
    }

    /// <summary>
    /// Runs <paramref name="work"/> and shows how long it takes. The work gets the counter:
    /// <c>UI.Time("Build", time => { Restore(); time.Lap("Restore"); Compile(); time.Lap("Compile"); })</c>.
    /// </summary>
    public static void Time(StyledLine text, Action<TimeCounter> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        Time(text, time =>
        {
            work(time);
            return true;
        });
    }

    /// <summary>Runs <paramref name="work"/>, shows how long it takes and returns its result.</summary>
    public static T Time<T>(StyledLine text, Func<T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Time(text, _ => work());
    }

    /// <summary>Runs <paramref name="work"/>, shows how long it takes and returns its result. The work gets the counter.</summary>
    public static T Time<T>(StyledLine text, Func<TimeCounter, T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        var shown = new TimedWork(text);
        try
        {
            T result = work(shown.Counter);
            shown.End(null);
            return result;
        }
        catch (Exception error)
        {
            shown.End(error);
            throw;
        }
    }

    /// <summary>Runs <paramref name="work"/> and shows how long it takes. Await the result.</summary>
    public static Task Time(StyledLine text, Func<Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Time(text, _ => work());
    }

    /// <summary>Runs <paramref name="work"/> and shows how long it takes. Await the result. The work gets the counter.</summary>
    public static Task Time(StyledLine text, Func<TimeCounter, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Time(text, time => Ended(work(time)));
    }

    /// <summary>Runs <paramref name="work"/>, shows how long it takes and returns its result. Await it.</summary>
    public static Task<T> Time<T>(StyledLine text, Func<Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Time(text, _ => work());
    }

    /// <summary>Runs <paramref name="work"/>, shows how long it takes and returns its result. Await it. The work gets the counter.</summary>
    public static Task<T> Time<T>(StyledLine text, Func<TimeCounter, Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Watched(new TimedWork(text), shown => work(shown.Counter), (shown, error) => shown.End(error));
    }

    /// <summary>
    /// Waits and shows how much time is left: <c>UI.Countdown("The server starts again", TimeSpan.FromSeconds(10));</c>. At the end
    /// nothing stays on the screen. A pipe gets one line at the start.
    /// </summary>
    public static void Countdown(StyledLine text, TimeSpan time, TimeCounterStyle? style = null, CancellationToken cancellationToken = default) =>
        CountdownAsync(text, time, style, cancellationToken).GetAwaiter().GetResult();

    /// <summary>Waits and shows how much time is left, without blocking the thread.</summary>
    public static async Task CountdownAsync(StyledLine text, TimeSpan time, TimeCounterStyle? style = null, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        UiOutput output = Output;
        TimeCounter counter = new TimeCounter(text).Down(time).Style(style ?? TimeCounterStyles.Text);
        if (output.Stage is null)
        {
            StyledLine line = Line().Styled(WorkState.Running.Sign(), Tone.Accent).Text(" ").Append(text);
            output.Print(line.Muted((text.Plain().Length > 0 ? "  " : "") + WorkText.Took(time)), wide: true);
            await Rest(() => counter.Left, output, cancellationToken).ConfigureAwait(false);
            return;
        }

        using LiveArea area = Live(counter).LeaveNothing();
        await Rest(() => counter.Left, output, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Waits until no time is left. A test does not wait, and in a film the time passes at once.</summary>
    internal static async Task Rest(Func<TimeSpan?> time, UiOutput output, CancellationToken cancellationToken)
    {
        // A clock of .NET waits 49 days at the longest, so a very long time is waited in parts.
        TimeSpan most = TimeSpan.FromDays(1);
        while (time() is { Ticks: > 0 } left)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (GuideOutput.Without(output) is MemoryOutput memory)
            {
                if (memory.IsTest) memory.Leap(left);
                else memory.Pass(TimeSpan.FromTicks(Math.Min(left.Ticks, Math.Max(TimeSpan.TicksPerSecond / 10, left.Ticks / 100))));
                continue;
            }

            // Whole milliseconds, rounded up: with less it would come back a moment too early and turn in a circle.
            await Task.Delay(left < most ? TimeSpan.FromMilliseconds(Math.Ceiling(left.TotalMilliseconds)) : most, output.Clock, cancellationToken).ConfigureAwait(false);
        }
    }
}
