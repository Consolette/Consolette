namespace Consolette.Input;

/// <summary>
/// Reads keyboard input from the console.
/// </summary>
public sealed class ConsoleInputReader : IInputReader
{
    public bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken)
    {
        if (Console.KeyAvailable)
        {
            key = Console.ReadKey(intercept: true);
            return true;
        }

        // Poll every 16ms
        while (!cancellationToken.IsCancellationRequested)
        {
            Thread.Sleep(16);
            if (Console.KeyAvailable)
            {
                key = Console.ReadKey(intercept: true);
                return true;
            }
        }

        key = default;
        return false;
    }
}