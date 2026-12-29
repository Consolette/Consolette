namespace Consolette.Showcase.Catalog;

/// <summary>Programs, loops, downloads and texts that need some time.</summary>
internal static class WorkExamples
{
    public static IReadOnlyList<Example> Progress { get; } =
    [
        Movie.Example("Progress", "Many at the same time", "UI.Together works on several items at once. Below the bar stands only what runs now. An item that fails stays there, and the others go on.",
            """
            string[] files = ["readme.md", "logo.png", "app.js", "site.css", "index.html", "about.html", "photo.jpg", "data.json"];
            await UI.Together("Uploading", files, async (file, stop) =>
            {
                await Task.Delay(Random.Shared.Next(400, 1500), stop); // your work
                if (file == "app.js") throw new IOException("the server closed the connection");
            }, most: 3);
            """,
            Uploads, still: 0.5),
        Movie.Example("Progress", "A loop in a loop", "The inner loop stands below the outer one and goes away at its end.",
            """
            string[] albums = ["Blue Train", "Kind of Blue"];
            foreach (var album in UI.Track("Albums", albums))
            {
                foreach (var song in UI.Track(album, Enumerable.Range(1, 5)))
                {
                    Thread.Sleep(200); // your work
                }
            }
            """,
            wait =>
            {
                foreach (string album in UI.Track("Albums", ["Blue Train", "Kind of Blue"]))
                {
                    foreach (int _ in UI.Track(album, Enumerable.Range(1, 5))) wait(0.2);
                }
            }, still: 0.7),
        Movie.Example("Progress", "Good and bad pieces", "Say how a piece of the work went. The bar shows it, and the sum stands at the end.",
            """
            UI.Progress("Importing", 100, task =>
            {
                for (int row = 1; row <= 100; row++)
                {
                    Thread.Sleep(30); // your work
                    if (row % 30 == 0) task.Advance(1, Tone.Error);
                    else task.Advance();
                }
            });
            """,
            wait => UI.Progress("Importing", 100, task =>
            {
                for (int row = 1; row <= 100; row++)
                {
                    if (row % 5 == 0) wait(0.15);
                    if (row % 30 == 0) task.Advance(1, Tone.Error);
                    else task.Advance();
                }
            }), still: 1),
        Movie.Example("Progress", "Keys while it runs", "On gives a key something to do. A quiet line below the bars shows the keys.",
            """
            using var stop = new CancellationTokenSource();
            UI.Progress(p =>
            {
                var task = p.Add("Copying photos", 50);
                p.On("p", "pause", () => task.Pause()).On("g", "go on", () => task.Start()).On("s", "stop", stop.Cancel);
                while (task.Progress < 50 && !stop.IsCancellationRequested)
                {
                    Thread.Sleep(100); // your work
                    if (task.State == WorkState.Running) task.Advance();
                }
            });
            """,
            wait => UI.Progress(p =>
            {
                ProgressTask task = p.Add("Copying photos", 50);
                p.On("p", "pause", () => task.Pause()).On("g", "go on", () => task.Start()).On("s", "stop", () => { });
                for (int i = 0; i < 50; i++)
                {
                    if (i == 25)
                    {
                        task.Pause();
                        wait(1);
                        task.Start();
                    }

                    if (i % 2 == 0) wait(0.2);
                    task.Advance();
                }
            })),
        Movie.Example("Progress", "A download", "One line for a file from the web. After an error or Ctrl+C there is no half file.",
            """
            await UI.Download("https://example.com/tool.zip", "tool.zip");
            """,
            wait =>
            {
                using Stream stream = new MemoryStream(new byte[24_000_000]).TrackRead("tool.zip");
                var part = new byte[1_200_000];
                while (stream.Read(part) > 0) wait(0.2);
            }),
    ];

    public static IReadOnlyList<Example> Steps { get; } =
    [
        Movie.Example("TaskList", "Run other programs", "The last lines of the program stand below the step. After an error all of its output is shown.",
            """
            new TaskList()
                .Add("Install", step => step.Run("npm", "install"))
                .Add("Build", step => step.Run("npm", "run", "build"))
                .Run();
            """,
            wait => new TaskList()
                .Add("Install", step => Write(step, wait, "reading package.json", "184 packages found", "184 packages installed"))
                .Add("Build", step =>
                {
                    Write(step, wait, "> shop@2.0.0 build", "src/cart.ts", "src/checkout.ts(41,7): error: 'price' is not defined");
                    throw new InvalidOperationException("npm ended with code 2");
                })
                .Run(), still: 1),
        Movie.Example("TaskList", "Try again and take back", "Retry can wait before the next try. When the step fails for good, Undo takes back what was done before it.",
            """
            new TaskList()
                .Add("Change the database", () => Thread.Sleep(800))
                .Undo(() => Thread.Sleep(500))
                .Add("Upload", () => throw new IOException("the server does not answer"))
                .Retry(1, wait: TimeSpan.FromSeconds(3))
                .Run();
            """,
            Retry, still: 0.5),
    ];

