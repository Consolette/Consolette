using System.Diagnostics;
using System.Globalization;

namespace Consolette.Benchmarks;

/// <summary>
/// How long a program works until its first output is there. Small tools run for a moment only, so this counts more than
/// the speed of the thousandth table. Every measurement is a new process, because the second output is always fast.
/// </summary>
internal static class FirstOutput
{
    private const int Times = 15;

    public static void Run(string what)
    {
        switch (what)
        {
            case "Message": UI.Say($"<b>Ready</> in <success>23 ms</>"); break;
            case "Table": UI.Table([new Server("api", 41.5), new Server("db", 77.0)]); break;
            default: throw new ArgumentException($"There is no first output \"{what}\".", nameof(what));
        }
    }

    /// <summary>The median of many starts, in milliseconds.</summary>
    public static double Measure(string what)
    {
        var times = new List<double>();
        for (int i = 0; i < Times; i++)
        {
            var start = new ProcessStartInfo("dotnet", [typeof(FirstOutput).Assembly.Location, "first", what]) { RedirectStandardOutput = true, RedirectStandardError = true };
            start.Environment["FORCE_COLOR"] = "3";
            using Process process = Process.Start(start)!;
            Task<string> output = process.StandardOutput.ReadToEndAsync();
            string said = process.StandardError.ReadToEnd();
            process.WaitForExit();
            _ = output.Result;
            times.Add(double.Parse(said, CultureInfo.InvariantCulture));
        }

        times.Sort();
        return times[times.Count / 2];
    }

    private sealed record Server(string Name, double Load);
}
