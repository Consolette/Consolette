using static Consolette.Playground.Options;

namespace Consolette.Playground;

public static partial class Playbook
{
    private static Play[] Work =>
    [
        Play.Film("Progress", (k, time) => UI.Progress(p =>
            {
                if (k.Changed("Style")) p.Style(k.Pick<ProgressBarStyle>("Style"));
                if (k.Changed("Icons")) p.Spinner(k.Pick<string[]>("Icons"));
                if (k.Changed("At the end")) p.Signs(k.Pick<string[]>("At the end"));
                if (k.On("Sizes and speed")) p.Columns(c => c.Spinner().Name().Bar().Bytes().Speed().TimeLeft());
                if (k.On("Total")) p.Total();
                var video = p.Add(k.Text("Name"), 9_000_000);
                var sound = p.Add("sound.wav", 2_400_000);
                if (k.On("Without an end")) p.Add("Building the index");
                for (int i = 0; i < 30; i++)
                {
                    time.Sleep(k.Number("Milliseconds")); // your work
                    video.Advance(300_000);
                    sound.Advance(80_000);
                    if (k.On("An error")) if (i == 14) sound.Fail("the server closed the connection");
                }
            }))
            .Choice("Style", Looks<ProgressBarStyle>(typeof(ProgressBarStyles)))
            .Choice("Icons", Icons)
            .Choice("At the end", EndIcons.All)
            .Text("Name", "video.mp4")
            .Toggle("Sizes and speed")
            .Toggle("Total")
            .Toggle("Without an end")
            .Toggle("An error")
            .Number("Milliseconds", 20, 200, 80, step: 20),

        Play.Film("Spinner", (k, time) => UI.Status(k.Text("Text"), status =>
            {
                if (k.Changed("Style")) status.Spinner(k.Pick<SpinnerStyle>("Style"));
                if (k.Changed("Icons")) status.Spinner(k.Pick<string[]>("Icons"));
                if (k.Changed("At the end")) status.Signs(k.Pick<string[]>("At the end"));
                if (k.On("Time")) status.ShowTime();
                time.Sleep(k.Number("Milliseconds")); // your work
                if (k.On("With a warning")) status.Warn("Loaded, but slowly");
            }))
            .Choice("Style", Looks<SpinnerStyle>(typeof(SpinnerStyles)))
            .Choice("Icons", Icons)
            .Choice("At the end", EndIcons.All)
            .Text("Text", "Loading")
            .Toggle("Time")
            .Toggle("With a warning")
            .Number("Milliseconds", 1000, 6000, 3000, step: 500),

        Play.Film("Skeleton", (k, time) => UI.Live(live =>
            {
                live.Show(new Skeleton(k.Number("Rows")).Style(k.Pick<SkeletonStyle>("Style")).InPane("Report"));
                time.Sleep(k.Number("Milliseconds")); // your work
                live.Show(UI.Markup("<b>12</> orders today").InPane("Report"));
            }))
            .Choice("Style", Looks<SkeletonStyle>(typeof(SkeletonStyles)))
            .Number("Rows", 1, 10, 4)
            .Number("Milliseconds", 1000, 6000, 3000, step: 500),

        Play.Of("Status", k => new StatusIndicator(k.Text("Text"), k.Pick<StatusLevel>("Level")))
            .Choice("Style", Looks<StatusStyle>(typeof(StatusStyles)), (s, style) => s.Style(style))
            .Choice("Level", Every<StatusLevel>(), "Success")
            .Text("Text", "api-1 answers in 23 ms")
            .Text("Sign", "", (s, sign) => s.Symbol(sign)),

        Play.Film("TimeCounter", (k, time) => UI.Time(k.Text("Text"), counter =>
            {
                if (k.Changed("Style")) counter.Style(k.Pick<TimeCounterStyle>("Style"));
                if (k.On("Count down")) counter.Down(TimeSpan.FromSeconds(10));
                if (k.On("Tenths")) counter.Tenths();
                time.Sleep(k.Number("Milliseconds")); // your work
                if (k.On("Laps")) counter.Lap("Restore");
                time.Sleep(k.Number("Milliseconds"));
                if (k.On("Laps")) counter.Lap("Compile");
            }))
            .Choice("Style", Looks<TimeCounterStyle>(typeof(TimeCounterStyles)))
            .Text("Text", "Build")
            .Toggle("Count down")
            .Toggle("Tenths")
            .Toggle("Laps")
            .Number("Milliseconds", 500, 5000, 2500, step: 500),

        Play.Of("Steps", k => new Steps("Order", "Payment", "Packing", "Delivery").Current(k.Number("Step")))
            .Choice("Style", Looks<StepsStyle>(typeof(StepsStyles)), (s, style) => s.Style(style))
            .Number("Step", 0, 4, 2)
            .Toggle("Payment failed", s => s.Failed("Payment"))
            .Toggle("No packing", s => s.Skipped("Packing"))
            .Text("Title", "", (s, title) => s.Title(title))
            .Number("Width", 10, 100, (s, columns) => s.Width(columns), step: 5),

        Play.Film("TaskList", (k, time) =>
            {
                var tasks = new TaskList()
                    .Add("Restore", async step => { step.Text("184 packages"); await time.Delay(700); })
                    .Add("Build", async step => { step.Text("12 projects"); await time.Delay(k.Number("Milliseconds")); });
                if (k.On("Something fails")) tasks.Add("Test", async step => { await time.Delay(600); step.Fail("2 of 421 tests are red"); });
                if (k.On("Keep going")) tasks.KeepGoing();
                tasks.Add("Sign", step => { step.Skip("no certificate"); return Task.CompletedTask; });
                tasks.Add(k.Text("Last"), async step => await time.Delay(900));
                if (k.Changed("Style")) tasks.Style(k.Pick<TaskListStyle>("Style"));
                if (k.Changed("Icons")) tasks.Spinner(k.Pick<string[]>("Icons"));
                if (k.Changed("At the end")) tasks.Signs(k.Pick<string[]>("At the end"));
                tasks.Run();
            })
            .Choice("Style", Looks<TaskListStyle>(typeof(TaskListStyles)))
            .Choice("Icons", Icons)
            .Choice("At the end", EndIcons.All)
            .Text("Last", "Publish")
            .Toggle("Something fails")
            .Toggle("Keep going")
            .Number("Milliseconds", 200, 4000, 1800, step: 200),

        Play.Of("Log", k => new LogView(k.Number("Rows"))
                .Add(LogKind.Info, "Server started", new(2026, 5, 4, 9, 12, 7), "Web", ("port", 5000))
                .Add(LogKind.Debug, "Reading the new orders", new(2026, 5, 4, 9, 12, 8), "Orders")
                .Add(LogKind.Success, "Saved", new(2026, 5, 4, 9, 12, 8), "Orders", ("id", 4711), ("total", 19.9))
                .Add(LogKind.Warning, "The bank answers slowly", new(2026, 5, 4, 9, 12, 20), "Payment", ("seconds", 12.4))
                .Add(k.Pick<LogKind>("Level"), k.Text("Text"), new(2026, 5, 4, 9, 12, 21), "Orders", ("id", 4712)))
            .Choice("Style", Looks<LogStyle>(typeof(LogStyles)), (l, style) => l.Style(style))
            .Choice("Level", Every<LogKind>(), "Error")
            .Text("Text", "Order 4712 was not saved")
            .Number("Rows", 1, 5, 5)
            .Toggle("Values in color", l => l.Highlight())
            .Text("Title", "", (l, title) => l.Title(title)),
    ];
}
