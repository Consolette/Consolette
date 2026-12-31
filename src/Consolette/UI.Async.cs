using Consolette.Rendering;

namespace Consolette;

// The same as Record, Test, Capture and WriteTo for work with "await". Without them such work would be "async void": nobody
// would wait for it, and its errors would end the program.
public static partial class UI
{
    /// <summary>Runs <paramref name="work"/> and returns a picture of everything it wrote: <c>(await UI.Record(async () => await Report())).Save("report.svg")</c>.</summary>
    public static Task<Recording> Record(Func<Task> work, int width = 80)
    {
        ArgumentNullException.ThrowIfNull(work);
        var output = new MemoryOutput(width, 24, interactive: false);
        return After(RunIn(output, null, work), output.All);
    }

    /// <summary>Runs a program with "await" in a terminal in memory: <c>(await UI.Test(() => Program.RunAsync(), keys => keys.Enter())).Contains("Done")</c>.</summary>
    public static Task<Recording> Test(Func<Task> program, Action<UiKeys>? keys = null, int width = 80, int height = 24)
    {
        ArgumentNullException.ThrowIfNull(program);
        var output = new MemoryOutput(width, height, interactive: true);
        var pressed = new UiKeys(output, Redirected.Value);
        keys?.Invoke(pressed);
        return After(RunIn(output, pressed, program), () => Shown(output, pressed));
    }

    /// <summary>Runs <paramref name="work"/> and returns what it wrote, instead of showing it. Await the result.</summary>
    public static Task<string> Capture(Func<Task> work, int width = 80, ColorMode colors = ColorMode.None)
    {
        ArgumentNullException.ThrowIfNull(work);
        UiRecorder recorder = UiOutput.Record(width, colors);
        return After(With(recorder, work), () => recorder.Text);
    }

    /// <summary>Writes everything in <paramref name="work"/> to another place. Await the result.</summary>
    public static Task WriteTo(UiOutput output, Func<Task> work)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(work);
        return With(output, work);
    }

    private static Task With(UiOutput output, Func<Task> work) => Started(() => Turn(output), work, static () => { });

    private static Task RunIn(MemoryOutput output, UiKeys? keys, Func<Task> work) => Started(() =>
    {
        CatchConsole();
        (Redirected.Value, Keys.Value, Streams.Value) = (output, keys ?? Keys.Value, new Places(output, output));
    }, work, LeaveConsole);

    /// <summary>
    /// Starts the work with other values for this code and for everything it starts. The caller keeps its own. An error that comes
    /// before the first "await" is thrown at once, because the compiler takes work without a normal end for a task too.
    /// </summary>
    private static Task Started(Action begin, Func<Task> work, Action end)
    {
        (UiOutput? output, UiKeys? keys, var streams, Visit? visit) = (Redirected.Value, Keys.Value, Streams.Value, Visit.Now);
        begin();
        Task task;
        try
        {
            task = work();
        }
        catch
        {
            end();
            throw;
        }
        finally
        {
            (Redirected.Value, Keys.Value, Streams.Value, Visit.Now) = (output, keys, streams, visit);
        }

        return Ended(task, end);

        static async Task Ended(Task task, Action end)
        {
            try
            {
                await task.ConfigureAwait(false);
            }
            finally
            {
                end();
            }
        }
    }

    private static async Task<T> After<T>(Task work, Func<T> result)
    {
        await work.ConfigureAwait(false);
        return result();
    }
}
