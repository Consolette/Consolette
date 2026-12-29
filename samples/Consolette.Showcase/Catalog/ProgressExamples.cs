namespace Consolette.Showcase.Catalog;

/// <summary>Progress bars.</summary>
public static class ProgressExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Movie.Example("Progress", "While work runs", "The bar moves with every Advance and leaves one line when the work is done.",
            """
            UI.Progress("Downloading", 100, task =>
            {
                for (int i = 0; i < 100; i++)
                {
                    Thread.Sleep(20); // your work
                    task.Advance();
                }
            });
            """,
            wait => UI.Progress("Downloading", 100, task =>
            {
                for (int i = 0; i < 20; i++)
                {
                    wait(0.2);
                    task.Advance(5);
                }
            })),
        Movie.Example("Progress", "Several tasks", "Each task has its own bar. Without a number nobody knows the end, so the bar moves from side to side.",
            """
            UI.Progress(p =>
            {
                var download = p.Add("Download", 100);
                var unpack = p.Add("Unpack");
                var sign = p.Add("Sign").Later();
                while (download.Progress < 100)
                {
                    Thread.Sleep(40); // your work, on as many threads as you like
                    download.Advance();
                }

                unpack.Done();
                sign.Skip("no certificate");
            });
            """,
            wait => UI.Progress(p =>
            {
                ProgressTask download = p.Add("Download", 100), unpack = p.Add("Unpack"), sign = p.Add("Sign").Later();
                while (download.Progress < 100)
                {
                    wait(0.2);
                    download.Advance(5);
                }

                unpack.Done();
                sign.Skip("no certificate");
            })),
        Movie.Example("Progress", "Files and sizes", "Choose the columns. In a narrow window the less important ones disappear.",
            """
            UI.Progress(p =>
            {
                p.Columns(c => c.Spinner().Name().Bar().Bytes().Speed().TimeLeft())
                 .Style(ProgressBarStyles.Gradient)
                 .Total();
                var video = p.Add("video.mp4", 120_000_000);
                var sound = p.Add("sound.wav", 8_000_000);
                for (int i = 0; i < 100; i++)
                {
                    Thread.Sleep(50); // your work
                    video.Advance(1_200_000);
                    sound.Advance(160_000);
                }
            });
            """,
            wait => UI.Progress(p =>
            {
                p.Columns(c => c.Spinner().Name().Bar().Bytes().Speed().TimeLeft()).Style(ProgressBarStyles.Gradient).Total();
                ProgressTask video = p.Add("video.mp4", 120_000_000), sound = p.Add("sound.wav", 8_000_000);
                for (int i = 0; i < 25; i++)
                {
                    wait(0.2);
                    video.Advance(4_800_000);
                    sound.Advance(640_000);
                }
            })),
        Movie.Example("Progress", "Tasks with parts", "A task that has parts shows their sum. What you say meanwhile goes above the bars.",
            """
            UI.Progress(p =>
            {
                var copy = p.Add("Copy files");
                var images = copy.Add("images", 30);
                var texts = copy.Add("texts", 10);
                for (int i = 0; i < 30; i++)
                {
                    Thread.Sleep(100); // your work
                    images.Advance();
                    if (i < 10) texts.Advance();
                    if (i == 12) UI.Warn("logo.png was there already");
                }
            });
            """,
            wait => UI.Progress(p =>
            {
                ProgressTask copy = p.Add("Copy files"), images = copy.Add("images", 30), texts = copy.Add("texts", 10);
                for (int i = 0; i < 30; i++)
                {
                    wait(0.2);
                    images.Advance();
                    if (i < 10) texts.Advance();
                    if (i == 12) UI.Warn("logo.png was there already");
                }
            })),
        Movie.Example("Progress", "How tasks end", "A task can fail, be left out or end with a warning. The reason takes the place of the bar.",
            """
            UI.Progress(p =>
            {
                var tests = p.Add("Tests", 40);
                var upload = p.Add("Upload", 100);
                var sign = p.Add("Sign", 10);
                var pack = p.Add("Package", 20);
                Thread.Sleep(500); // your work
                tests.Done();
                upload.Value(30).Fail("the server closed the connection");
                sign.Skip("no certificate");
                pack.Warn("2 files are very large").Done();
            });
            """,
            wait => UI.Progress(p =>
            {
                ProgressTask tests = p.Add("Tests", 40), upload = p.Add("Upload", 100), sign = p.Add("Sign", 10), pack = p.Add("Package", 20);
                for (int i = 1; i <= 4; i++)
                {
                    wait(0.2);
                    tests.Advance(8);
                    upload.Advance(8);
                    pack.Advance(4);
                }

                tests.Done();
                wait(0.4);
                upload.Fail("the server closed the connection");
                wait(0.4);
                sign.Skip("no certificate");
                pack.Warn("2 files are very large").Done();
                wait(0.4);
            }), still: 1),
        Movie.Example("Progress", "Your own icons", "Spinner takes the icons that move, Signs the ones of the end: good, with a warning, and with an error.",
            """
            UI.Progress(p =>
            {
                p.Spinner("🌑", "🌓", "🌕", "🌗").Signs("🌟", "🚧", "💥");
                var night = p.Add("Night", 100);
                var clouds = p.Add("Clouds", 100);
                for (int i = 0; i < 100; i++)
                {
                    Thread.Sleep(30); // your work
                    night.Advance();
                    if (i < 60) clouds.Advance();
                }

                clouds.Fail("it rains");
            });
            """,
            wait => UI.Progress(p =>
            {
                p.Spinner("🌑", "🌓", "🌕", "🌗").Signs("🌟", "🚧", "💥");
                ProgressTask night = p.Add("Night", 100), clouds = p.Add("Clouds", 100);
                for (int i = 0; i < 12; i++)
                {
                    wait(0.2);
                    night.Advance(100 / 12.0);
                    if (i < 7) clouds.Advance(100 / 12.0);
                }

                clouds.Fail("it rains");
                night.Done();
            })),
        Movie.Example("Progress", "Go through a list", "UI.Track counts for you, in foreach and in await foreach.",
            """
            string[] files = ["readme.md", "logo.png", "app.js", "site.css", "index.html"];
            foreach (var file in UI.Track("Copy", files))
            {
                Thread.Sleep(400); // your work
            }
            """,
            wait =>
            {
                string[] files = ["readme.md", "logo.png", "app.js", "site.css", "index.html"];
                foreach (string _ in UI.Track("Copy", files)) wait(0.6);
            }),
        Movie.Example("Progress", "Read a stream", "The stream counts by itself while anybody reads it.",
            """
            using var source = new MemoryStream(new byte[4_000_000]); // a file or a download
            using var stream = source.TrackRead("Download");
            var part = new byte[80_000];
            while (stream.Read(part) > 0) Thread.Sleep(50);
            """,
            wait =>
            {
                using Stream stream = new MemoryStream(new byte[4_000_000]).TrackRead("Download");
                var part = new byte[160_000];
                while (stream.Read(part) > 0) wait(0.2);
            }),
        Movie.Example("Progress", "More tasks than rows", "The window is too small for all of them: the important ones are shown and the rest is counted.",
            """
            UI.Progress(p =>
            {
                p.MaxRows(6);
                var tasks = Enumerable.Range(1, 20).Select(i => p.Add($"photo {i:00}", 10).Later()).ToList();
                foreach (var task in tasks)
                {
                    task.Start();
                    Thread.Sleep(200); // your work
                    task.Done();
                }
            });
            """,
            wait => UI.Progress(p =>
            {
                p.MaxRows(6);
                List<ProgressTask> tasks = [.. Enumerable.Range(1, 20).Select(i => p.Add($"photo {i:00}", 10).Later())];
                foreach (ProgressTask task in tasks)
                {
                    task.Start();
                    wait(0.2);
                    if (task.Name == "photo 04") task.Fail("the picture is broken");
                    else task.Done();
                }
            }), still: 0.5),
        .. WorkExamples.Progress,
        Example.Of("Progress", "Several bars", "Bars below each other, each in the color that fits.",
            () => new Stack(
                new ProgressBar("Tests   ", 100).Style(ProgressBarStyles.Success),
                new ProgressBar("Package ", 64),
                new ProgressBar("Upload  ", 12).Style(ProgressBarStyles.Error))),
        Example.Of("Progress", "Your own look", "Start from a preset and change what you want.",
            () => new ProgressBar("Upload", 45).Style(ProgressBarStyles.Line with { Tip = "►", Tone = Tone.Info })),
        .. Presets.Examples<ProgressBarStyle>("Progress", typeof(ProgressBarStyles), style => new ProgressBar("Deploying", 64).Style(style)),
    ];
}

