using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Consolette;

/// <summary>
/// Reads both outputs of a program on threads of its own. The pool has only one for every processor, and while the program needs them all no line would come.
/// </summary>
internal sealed partial class ProgramReader
{
    /// <summary>Two pipes never hold more.</summary>
    private const int Most = 2 * 64 * 1024;

    private readonly Lock _gate = new();
    private readonly ProgramPipe[] _pipes;
    private readonly bool _looks; // one thread waits for both, and everybody can look into them
    private readonly TaskCompletionSource _over = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _open;

    /// <summary>Begins to read. The streams belong to it.</summary>
    /// <param name="program">The program, which has just begun.</param>
    /// <param name="output">Gets its normal output.</param>
    /// <param name="errors">Gets its error output.</param>
    public ProgramReader(Process program, LineCutter output, LineCutter errors)
    {
        _pipes = [new ProgramPipe(program.StandardOutput.BaseStream, output), new ProgramPipe(program.StandardError.BaseStream, errors)];
        _open = _pipes.Length;
        _looks = !OperatingSystem.IsWindows() && _pipes[0].Handle is not null && _pipes[1].Handle is not null;
        if (_looks) Begin(ListenToBoth);
        else foreach (ProgramPipe pipe in _pipes) Begin(() => ListenTo(pipe));
    }

    /// <summary>Completes when nobody can write any more and everything is read.</summary>
    public Task Over => _over.Task;

    /// <summary>
    /// Reads everything that is in the pipes at this moment. When a program has ended, that is all it has written, however busy the computer is.
    /// </summary>
    public async Task ReadNow()
    {
        if (OperatingSystem.IsWindows()) foreach (ProgramPipe pipe in _pipes) await pipe.ReadNow().ConfigureAwait(false);
        else if (_looks) for (int left = Most; left > 0 && ReadOnce() is > 0 and int count;) left -= count; // a server that was left behind can write for ever
    }

    private static void Begin(ThreadStart work) => new Thread(work, 256 * 1024) { IsBackground = true, Name = "Consolette output" }.Start();

    private void ListenTo(ProgramPipe pipe)
    {
        pipe.Listen();
        if (Interlocked.Decrement(ref _open) == 0) _over.TrySetResult();
    }

    private unsafe void ListenToBoth()
    {
        Look* looks = stackalloc Look[2];
        while (!_over.Task.IsCompleted)
        {
            (looks[0], looks[1]) = (new Look(_pipes[0]), new Look(_pipes[1]));
            _ = poll(looks, 2, -1);
            ReadOnce();
        }

        foreach (ProgramPipe pipe in _pipes) pipe.Close(); // not earlier, or this thread could wait for something else that got the same number
    }

    /// <summary>
    /// Reads one piece of each pipe that has something. The lock holds until its lines are handed on, so whoever has it next finds everything either in the
    /// pipe or done.
    /// </summary>
    /// <returns>The number of bytes, also more than 0 at the end of a pipe.</returns>
    private unsafe int ReadOnce()
    {
        lock (_gate)
        {
            int all = 0;
            foreach (ProgramPipe pipe in _pipes)
            {
                var look = new Look(pipe);
                if (pipe.IsOver || poll(&look, 1, 0) <= 0) continue;
                all += Math.Max(1, pipe.Read());
                if (pipe.IsOver && --_open == 0) _over.TrySetResult();
            }

            return all;
        }
    }

    /// <summary>What the system is asked for one pipe, "pollfd". It leaves out one with the number -1.</summary>
    [StructLayout(LayoutKind.Sequential)]
    private struct Look(ProgramPipe pipe)
    {
        public int Number = pipe.IsOver ? -1 : (int)pipe.Handle!.DangerousGetHandle();
        public short Wanted = 1; // something to read. That it is closed is always told
        public short Found;
    }

    [LibraryImport("libc")]
    private static unsafe partial int poll(Look* looks, nuint count, int milliseconds);
}
