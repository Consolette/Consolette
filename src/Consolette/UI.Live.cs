using Consolette.Rendering;

namespace Consolette;

// Output that changes while the program works: UI.Live, UI.Progress, UI.Track and UI.Status. All of them can run at the
// same time, also inside each other. What is written meanwhile goes above them.
public static partial class UI
{
    /// <summary>
    /// Shows the progress in the tab or in the taskbar of the terminal too. It is on for terminals that can do it:
    /// Windows Terminal, Ghostty, WezTerm, iTerm2 from version 3.6.6, VS Code and ConEmu. A terminal that asks for more hears also whether
    /// the program works, waits for an answer or is done. False switches off both.
    /// </summary>
    public static bool TabProgress
    {
        get => RemoteTerminal.Now is not { } remote ? _tabProgress ?? HasTabProgress
            : remote.Person.TabProgress ?? (_tabProgress != false && remote.Info?.HasTabProgress == true);
        set
        {
            if (Visitor.Now is { } person) person.TabProgress = value;
            else _tabProgress = value;
        }
    }

    private static readonly bool HasTabProgress = TerminalDetection.HasTabProgress();
    private static bool? _tabProgress;

    /// <summary>False when the program wants nothing in the tab.</summary>
    internal static bool TellsState => _tabProgress != false;

    // ------------------------------------------------------------------ any picture

    /// <summary>
    /// Shows a picture that changes while <paramref name="work"/> runs: call <see cref="LiveArea.Show"/>
    /// as often as you like. The last picture stays on the screen.
    /// </summary>
    public static void Live(Action<LiveArea> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        using var area = new LiveArea();
        Guarded(area, () => work(area));
    }

    /// <summary>Shows a picture that changes while <paramref name="work"/> runs. Await the result.</summary>
    public static Task Live(Func<LiveArea, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        var area = new LiveArea();
        return Guarded(area, () => work(area));
    }

    /// <summary>
    /// Shows a component while <paramref name="work"/> runs and draws it again about 20 times in a second. So it is
    /// enough to change the component, and spinners and tasks inside it move by themselves.
    /// </summary>
    public static void Live(UiComponent component, Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        using LiveArea area = Live(component);
        Guarded(area, work);
    }

    /// <summary>Shows a component while <paramref name="work"/> runs. Await the result.</summary>
    public static Task Live(UiComponent component, Func<Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Guarded(Live(component), work);
    }

    /// <summary>Shows a component until the result is disposed: <c>using var live = UI.Live(table);</c></summary>
    public static LiveArea Live(UiComponent component)
    {
        ArgumentNullException.ThrowIfNull(component);
        return new LiveArea(component);
    }

    // A catch, not only a "using": when nobody catches an error, .NET ends the program without the blocks that clean up.
    private static void Guarded(IDisposable picture, Action work)
    {
        ChildWatch others = ChildWatch.Begin();
        try
        {
            work();
        }
        catch
        {
            others.End();
            Close(picture);
            throw;
        }

        others.End();
    }

    // Work without a normal end, such as "while (true)", counts as a Func for the compiler, and nobody awaits it. So an
    // error that comes before the first await is thrown at once and not kept in a task that nobody looks at.
    private static Task Guarded(IDisposable picture, Func<Task> work)
    {
        ChildWatch others = ChildWatch.Begin();
        try
        {
            return End(picture, work(), others);
        }
        catch
        {
            others.End();
            Close(picture);
            throw;
        }

        static async Task End(IDisposable picture, Task work, ChildWatch others)
        {
            try
            {
                await work.ConfigureAwait(false);
            }
            catch
            {
                others.End();
                Close(picture);
                throw;
            }

            others.End();
            picture.Dispose();
        }
    }

    private static async Task<bool> Ended(Task work)
    {
        await work.ConfigureAwait(false);
        return true;
    }

    // The error of the work is the one to show, not one that follows from it.
    private static void Close(IDisposable picture)
    {
        try
        {
            picture.Dispose();
        }
        catch (Exception)
        {
            // The picture cannot be drawn any more, the terminal is clean anyway.
        }
    }

    // ------------------------------------------------------------------ progress

