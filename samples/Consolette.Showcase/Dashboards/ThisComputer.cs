using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Consolette.Playground.Dashboards;

namespace Consolette.Showcase.Dashboards;

/// <summary>Reads the numbers of the computer on which the program runs, on Windows, macOS and Linux.</summary>
public sealed class ThisComputer
{
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(900);

    private Dictionary<int, TimeSpan> _work = [];
    private (long Busy, long All)[] _cores = [];
    private long _at = Stopwatch.GetTimestamp(), _received, _sent;
    private ComputerMoment? _last;

    /// <summary>A load is the work between two moments, so the first one is read here.</summary>
    public ThisComputer()
    {
        Measure();
        Thread.Sleep(100);
    }

    /// <summary>The name of the computer.</summary>
    public static string Name => Environment.MachineName;

    /// <summary>The cores, and how long the computer runs.</summary>
    public static string About => UI.Line($"{Environment.ProcessorCount} cores, up {TimeSpan.FromMinutes(Environment.TickCount64 / 60_000):duration}").PlainText;

    /// <summary>The numbers of now. Who asks again within a second gets the same ones.</summary>
    public ComputerMoment Read() => _last is not null && Stopwatch.GetElapsedTime(_at) < Pause ? _last : _last = Measure();

    private ComputerMoment Measure()
    {
        double seconds = Math.Max(0.001, Stopwatch.GetElapsedTime(_at).TotalSeconds);
        _at = Stopwatch.GetTimestamp();

        (long Busy, long All)[] cores = SystemCalls.Cores();
        double[] loads = cores.Length != _cores.Length ? [] : [.. cores.Zip(_cores, (now, before) => now.All > before.All ? 100.0 * (now.Busy - before.Busy) / (now.All - before.All) : 0)];
        _cores = cores;

        (long received, long sent) = Network();
        (double down, double up) = (Math.Max(0, received - _received) / seconds, Math.Max(0, sent - _sent) / seconds);
        (_received, _sent) = (received, sent);

        return new ComputerMoment(DateTime.Now, loads, Memory(), Disks(), down, up, Processes(seconds));
    }

    private List<ProcessRow> Processes(double seconds)
    {
        var rows = new List<ProcessRow>();
        var work = new Dictionary<int, TimeSpan>();
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    TimeSpan now = work[process.Id] = process.TotalProcessorTime;
                    double load = _work.TryGetValue(process.Id, out TimeSpan before) ? (now - before).TotalSeconds / seconds / Environment.ProcessorCount * 100 : 0;
                    rows.Add(new ProcessRow(process.ProcessName, process.Id, process.Threads.Count, process.WorkingSet64, Math.Max(0, load)));
                }
                catch (Exception e) when (e is Win32Exception or InvalidOperationException or NotSupportedException)
                {
                    // It has ended in the meantime, or it belongs to somebody else.
                }
            }
        }

        _work = work;
        return rows;
    }

    private static List<Room> Memory()
    {
        if (OperatingSystem.IsLinux())
        {
            Dictionary<string, double> sizes = File.ReadLines("/proc/meminfo").Select(line => line.Split([':', ' '], StringSplitOptions.RemoveEmptyEntries))
                .ToDictionary(words => words[0], words => double.Parse(words[1], CultureInfo.InvariantCulture) * 1024);
            double all = sizes["MemTotal"];
            return [new("Used", all - sizes["MemAvailable"], all), new("Cache", sizes["Cached"], all), new("Swap", sizes["SwapTotal"] - sizes["SwapFree"], sizes["SwapTotal"])];
        }

        double whole = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        if (OperatingSystem.IsMacOS() && SystemCalls.MacMemory() is var (used, cache)) return [new("Used", used, whole), new("Cache", cache, whole)];

        GC.Collect(0); // the number is the one of the last collection
        return [new("Used", GC.GetGCMemoryInfo().MemoryLoadBytes, whole)];
    }

    /// <summary>The large disks. Some systems show one disk several times, with the same numbers.</summary>
    private static List<Room> Disks() =>
    [
        .. DriveInfo.GetDrives()
            .Where(disk => disk is { IsReady: true, DriveType: DriveType.Fixed } && disk.TotalSize > 4e9)
            .DistinctBy(disk => (disk.TotalSize, disk.TotalFreeSpace))
            .Select(disk => new Room(Path.GetFileName(disk.Name.TrimEnd('/', '\\')) is { Length: > 0 } name ? name : disk.Name, disk.TotalSize - disk.TotalFreeSpace, disk.TotalSize)),
    ];

    private static (long Received, long Sent) Network()
    {
        IPInterfaceStatistics[] cards =
        [
            .. NetworkInterface.GetAllNetworkInterfaces()
                .Where(card => card is { OperationalStatus: OperationalStatus.Up, NetworkInterfaceType: not NetworkInterfaceType.Loopback })
                .Select(card => card.GetIPStatistics()),
        ];
        return (cards.Sum(card => card.BytesReceived), cards.Sum(card => card.BytesSent));
    }
}

