using System.Diagnostics;
using System.IO.Pipes;
using System.Runtime.InteropServices;

namespace Consolette;

/// <summary>One output of a program.</summary>
internal sealed partial class ProgramPipe(Stream from, LineCutter lines)
{
    /// <summary>When the read cannot be stopped for so long, this system does not know how.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly byte[] _piece = new byte[8192];
    private readonly Lock _gate = new();
    private TaskCompletionSource? _wanted; // somebody waits until everything is read that is there now
    private nint _reader; // the thread that listens, on Windows
    private bool _waits; // it is in a read that can take for ever

    /// <summary>What the system calls it. Null when nobody can look into it.</summary>
    public SafeHandle? Handle { get; } = from switch
    {
        PipeStream pipe when !OperatingSystem.IsWindows() || !pipe.IsAsync => pipe.SafePipeHandle,
        FileStream { IsAsync: false } file => file.SafeFileHandle,
        _ => null,
    };

    /// <summary>Nobody can write into it any more, and everything is read.</summary>
    public bool IsOver { get; private set; }

    /// <summary>Waits for the next piece and hands its lines on.</summary>
    /// <returns>The number of its bytes, 0 at the end and -1 when <see cref="ReadNow"/> does not let it wait.</returns>
    public int Read(int most = int.MaxValue)
    {
        int count = 0;
        try
        {
            count = from.Read(_piece, 0, Math.Min(most, _piece.Length));
        }
        catch (OperationCanceledException)
        {
            count = -1;
        }
        catch (IOException)
        {
            // The program was ended.
        }

        lock (_gate) _waits = false;
        if (count > 0) lines.Add(_piece.AsSpan(0, count));
        if (count != 0) return count;
        lines.End();
        lock (_gate) IsOver = true; // not earlier: the last line belongs to it
        return 0;
    }

    /// <summary>
    /// Reads until the end and keeps its thread. Windows cannot wait for a pipe without reading it, and nobody can look into one while somebody reads. So
    /// who wants everything that is there wakes this thread up, and then it looks.
    /// </summary>
    public void Listen()
    {
        if (OperatingSystem.IsWindows() && Handle is not null) _reader = OpenThread(1, 0, GetCurrentThreadId()); // "terminate" is the right that is needed to stop a read
        while (!IsOver)
        {
            TaskCompletionSource? wanted;
            lock (_gate)
            {
                (wanted, _wanted) = (_wanted, null);
                _waits = wanted is null;
            }

            if (wanted is null) Read();
            else
            {
                for (int left = There(); left > 0 && !IsOver;) left -= Read(left);
                wanted.SetResult();
            }
        }

        lock (_gate)
        {
            _wanted?.SetResult();
            if (_reader != 0) _ = CloseHandle(_reader);
            _reader = 0;
        }

        Close();
    }

    /// <summary>Completes when the thread that listens has read everything that is there at this moment.</summary>
    public async Task ReadNow()
    {
        if (Handle is null) return;
        long began = Stopwatch.GetTimestamp();
        var read = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
        {
            if (IsOver) return;
            _wanted = read; // on a busy computer its thread may not have begun. Then this is the first thing that it does
        }

        while (!read.Task.IsCompleted && Stopwatch.GetElapsedTime(began) < Patience)
        {
            // Without the lock this could stop something that a line does. A read that begins only now is not stopped, so it is tried again.
            lock (_gate)
            {
                if (_waits && _reader != 0) _ = CancelSynchronousIo(_reader);
            }

            await Task.WhenAny(read.Task, Task.Delay(5)).ConfigureAwait(false);
        }
    }

    public void Close() => from.Dispose();

    /// <summary>So many bytes are there. One when it is over, so that its end is read.</summary>
    private int There() => PeekNamedPipe(Handle!, 0, 0, 0, out uint count, 0) != 0 ? (int)count : 1;

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();

    [LibraryImport("kernel32.dll")]
    private static partial nint OpenThread(uint access, int inherits, uint thread);

    [LibraryImport("kernel32.dll")]
    private static partial int CancelSynchronousIo(nint thread);

    [LibraryImport("kernel32.dll")]
    private static partial int PeekNamedPipe(SafeHandle pipe, nint buffer, uint size, nint read, out uint there, nint left);

    [LibraryImport("kernel32.dll")]
    private static partial int CloseHandle(nint handle);
}
