using Consolette.Cli;

namespace Consolette.Cli.Tests;

/// <summary>Runs whole commands for the tests.</summary>
internal static class Cui
{
    /// <summary>A command that asks, with the keys of a user: its exit code and what stays on the screen, which is the answer.</summary>
    public static (int Code, string Text) Ask(Action<UiKeys> keys, params string[] words)
    {
        int code = -1;
        Recording screen = UI.Test(() => code = Program.App(words).Run(words), keys, width: 300);
        return (code, screen.Text.ReplaceLineEndings("\n").TrimEnd());
    }

    /// <summary>A command that works: its output.</summary>
    public static string Run(params string[] words)
    {
        UiAppResult result = Program.App(words).Test(words);
        Assert.Equal("", result.Errors);
        Assert.Equal(0, result.ExitCode);
        return result.Output;
    }

    /// <summary>A command that was written wrong: its message.</summary>
    public static string Wrong(params string[] words)
    {
        UiAppResult result = Program.App(words).Test(words);
        Assert.Equal(2, result.ExitCode);
        Assert.Equal("", result.Output);
        return result.Errors;
    }

    /// <summary>Does something with a file that has this text. The command gets its path.</summary>
    public static T File<T>(string text, Func<string, T> use, string name = "data.txt")
    {
        string folder = Directory.CreateTempSubdirectory("cui-").FullName, file = Path.Combine(folder, name);
        try
        {
            System.IO.File.WriteAllText(file, text);
            return use(file);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