/// <summary>What .NET does not tell. Every system has its own way to say it.</summary>
internal static class SystemCalls
{
    /// <summary>How long every core has worked since the start, or nothing when the system does not tell it.</summary>
    public static (long Busy, long All)[] Cores() =>
        OperatingSystem.IsLinux() ? LinuxCores(File.ReadLines("/proc/stat")) : OperatingSystem.IsMacOS() ? MacCores() : OperatingSystem.IsWindows() ? WindowsCores() : [];

    /// <summary>"cpu0 user nice system idle iowait irq …": all but idle and iowait is work.</summary>
    internal static (long Busy, long All)[] LinuxCores(IEnumerable<string> lines) =>
    [
        .. lines.Where(line => line.StartsWith("cpu", StringComparison.Ordinal) && char.IsAsciiDigit(line[3]))
            .Select(line => line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Take(8).Select(number => long.Parse(number, CultureInfo.InvariantCulture)).ToArray())
            .Select(times => (times.Sum() - times[3] - times.ElementAtOrDefault(4), times.Sum())),
    ];

    /// <summary>Four numbers for every core: user, system, idle, nice.</summary>
    private static (long Busy, long All)[] MacCores()
    {
        if (host_processor_info(mach_host_self(), 2, out uint cores, out nint data, out uint count) != 0) return [];
        var ticks = new int[count];
        Marshal.Copy(data, ticks, 0, ticks.Length);
        _ = vm_deallocate(task_self_trap(), data, (nuint)count * sizeof(int));
        return [.. ticks.Chunk(ticks.Length / (int)cores).Select(four => (four.Sum(tick => (long)(uint)tick) - (uint)four[2], four.Sum(tick => (long)(uint)tick)))];
    }

    /// <summary>The memory of programs and of the system, and the files that are kept in the rest. Counted in pages.</summary>
    public static (double Used, double Cache)? MacMemory()
    {
        var pages = new uint[38];
        int count = pages.Length;
        if (host_statistics64(mach_host_self(), 4, pages, ref count) != 0) return null;
        const int Wired = 3, Purgeable = 22, Compressed = 32, OfFiles = 34, OfPrograms = 35;
        return (((double)pages[OfPrograms] - pages[Purgeable] + pages[Wired] + pages[Compressed]) * Environment.SystemPageSize, ((double)pages[OfFiles] + pages[Purgeable]) * Environment.SystemPageSize);
    }

    /// <summary>Six numbers for every core: idle, kernel with idle, user and three others.</summary>
    private static (long Busy, long All)[] WindowsCores()
    {
        var times = new long[Environment.ProcessorCount * 6];
        return NtQuerySystemInformation(8, times, times.Length * sizeof(long), out _) != 0 ? [] : [.. times.Chunk(6).Select(six => (six[1] + six[2] - six[0], six[1] + six[2]))];
    }

    [DllImport("libSystem.dylib")] private static extern uint mach_host_self();
    [DllImport("libSystem.dylib")] private static extern uint task_self_trap();
    [DllImport("libSystem.dylib")] private static extern int host_processor_info(uint host, int kind, out uint cores, out nint data, out uint count);
    [DllImport("libSystem.dylib")] private static extern int host_statistics64(uint host, int kind, [Out] uint[] data, ref int count);
    [DllImport("libSystem.dylib")] private static extern int vm_deallocate(uint task, nint address, nuint size);
    [DllImport("ntdll.dll")] private static extern int NtQuerySystemInformation(int kind, [Out] long[] data, int size, out int used);
}
