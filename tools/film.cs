#:project ../src/Consolette/Consolette.csproj
#:property PublishAot=false

// Films the programs to copy, for their pages: samples/Programs/chat.cs becomes docs/images/programs/chat.svg.
//   dotnet run tools/film.cs              all of them, that takes about 20 seconds
//   dotnet run tools/film.cs chat logs    only these
// Nothing is played by hand here: every program really runs, in a terminal in memory, with the keys below. So a film never shows
// something that the program cannot do. A test compares it with the program and says when it is old.

using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using Consolette;

UI.CatchErrors();
string root = Path.GetFullPath(Path.Combine(AppContext.GetData("EntryPointFileDirectoryPath") as string ?? ".", ".."));
string world = Directory.CreateTempSubdirectory("consolette-films-").FullName;
Environment.SetEnvironmentVariable("XDG_DATA_HOME", Path.Combine(world, "data")); // the texts that somebody has sent before
Environment.CurrentDirectory = world;

Scene[] scenes =
[
    new("chat", "A chat with an AI model", [], keys => keys
        .Wait(1).Type("Which city has the most orders?").Enter().Wait(3).Type("/copy").Enter().Wait(1).Escape()),
    new("dashboard", "A dashboard with numbers that move", [], keys => keys
        .Wait(4).Down(2).Wait(1).Enter().Wait(1.5).Enter().Wait(3).Type("q")),
    new("setup", "Settings, page by page", [], keys => keys
        .Wait(1).Type("Tea and more").Enter().Wait(0.5).Down().Enter().Wait(0.6).Type("4100").Enter().Wait(0.4).Enter().Wait(0.6)
        .Down().Enter().Wait(0.5).Enter().Type("sesame").Enter().Wait(1).Enter()),
    new("deploy", "A program goes online, step by step", ["--practice"], keys => keys.Wait(1).Enter()),
    new("logs", "A log that grows", [Path.Combine(world, "shop.log")], keys => keys
        .Wait(3).Type("/err").Wait(1.5).Enter().Wait(3).Escape().Wait(0.5).Escape().Wait(3).Type("q")),
];

foreach (string name in args)
{
    if (scenes.All(scene => scene.Name != name)) throw new ArgumentException($"There is no program {name}");
}

new Thread(WriteLog) { IsBackground = true }.Start();
Parallel.ForEach(scenes.Where(scene => args.Length == 0 || args.Contains(scene.Name)), Take);
Directory.Delete(world, recursive: true);

void Take(Scene scene)
{
    string source = Path.Combine(root, "samples", "Programs", scene.Name + ".cs"), folder = Path.Combine(world, scene.Name);
    using (Process build = Process.Start(new ProcessStartInfo("dotnet", ["build", source, "-c", "Release", "-o", folder, "-v", "q", "--nologo"]) { WorkingDirectory = root, RedirectStandardOutput = true })!)
    {
        string said = build.StandardOutput.ReadToEnd();
        build.WaitForExit();
        if (build.ExitCode != 0) throw new InvalidOperationException($"{scene.Name}.cs does not compile:\n{said}");
    }

    MethodInfo program = Assembly.LoadFrom(Path.Combine(folder, scene.Name + ".dll")).EntryPoint!;
    using IDisposable theme = ThemeManager.Use(UiThemes.Aurora);
    Film film = UI.Film(() => program.Invoke(null, [scene.Words]), scene.Keys, width: 92, height: 26);
    string svg = film.ToSvg(scene.Title), mark = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(source)))[..16];
    string file = Path.Combine(root, "docs", "images", "programs", scene.Name + ".svg");
    Directory.CreateDirectory(Path.GetDirectoryName(file)!);
    File.WriteAllText(file, $"{svg.TrimEnd()}\n<!-- {scene.Name}.cs {mark} -->\n");
    UI.Ok($"{scene.Name}.svg plays {film.Length.TotalSeconds:0.0} s and has {new FileInfo(file).Length:bytes}");
}

// The log of a shop, with something new every moment.
void WriteLog()
{
    string[] news =
    [
        "INF] Order {0} for London, 3 items", "INF] Paid order {0} in 212 ms", "DBG] Cart of guest {0} is empty", "INF] Order {0} for Leeds, 1 item",
        "WRN] The bank is slow, pay {0} again in 2 s", "INF] Sent order {0} to Durham",
        "ERR] Pay {0} failed\nBankException: no answer after 10 s\n   at Shop.Pay.Ask(Order order) in Pay.cs:line 41\n   at Shop.Cart.Close() in Cart.cs:line 88",
    ];
    using var log = new StreamWriter(File.Open(Path.Combine(world, "shop.log"), FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)) { AutoFlush = true };
    for (int i = 0; ; i++)
    {
        log.WriteLine($"{new DateTime(2026, 12, 31, 14, 5, 0).AddSeconds(i * 3):yyyy-MM-dd HH:mm:ss} [{string.Format(news[i % news.Length], 1041 + i / 2)}");
        if (i > 24) Thread.Sleep(600);
    }
}

internal sealed record Scene(string Name, string Title, string[] Words, Action<UiKeys> Keys);