    /// <summary>
    /// Shows a progress bar for work of a known size. Call <see cref="ProgressTask.Advance"/> as it goes on;
    /// at the end one line stays on the screen, and what is written after it stands below.
    /// </summary>
    public static ProgressTask Progress(StyledLine label, int total = 100) =>
        new Progress(Output.Clock) { EndsWithTask = true }.Begin(Output).Add(label, total, alone: true);

    /// <summary>Runs <paramref name="work"/> with a progress bar.</summary>
    public static void Progress(StyledLine label, int total, Action<ProgressTask> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        Progress(progress => work(progress.Add(label, total)));
    }

    /// <summary>Runs <paramref name="work"/> with a progress bar. Await the result.</summary>
    public static Task Progress(StyledLine label, int total, Func<ProgressTask, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Progress(progress => work(progress.Add(label, total)));
    }

    /// <summary>
    /// Shows several tasks while <paramref name="work"/> runs:
    /// <c>UI.Progress(p => { var copy = p.Add("Copy", 100); var pack = p.Add("Pack"); … })</c>.
    /// </summary>
    public static void Progress(Action<Progress> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        Progress(progress =>
        {
            work(progress);
            return true;
        });
    }

    /// <summary>Shows several tasks while <paramref name="work"/> runs and returns its result.</summary>
    public static T Progress<T>(Func<Progress, T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        Progress progress = Begin();
        try
        {
            T result = work(progress);
            progress.Close(null);
            return result;
        }
        catch (Exception error)
        {
            progress.Close(error);
            throw;
        }
    }

    /// <summary>Shows several tasks while <paramref name="work"/> runs. Await the result.</summary>
    public static Task Progress(Func<Progress, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Progress((progress, _) => work(progress), CancellationToken.None);
    }

    /// <summary>
    /// Shows several tasks while <paramref name="work"/> runs. The token goes to the work; tasks that are not done when
    /// it is cancelled are shown as stopped.
    /// </summary>
    public static Task Progress(Func<Progress, CancellationToken, Task> work, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Progress((progress, token) => Ended(work(progress, token)), cancellationToken);
    }

    /// <summary>Shows several tasks while <paramref name="work"/> runs and returns its result.</summary>
    public static Task<T> Progress<T>(Func<Progress, Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Progress((progress, _) => work(progress), CancellationToken.None);
    }

    /// <summary>Shows several tasks while <paramref name="work"/> runs and returns its result. The token goes to the work.</summary>
    public static Task<T> Progress<T>(Func<Progress, CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (cancellationToken.IsCancellationRequested) return Task.FromCanceled<T>(cancellationToken);
        return Watched(Begin(), progress => work(progress, cancellationToken), (progress, error) => progress.Close(error));
    }

    /// <summary>Runs the work and says at the end how it went.</summary>
    private static Task<T> Watched<TPicture, T>(TPicture picture, Func<TPicture, Task<T>> work, Action<TPicture, Exception?> finish)
    {
        try
        {
            return End(picture, work(picture), finish);
        }
        catch (Exception error)
        {
            finish(picture, error);
            throw;
        }

        static async Task<T> End(TPicture picture, Task<T> work, Action<TPicture, Exception?> finish)
        {
            T result;
            try
            {
                result = await work.ConfigureAwait(false);
            }
            catch (Exception error)
            {
                finish(picture, error);
                throw;
            }

            finish(picture, null);
            return result;
        }
    }

    private static Progress Begin() => new Progress(Output.Clock).Begin(Output);

    /// <summary>One task with a picture of its own. The picture ends with the task.</summary>
    private static ProgressTask Alone(StyledLine label, double? total, Action<ProgressColumns> columns) =>
        new Progress(Output.Clock).Columns(columns).Begin(Output).Add(label, total, alone: true);

    /// <summary>
    /// Goes through a list and shows how far it is: <c>foreach (var file in UI.Track("Copy", files))</c>. When the
    /// number of items is not known, it counts them. A loop inside of another one stands below it and goes away at its end.
    /// </summary>
    public static IEnumerable<T> Track<T>(StyledLine label, IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(items);
        return Consolette.Progress.Items(items, () =>
            Consolette.Progress.Inner(label, Consolette.Progress.CountOf(items)) ?? Alone(label, Consolette.Progress.CountOf(items), CountColumns));
    }

