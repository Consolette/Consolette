using System.Diagnostics;

namespace Consolette;

// Other programs, shown like every other work.
public static partial class UI
{
    /// <summary>
    /// Runs another program: <c>if (!UI.Run("Installing", "npm", "install").Ok) return 1;</c>. While it runs its last lines stand
    /// below the title. After that one line with the time stays, and when it failed all of its output too. It throws nothing.
    /// </summary>
    public static ProgramRun Run(StyledLine text, string program, params string[] arguments) => RunAsync(text, program, arguments).GetAwaiter().GetResult();

    /// <summary>Runs another program with a folder or variables of its own: <c>UI.Run("Building", new ProcessStartInfo("make") { WorkingDirectory = "src" })</c>.</summary>
    public static ProgramRun Run(StyledLine text, ProcessStartInfo program) => RunAsync(text, program).GetAwaiter().GetResult();

    /// <summary>Runs another program and shows its last lines. Await the result.</summary>
    public static Task<ProgramRun> RunAsync(StyledLine text, string program, params string[] arguments) =>
        RunAsync(text, new ProcessStartInfo(program, arguments));

    /// <summary>Runs another program and shows its last lines. The program is ended when the token is cancelled.</summary>
    public static async Task<ProgramRun> RunAsync(StyledLine text, ProcessStartInfo program, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(program);
        using LiveStatus status = Status(text);
        try
        {
            ProgramRun run = await ProgramRun.Do(program, line => status.Log(line), cancellationToken).ConfigureAwait(false);
            if (run.Ok) status.Ok();
            else status.Error(Line(text).Muted(run.Began ? "  " + Said($"code {run.Code}") : ""));
            return run;
        }
        catch (Exception error)
        {
            status.Close(error);
            throw;
        }
    }
}