/// <summary>Spinners: every preset moves on the website and in the showcase.</summary>
public static class SpinnerExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Movie.Example("Spinner", "While work runs", "UI.Status shows a spinner, and in the end one line with the time.",
            """
            UI.Status("Loading", () => Thread.Sleep(2000)); // your work
            """,
            wait => UI.Status("Loading", () => wait(3))),
        Movie.Example("Spinner", "Another spinner", "Every preset below can be used for a status, a progress and a list of steps.",
            """
            UI.Status("Loading", status =>
            {
                status.Spinner(SpinnerStyles.Pulse);
                Thread.Sleep(2000); // your work
            });
            """,
            wait => UI.Status("Loading", status =>
            {
                status.Spinner(SpinnerStyles.Pulse);
                wait(3);
            })),
        Movie.Example("Spinner", "Your own icons", "Write them one after the other: signs, emoji or words. How fast they change fits by itself.",
            """
            UI.Status("Turning", status =>
            {
                status.Spinner("◐", "◓", "◑", "◒");
                Thread.Sleep(2000); // your work
            });
            """,
            wait => UI.Status("Turning", status =>
            {
                status.Spinner("◐", "◓", "◑", "◒");
                wait(2);
            }), still: 0.3),
        Movie.Example("Spinner", "Your own arrows", "Four arrows turn once around.",
            """
            UI.Status("Looking for the way", status =>
            {
                status.Spinner("↑", "→", "↓", "←");
                Thread.Sleep(2000); // your work
            });
            """,
            wait => UI.Status("Looking for the way", status =>
            {
                status.Spinner("↑", "→", "↓", "←");
                wait(2);
            }), still: 0.3),
        Movie.Example("Spinner", "Emoji, also at the end", "Signs are the icons of the end: good, with a warning, and with an error. What you leave out stays as it is.",
            """
            UI.Status("Flying around the world", status =>
            {
                status.Spinner("🌍", "🌎", "🌏");
                status.Signs("🎉", "🚧", "💥");
                Thread.Sleep(2000); // your work
                status.Ok("Landed");
            });
            """,
            wait => UI.Status("Flying around the world", status =>
            {
                status.Spinner("🌍", "🌎", "🌏").Signs("🎉", "🚧", "💥");
                wait(2);
                status.Ok("Landed");
            }), still: 0.3),
        Movie.Example("Spinner", "Words", "Words stay longer than signs, so that everybody can read them. The text beside them does not move.",
            """
            UI.Status("the report", status =>
            {
                status.Spinner("Reading", "Checking", "Saving");
                Thread.Sleep(3500); // your work
            });
            """,
            wait => UI.Status("the report", status =>
            {
                status.Spinner("Reading", "Checking", "Saving");
                wait(3.5);
            }), still: 0.5),
        .. Presets.Of<SpinnerStyle>(typeof(SpinnerStyles)).Select(p => new Example
        {
            Component = "Spinner", Name = p.Name,
            Description = $"SpinnerStyles.{p.Name}",
            Build = _ => new Spinner("Loading").Style(p.Style),
            Steps = _ => Step.Round(p.Style.Interval, [.. Enumerable.Range(0, p.Style.Frames.Length).Select(i => new Spinner("Loading").Style(p.Style).ShowFrame(i))]),
            Code = $"new Spinner(\"Loading\").Style(SpinnerStyles.{p.Name}).Print();",
        }),
    ];
}