    /// <summary>Goes through a list and shows how far it is: <c>foreach (var file in UI.Track(files))</c>.</summary>
    public static IEnumerable<T> Track<T>(IEnumerable<T> items) => Track(Said("Working"), items);

    /// <summary>Goes through items that come one after another: <c>await foreach (var row in UI.Track("Import", rows))</c>.</summary>
    public static IAsyncEnumerable<T> Track<T>(StyledLine label, IAsyncEnumerable<T> items, double? total = null)
    {
        ArgumentNullException.ThrowIfNull(label);
        ArgumentNullException.ThrowIfNull(items);
        return Consolette.Progress.Items(items, () => Consolette.Progress.Inner(label, total) ?? Alone(label, total, CountColumns));
    }

    /// <summary>Goes through items that come one after another: <c>await foreach (var row in UI.Track(rows))</c>.</summary>
    public static IAsyncEnumerable<T> Track<T>(IAsyncEnumerable<T> items, double? total = null) => Track(Said("Working"), items, total);

    private static void CountColumns(ProgressColumns columns) => columns.Spinner().Name().Bar().Count().TimeLeft();

    /// <summary>
    /// A stream that shows how much of it is read: <c>using var file = download.TrackRead("Download", size);</c>.
    /// Without the size it takes the length of the stream, if there is one.
    /// </summary>
    public static Stream TrackRead(this Stream stream, StyledLine label, long? total = null) =>
        new TrackedStream(stream, () => Alone(label, total ?? TrackedStream.LengthOf(stream), ByteColumns));

    /// <summary>
    /// A stream that shows how much is written to it: <c>using Stream upload = target.TrackWrite("Upload", size);</c>. It is done when
    /// the size is reached. When you do not know the size, it is done when you dispose it.
    /// </summary>
    public static Stream TrackWrite(this Stream stream, StyledLine label, long? total = null) =>
        new TrackedWriteStream(stream, () => Alone(label, total, ByteColumns));

    private static void ByteColumns(ProgressColumns columns) => columns.Spinner().Name().Bar().Percent().Bytes().Speed().TimeLeft();

    // ------------------------------------------------------------------ status

    /// <summary>
    /// Shows a spinner with a text until you say how it went:
    /// <c>using var status = UI.Status("Connecting"); … status.Ok("Connected");</c>.
    /// </summary>
    public static LiveStatus Status(StyledLine text) => new(text);

    /// <summary>Shows a spinner while <paramref name="work"/> runs, then one line that says how it went and how long it took.</summary>
    public static void Status(StyledLine text, Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        Status(text, _ => work());
    }

    /// <summary>Shows a spinner while <paramref name="work"/> runs. The work can change the text. At the end one line stays, with the first text and the whole time.</summary>
    public static void Status(StyledLine text, Action<LiveStatus> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        Status(text, status =>
        {
            work(status);
            return true;
        });
    }

    /// <summary>Shows a spinner while <paramref name="work"/> runs and returns its result.</summary>
    public static T Status<T>(StyledLine text, Func<T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Status(text, _ => work());
    }

    /// <summary>Shows a spinner while <paramref name="work"/> runs and returns its result. The work can change the text.</summary>
    public static T Status<T>(StyledLine text, Func<LiveStatus, T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        using LiveStatus status = Status(text);
        try
        {
            T result = work(status);
            status.Close(null);
            return result;
        }
        catch (Exception error)
        {
            status.Close(error);
            throw;
        }
    }

    /// <summary>Shows a spinner while <paramref name="work"/> runs. Await the result.</summary>
    public static Task Status(StyledLine text, Func<Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Status(text, _ => work());
    }

    /// <summary>Shows a spinner while <paramref name="work"/> runs. Await the result. The work can change the text.</summary>
    public static Task Status(StyledLine text, Func<LiveStatus, Task> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Status(text, status => Ended(work(status)));
    }

    /// <summary>Shows a spinner while <paramref name="work"/> runs and returns its result. Await it.</summary>
    public static Task<T> Status<T>(StyledLine text, Func<Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Status(text, _ => work());
    }

    /// <summary>Shows a spinner while <paramref name="work"/> runs and returns its result. The work can change the text.</summary>
    public static Task<T> Status<T>(StyledLine text, Func<LiveStatus, Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Watched(Status(text), work, (status, error) => status.Close(error));
    }
}
