namespace Consolette.Input;

/// <summary>
/// Abstraction over keyboard input for testing.
/// </summary>
public interface IInputReader
{
    /// <summary>
    /// Reads a key press synchronously. Returns true if a key was read, false if timed out or cancelled.
    /// </summary>
    bool TryReadKey(out ConsoleKeyInfo key, CancellationToken cancellationToken);
}