/// <summary>Status lines.</summary>
public static class StatusExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Example.Of("Status", "Say how something is", "Good, attention or bad. Each level has its own color and, in most looks, its own sign.",
            () => new Stack(
                new StatusIndicator().Success("api-1 answers in 23 ms"),
                new StatusIndicator().Warning("The certificate ends in 9 days"),
                new StatusIndicator().Error("worker-2 does not answer"))),
        Movie.Example("Status", "While work runs", "The result of the work comes back. When it throws, the line says why.",
            """
            int tables = UI.Status("Reading the database", () =>
            {
                Thread.Sleep(2000); // your work
                return 12;
            });
            """,
            wait => UI.Status("Reading the database", () =>
            {
                wait(3);
                return 12;
            })),
        Movie.Example("Status", "Several steps", "Say how each step went. A new text begins the next one.",
            """
            using var status = UI.Status("Connecting to db-1");
            Thread.Sleep(1200); // your work
            status.Ok("Connected");
            status.Text("Loading 12 tables");
            Thread.Sleep(2500);
            status.Warn("Loaded, 2 tables are empty");
            status.Text("Building the index");
            Thread.Sleep(800);
            status.Error("No room left on the disk");
            """,
            wait =>
            {
                using LiveStatus status = UI.Status("Connecting to db-1");
                wait(1.2);
                status.Ok("Connected");
                status.Text("Loading 12 tables");
                wait(2.5);
                status.Warn("Loaded, 2 tables are empty");
                status.Text("Building the index");
                wait(0.8);
                status.Error("No room left on the disk");
            }),
        .. Presets.Examples<StatusStyle>("Status", typeof(StatusStyles),
            style => new Stack(
                new StatusIndicator().Style(style).Success("Deployed"),
                new StatusIndicator().Style(style).Info("Traffic moves to the new version"),
                new StatusIndicator().Style(style).Warning("One server is slow"),
                new StatusIndicator().Style(style).Error("worker-2 does not answer"))),
    ];
}
