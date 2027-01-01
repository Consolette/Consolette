using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace Consolette.Tests;

/// <summary>
/// The tests have an empty input, as on a build server. Else a test that answers a question through a pipe would ask the person who has started it
/// in a terminal, and wait.
/// </summary>
internal static class EmptyInput
{
    private const int Input = 0, WindowsInput = -10;
    private static SafeFileHandle? _nothing; // Windows needs it as long as the tests run

    [ModuleInitializer]
    internal static void Take()
    {
        _nothing = File.OpenHandle(OperatingSystem.IsWindows() ? @"\\.\NUL" : "/dev/null", share: FileShare.ReadWrite | FileShare.Inheritable);
        if (!(OperatingSystem.IsWindows() ? SetStdHandle(WindowsInput, _nothing) : Dup2(_nothing, Input) == Input)) throw new IOException("The tests get no empty input.");
    }

    [DllImport("libc", EntryPoint = "dup2")]
    private static extern int Dup2(SafeFileHandle from, int to);

    [DllImport("kernel32.dll")]
    private static extern bool SetStdHandle(int which, SafeFileHandle handle);
}
