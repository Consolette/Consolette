namespace Consolette;

/// <summary>What <see cref="UiCommandBase.Test(string)"/> gives back.</summary>
/// <param name="ExitCode">The exit code.</param>
/// <param name="Output">What the program printed.</param>
/// <param name="Errors">What the program printed on the error stream.</param>
public sealed record UiAppResult(int ExitCode, string Output, string Errors);