    public static IReadOnlyList<Example> Texts { get; } =
    [
        Movie.Example("Markdown", "A text that arrives in pieces", "For the answer of an AI model. What is finished moves up into the normal output, only the last block still changes.",
            """
            string answer = await UI.Markdown(Answer());

            static async IAsyncEnumerable<string> Answer()
            {
                string text = "## Port\nThe server uses port `8080`.\n\n1. Open **settings.json**\n2. Change `port`\n\n```json\n{ \"port\": 9000 }\n```\n\nThen start it again.";
                foreach (string word in text.Split(' '))
                {
                    await Task.Delay(80); // your model
                    yield return word + " ";
                }
            }
            """,
            wait => UI.Markdown(Answer(wait)).GetAwaiter().GetResult(), still: 0.7),
    ];

    private static void Write(TaskStep step, Action<double> wait, params string[] lines)
    {
        foreach (string line in lines)
        {
            step.Log(line);
            wait(0.6);
        }
    }

    // Nothing here really waits, so every picture is the same on every computer.
    private static async IAsyncEnumerable<string> Answer(Action<double> wait)
    {
        await Task.CompletedTask;
        const string Text = "## Port\nThe server uses port `8080`.\n\n1. Open **settings.json**\n2. Change `port`\n\n```json\n{ \"port\": 9000 }\n```\n\nThen start it again.";
        foreach (string word in Text.Split(' '))
        {
            wait(0.2);
            yield return word + " ";
        }
    }

    private static void Retry(Action<double> wait)
    {
        var parts = new Parts(4);
        int tries = 0;
        TaskList list = new TaskList()
            .Add("Change the database", () => parts.Begin(0)).Undo(() => parts.Begin(3))
            .Add("Upload", () => parts.Begin(++tries))
            .Retry(1, wait: TimeSpan.FromSeconds(3));
        Task work = list.RunAsync();
        var error = new IOException("the server does not answer");
        parts.Play(0, 1, 0.8, wait);
        parts.Play(1, 2, 0.6, wait, error);
        string waits = UI.Words["next try in {0} s: {1}"]!.Split('{')[0]; // in the language that is on
        SpinWait.SpinUntil(() => list.ToText(80).Contains(waits, StringComparison.Ordinal));
        wait(3);
        parts.Play(2, 3, 0.6, wait, error);
        parts.Play(3, 4, 0.6, wait);
        work.GetAwaiter().GetResult();
    }

    private static void Uploads(Action<double> wait)
    {
        const int Most = 3;
        string[] files = ["readme.md", "logo.png", "app.js", "site.css", "index.html", "about.html", "photo.jpg", "data.json"];
        var parts = new Parts(files.Length);
        Task work = UI.Together("Uploading", Enumerable.Range(0, files.Length), (i, _) => parts.Begin(i), most: Most, name: i => files[i]);
        // A file begins only when the end of another one is on the screen. After the end of the last ones nothing begins, so no picture is taken
        // between them: it could come before the other thread has said that they are done.
        for (int i = 0; i <= files.Length - Most; i++)
            parts.Play(i, i + Most, 0.6, wait, i == 2 ? new IOException("the server closed the connection") : null);
        for (int i = files.Length - Most + 1; i < files.Length; i++) parts.End(i);
        ((IAsyncResult)work).AsyncWaitHandle.WaitOne(); // its error is the one of app.js
    }

    /// <summary>Parts of some work on other threads. Each one waits until it is told to end, so the pictures do not depend on real time.</summary>
    private sealed class Parts(int count)
    {
        private readonly TaskCompletionSource[] _ends = [.. Enumerable.Range(0, count).Select(_ => new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously))];
        private int _begun;

        public Task Begin(int part)
        {
            Interlocked.Increment(ref _begun);
            return _ends[part].Task;
        }

        /// <summary>Waits until so many parts have begun, lets the time pass and ends one of them.</summary>
        public void Play(int part, int begun, double seconds, Action<double> wait, Exception? error = null)
        {
            SpinWait.SpinUntil(() => Volatile.Read(ref _begun) >= begun);
            wait(seconds);
            End(part, error);
        }

        public void End(int part, Exception? error = null)
        {
            if (error is null) _ends[part].SetResult();
            else _ends[part].SetException(error);
        }
    }
}
