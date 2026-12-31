using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Consolette;

/// <summary>
/// A program on Windows with everything that it starts. Unlike elsewhere nobody can ask a program there to end, and what it has started goes on without
/// it. In a job they all end together, also when this program itself is killed: the system then closes the job.
/// </summary>
internal sealed unsafe partial class WindowsJob : IDisposable
{
    private const uint EndsWithTheJob = 0x2000, MayLeave = 0x800;

    private readonly nint _job;

    private WindowsJob(nint job) => _job = job;

    /// <summary>Puts a program that has just begun into a job. Null when this Windows does not allow it.</summary>
    public static WindowsJob? For(Process program)
    {
        nint made = CreateJobObject(0, 0);
        if (made == 0) return null;
        var job = new WindowsJob(made);
        try
        {
            if (job.Limit(EndsWithTheJob | MayLeave) && AssignProcessToJobObject(made, program.SafeHandle) != 0) return job;
        }
        catch (InvalidOperationException)
        {
            // It has ended already.
        }

        job.Dispose();
        return null;
    }

    /// <summary>Ends all programs in it.</summary>
    public bool End() => TerminateJobObject(_job, 1) != 0;

    /// <summary>The program has ended by itself. What it left behind, for example a server, goes on.</summary>
    public void LetGo() => Limit(MayLeave);

    /// <summary>Programs that are still in it end now, unless <see cref="LetGo"/> was called.</summary>
    public void Dispose() => _ = CloseHandle(_job);

    private bool Limit(uint flags)
    {
        var limits = new Limits { Flags = flags };
        return SetInformationJobObject(_job, 9, &limits, (uint)sizeof(Limits)) != 0; // JobObjectExtendedLimitInformation
    }

    /// <summary>JOBOBJECT_EXTENDED_LIMIT_INFORMATION. Only the flags are used, the rest makes it as long as the system wants it.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Limits
    {
        public long ProcessTime, JobTime;
        public uint Flags;
        public nuint LeastMemory, MostMemory;
        public uint Processes;
        public nuint Processors;
        public uint Priority, Scheduling;
        public fixed ulong Counters[6];
        public nuint ProcessMemory, JobMemory, ProcessPeak, JobPeak;
    }

    [LibraryImport("kernel32.dll", EntryPoint = "CreateJobObjectW")]
    private static partial nint CreateJobObject(nint security, nint name);

    [LibraryImport("kernel32.dll")]
    private static partial int SetInformationJobObject(nint job, int kind, Limits* limits, uint size);

    [LibraryImport("kernel32.dll")]
    private static partial int AssignProcessToJobObject(nint job, Microsoft.Win32.SafeHandles.SafeProcessHandle process);

    [LibraryImport("kernel32.dll")]
    private static partial int TerminateJobObject(nint job, uint code);

    [LibraryImport("kernel32.dll")]
    private static partial int CloseHandle(nint handle);
}
