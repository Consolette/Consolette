using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Consolette;

/// <summary>
/// A file that only grows. Every write goes behind the last one in one step, so several logs and several programs can write into the same
/// file, and no line is lost. .NET alone cannot do that: it looks for the end first and writes then.
/// </summary>
internal abstract partial class AppendFile : IDisposable
{
    /// <summary>Opens the file, and makes it and its folder when they are missing.</summary>
    public static AppendFile Open(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        // .NET opens it in both cases, because its errors say what is wrong.
        var file = new FileStream(path, new FileStreamOptions { Mode = FileMode.OpenOrCreate, Access = FileAccess.Write, Share = FileShare.ReadWrite | FileShare.Delete, BufferSize = 0 });
        if (OperatingSystem.IsWindows()) return new Locked(file);
        file.Dispose();
        return new Unix(path);
    }

    /// <summary>Writes these bytes behind everything that is in the file now. The system gets them at once, so a program that is stopped loses nothing.</summary>
    public abstract void Write(ReadOnlySpan<byte> bytes);

    public abstract void Dispose();

    /// <summary>The system itself puts every write at the end (O_APPEND).</summary>
    private sealed partial class Unix : AppendFile
    {
        private const int Interrupted = 4; // EINTR

        private readonly int _number;
        private nint _file;

        public Unix(string path)
        {
            _file = OpenStream(path, "ae"); // a: always at the end, e: programs that this one starts do not get the file
            if (_file == 0) throw Problem(Marshal.GetLastPInvokeError());
            _number = NumberOf(_file);
        }

        public override void Write(ReadOnlySpan<byte> bytes)
        {
            ObjectDisposedException.ThrowIf(_file == 0, this);
            while (bytes.Length > 0)
            {
                nint written = Write(_number, bytes, bytes.Length);
                if (written > 0) bytes = bytes[(int)written..];
                else if (Marshal.GetLastPInvokeError() is var error && (written == 0 || error != Interrupted)) throw Problem(error);
            }
        }

        public override void Dispose()
        {
            if (Interlocked.Exchange(ref _file, 0) is var file && file != 0) _ = CloseStream(file);
        }

        private static IOException Problem(int error) => new(Marshal.GetPInvokeErrorMessage(error));

        [LibraryImport("libc", EntryPoint = "fopen", SetLastError = true, StringMarshalling = StringMarshalling.Utf8)]
        private static partial nint OpenStream(string path, string mode);

        [LibraryImport("libc", EntryPoint = "fileno")]
        private static partial int NumberOf(nint file);

        [LibraryImport("libc", EntryPoint = "write", SetLastError = true)]
        private static partial nint Write(int number, ReadOnlySpan<byte> bytes, nint count);

        [LibraryImport("libc", EntryPoint = "fclose")]
        private static partial int CloseStream(nint file);
    }

    /// <summary>Only one can write at a time. The lock is on a byte far behind the end, so everybody can read the file.</summary>
    [SupportedOSPlatform("windows")]
    private sealed class Locked(FileStream file) : AppendFile
    {
        private const long Place = long.MaxValue - 1;
        private const int IsLocked = unchecked((int)0x80070021);
        private const int Tries = 2000;

        public override void Write(ReadOnlySpan<byte> bytes)
        {
            bool locked = Lock();
            try
            {
                file.Seek(0, SeekOrigin.End);
                file.Write(bytes);
            }
            finally
            {
                if (locked) file.Unlock(Place, 1);
            }
        }

        /// <summary>False on a disk without locks, for example some disks of a network.</summary>
        private bool Lock()
        {
            for (int i = 1; ; i++)
            {
                try
                {
                    file.Lock(Place, 1);
                    return true;
                }
                catch (IOException e) when (e.HResult == IsLocked && i < Tries)
                {
                    Thread.Sleep(i < 20 ? 0 : 1); // another one writes a line just now
                }
                catch (IOException)
                {
                    return false;
                }
            }
        }

        public override void Dispose() => file.Dispose();
    }
}
