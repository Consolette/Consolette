using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;

// "first <what>" is one program with one output: it writes to the error stream how many milliseconds that took.
if (args is ["first", var what])
{
    long begin = Stopwatch.GetTimestamp();
    Consolette.Benchmarks.FirstOutput.Run(what);
    Console.Error.WriteLine(Stopwatch.GetElapsedTime(begin).TotalMilliseconds.ToString(CultureInfo.InvariantCulture));
    return;
}

// "quick" gives the numbers for the README in a few seconds, everything else goes to BenchmarkDotNet.
if (args is not ["quick", ..])
{
    BenchmarkSwitcher.FromAssembly(typeof(Consolette.Benchmarks.Benchmarks).Assembly).Run(args);
    return;
}

var all = new Consolette.Benchmarks.Benchmarks();
var results = new Dictionary<string, (double Time, double Memory)>();
foreach (MethodInfo method in all.GetType().GetMethods().Where(m => m.GetCustomAttribute<BenchmarkAttribute>() is not null))
{
    Func<object?> run = method.ReturnType == typeof(string) ? method.CreateDelegate<Func<string>>(all) : () => method.Invoke(all, null);
    var warm = Stopwatch.StartNew();
    while (warm.ElapsedMilliseconds < 600) run(); // long enough for the last step of the compiler
    var times = new List<double>();
    long before = GC.GetAllocatedBytesForCurrentThread();
    var clock = Stopwatch.StartNew();
    while (clock.ElapsedMilliseconds < 500 || times.Count < 20)
    {
        long start = Stopwatch.GetTimestamp();
        run();
        times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    double memory = (GC.GetAllocatedBytesForCurrentThread() - before) / (double)times.Count / 1024;
    times.Sort();
    results[method.Name] = (times[times.Count / 2], memory);
}

static string Time(double ms) => ms < 0.1 ? (ms * 1000).ToString("0.0", CultureInfo.InvariantCulture) + " µs" : ms.ToString("0.00", CultureInfo.InvariantCulture) + " ms";
static string Size(double kb) => kb < 1024 ? kb.ToString("0", CultureInfo.InvariantCulture) + " KB" : (kb / 1024).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
Console.WriteLine("| | Time | Memory |");
Console.WriteLine("|---|---|---|");
foreach ((string name, (double time, double memory)) in results) Console.WriteLine($"| {name} | {Time(time)} | {Size(memory)} |");
foreach (string first in new[] { "Message", "Table" })
    Console.WriteLine($"| First output of a program: {first.ToLowerInvariant()} | {Time(Consolette.Benchmarks.FirstOutput.Measure(first))} | |");
