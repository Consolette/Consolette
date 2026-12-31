// The examples in the comments of the library use names of the program around them, such as "tasks" and "Save". Here are things
// with these names, so that check_code.py can compile the examples: then every call in them exists and takes what it gets.
using Consolette;

public sealed record User(string Name, int Age, string Role);

public sealed record Money(decimal Amount, string Currency)
{
    public static Money Parse(string text) => new(decimal.Parse(text.Split(' ')[0]), text.Split(' ')[1]);
}

public class StandIns
{
    protected static (string Name, bool IsDone)[] tasks = [("Tests", true)];
    protected static (string Topic, string Title)[] articles = [("Travel", "Leeds by train")];
    protected static (string Name, double Sales)[] months = [("January", 41.5)];
    protected static (DateOnly Date, string Text)[] commits = [(new(2026, 5, 4), "docs: add a map")];
    protected static double[] cpu = [12, 40], memory = [50, 51];
    protected static byte[] file = [1, 2, 3];
    protected static decimal price = 12.5m;
    protected static bool changed = true;
    protected static UiComponent list = "list", counter = "counter", serverTable = "servers", loadChart = "load";
    protected static UiScreen screen = null!;

    protected static UiComponent Page(string text = "") => text;
    protected static UiComponent Picture() => "picture";
    protected static UiComponent Load() => "loaded";
    protected static Task<string> Load(CancellationToken stop) => Task.FromResult("loaded");
    protected static void Reload() { }
    protected static void Save() { }
    protected static void Open() { }
    protected static void Open(object what) { }
    protected static void Restart(object what) { }
    protected static void Remove(object what) { }
    protected static void Build() { }
    protected static void Create(string name, string kind) { }
}
