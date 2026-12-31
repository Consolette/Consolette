#:package Consolette@*

// Puts a program online, step by step. When a step fails or you press Ctrl+C, the old version is online again.
//   dotnet run deploy.cs --practice                  shows every step and changes nothing
//   dotnet run deploy.cs https://shop.example.com    does it, and this page has to answer at the end

using Consolette;

const string project = "src/Shop"; // the folder with your project

return UI.App("deploy", "Puts a program online, step by step")
    .Argument("page", "The page that has to answer at the end", "https://example.com")
    .Flag("practice", "Shows every step and changes nothing")
    .Do(Deploy)
    .Run(args);

int Deploy(string page, bool practice)
{
    string place = UI.Select("Where to?", ["staging", "production"]);
    if (place == "production" && !UI.Confirm("Everybody will see it. Go on?", mustType: place)) return 1;
    string online = $"online/{place}", next = online + ".next", before = online + ".before";

    bool ok = new TaskList()
        .Group("Check", check => check.Together()
            .Add("Everything is committed", step =>
            {
                if (Run(step, "git", "status", "--porcelain").Length > 0) step.Warn("not all of it");
            })
            .Add("Tests", step => Run(step, "dotnet", "test")))
        .Add("Build", step => Run(step, "dotnet", "publish", project, "--output", next))
        .Add("Switch over", step =>
        {
            step.Log($"{next} becomes {online}");
            Move(online, before);
            Move(next, online);
        })
        .Undo(() =>
        {
            Move(online, next);
            Move(before, online);
        })
        .Add("The page answers", Ask).Retry(4, wait: TimeSpan.FromSeconds(2))
        .Run();

    if (ok) UI.Ok(practice ? "That was practice, nothing has changed" : $"{place} has the new version");
    return ok ? 0 : 1;

    // Runs another program. Its last lines stand below the step, and all of them when it fails.
    string Run(TaskStep step, string program, params string[] words)
    {
        if (!practice) return step.Run(program, words).Output;
        step.Log($"{program} {string.Join(' ', words)}");
        Thread.Sleep(1200);
        return "";
    }

    // Gives a folder another name. A folder that has this name already is deleted.
    void Move(string from, string to)
    {
        if (practice) Thread.Sleep(600);
        if (practice || !Directory.Exists(from)) return;
        if (Directory.Exists(to)) Directory.Delete(to, recursive: true);
        Directory.Move(from, to);
    }

    async Task Ask(TaskStep step)
    {
        step.Log(page);
        if (practice) Thread.Sleep(1200);
        else using (var web = new HttpClient()) await web.GetStringAsync(page, step.Token);
    }
}
