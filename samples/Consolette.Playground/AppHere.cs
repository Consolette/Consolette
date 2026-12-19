namespace Consolette.Playground;

/// <summary>Runs a command line app in the picture.</summary>
internal static class AppHere
{
    /// <summary>
    /// The same as <see cref="UiCommandBase.Run(string[])"/>, but a mistake in the command line is shown in the picture. In a real program it goes
    /// to the error stream, and that belongs to the program around the picture. In the code that is shown this is <c>Run</c>.
    /// </summary>
    public static void RunHere(this UiCommand app, string[] args)
    {
        string[] errors = app.Test(args).Errors.Split('\n');
        if (errors[0].Length == 0)
        {
            app.Run(args);
            return;
        }

        UI.Error(errors[0].TrimStart('✗', ' '));
        foreach (string line in errors.Skip(1)) UI.Muted(line);
    }
}
