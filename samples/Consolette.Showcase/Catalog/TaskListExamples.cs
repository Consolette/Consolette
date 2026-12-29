namespace Consolette.Showcase.Catalog;

/// <summary>Lists of steps.</summary>
public static class TaskListExamples
{
    public static IReadOnlyList<Example> All { get; } =
    [
        Movie.Example("TaskList", "Run some steps", "Each step shows if it waits, runs or is done, and how long it took. The text beside it is the last thing that the step said.",
            """
            bool ok = new TaskList()
                .Add("Restore", step => { step.Text("184 packages"); Thread.Sleep(900); })
                .Add("Build", step => { step.Text("12 projects"); Thread.Sleep(2400); })
                .Add("Sign", step => step.Skip("no certificate"))
                .Add("Publish", () => Thread.Sleep(1200))
                .Run();
            """,
            wait => new TaskList()
                .Add("Restore", step => { step.Text("184 packages"); wait(0.8); })
                .Add("Build", step => { step.Text("12 projects"); wait(2.4); })
                .Add("Sign", step => step.Skip("no certificate"))
                .Add("Publish", () => wait(1.2))
                .Run()),
        Movie.Example("TaskList", "When a step fails", "The error stands below the step. The steps after it do not run. Retry tries a step again before that.",
            """
            new TaskList()
                .Add("Build", () => Thread.Sleep(900))
                .Add("Upload", async step =>
                {
                    step.Text("app.zip");
                    await Task.Delay(600);
                    throw new IOException("the server closed the connection");
                })
                .Retry(1)
                .Add("Restart the server", () => Thread.Sleep(500))
                .Run();
            """,
            wait => new TaskList()
                .Add("Build", () => wait(0.8))
                .Add("Upload", step =>
                {
                    step.Text("app.zip");
                    wait(0.8);
                    throw new IOException("the server closed the connection");
                })
                .Retry(1)
                .Add("Restart the server", () => { })
                .Run(), still: 1),
        Movie.Example("TaskList", "Your own icons", "Spinner takes the icons of the step that runs, Signs the ones of the end: good, with a warning, and with an error.",
            """
            new TaskList()
                .Spinner("🌱", "🌿", "🌳").Signs("🍎", "🐛", "🍂")
                .Add("Water the trees", () => Thread.Sleep(900))
                .Add("Look at the leaves", step => { Thread.Sleep(900); step.Warn("2 have holes"); })
                .Add("Pick the apples", () => Thread.Sleep(900))
                .Run();
            """,
            wait => new TaskList()
                .Spinner("🌱", "🌿", "🌳").Signs("🍎", "🐛", "🍂")
                .Add("Water the trees", () => wait(0.8))
                .Add("Look at the leaves", step =>
                {
                    wait(0.8);
                    step.Warn("2 have holes");
                })
                .Add("Pick the apples", () => wait(0.8))
                .Run()),
        .. WorkExamples.Steps,
        Example.Of("TaskList", "Steps at the same time", "A group is a step made of steps. With Together they run at the same time, here at most 3 of them.",
            () => new TaskList()
                .Add("Build", WorkState.Done, 8.4, "12 projects")
                .Group("Test", WorkState.Running, 14, g => g
                    .Add("Unit", WorkState.Done, 3.1, "421 passed")
                    .Add("Browser", WorkState.Running, 14, "login page, 12 of 40")
                    .Add("Load", WorkState.Running, 14, "2,000 users"))
                .Add("Publish", WorkState.Waiting),
            code: """
                new TaskList()
                    .Add("Build", step => Build(step))
                    .Group("Test", g => g.Together(3)
                        .Add("Unit", step => Test(step, "421 passed"))
                        .Add("Browser", step => Test(step, "login page, 12 of 40"))
                        .Add("Load", step => Test(step, "2,000 users")))
                    .Add("Publish", () => Thread.Sleep(100))
                    .Run();

                static void Build(TaskStep step) => step.Text("12 projects");

                static async Task Test(TaskStep step, string text)
                {
                    step.Text(text);
                    await Task.Delay(500, step.Token); // the token stops it when the list is cancelled
                }
                """).Moves(SpinnerStyles.Dots),
        Example.Of("TaskList", "A list that does not run", "Show how something went that ran somewhere else.",
            () => new TaskList()
                .Title("Deployment 4711")
                .Add("Build", WorkState.Done, 82, "12 projects")
                .Add("Test", WorkState.Warning, 134, "1 test is slow")
                .Add("Upload", WorkState.Failed, 3.4, "the server closed the connection")
                .Add("Restart", WorkState.Stopped)),
        Example.Of("TaskList", "Beside other things", "It is a component like the others, so it can stand in a pane or beside a table.",
            () => new TaskList()
                .Add("Order", WorkState.Done, 0, "Monday")
                .Add("Packed", WorkState.Done, 0, "Tuesday")
                .Add("On its way", WorkState.Running, 0, "Vienna")
                .Add("Delivered", WorkState.Waiting)
                .Style(TaskListStyles.Tree)
                .InPane("Parcel 4711")).Moves(TaskListStyles.Tree.Spinner),
        .. Presets.Examples<TaskListStyle>("TaskList", typeof(TaskListStyles), style => new TaskList()
            .Add("Restore", WorkState.Done, 1.2, "184 packages")
            .Add("Build", WorkState.Warning, 8.4, "2 warnings")
            .Group("Test", WorkState.Running, 14, g => g
                .Add("Unit", WorkState.Done, 3.1, "421 passed")
                .Add("Browser", WorkState.Running, 14, "12 of 40"))
            .Add("Sign", WorkState.Skipped, 0, "no certificate")
            .Add("Publish", WorkState.Waiting)
            .Style(style))
            .Zip(Presets.Of<TaskListStyle>(typeof(TaskListStyles)), (example, look) => look.Style.Running.Length == 0 ? example.Moves(look.Style.Spinner) : example),
    ];
}
