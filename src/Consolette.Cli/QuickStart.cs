namespace Consolette.Cli;

/// <summary>
/// cui has very many commands, and every line of a script starts it again. So only the command on the command line gets its
/// options and its looks. The others are there with their name and their help.
/// </summary>
internal static class QuickStart
{
    private static string[]? _words;

    /// <summary>Makes the program for this command line. Without one, and for the Tab key, it has everything.</summary>
    public static T For<T>(string[]? words, Func<T> make)
    {
        _words = words is ["[complete]", ..] ? null : words;
        T made = make();
        _words = null;
        return made;
    }

    /// <summary>Adds a command, and builds it only when its name is one of the words.</summary>
    public static void AddCommand(this UiCommand cui, string name, string help, Action<UiCommand> build) =>
        cui.Command(name, help, _words is null || _words.Contains(name, StringComparer.OrdinalIgnoreCase) ? build : static _ => { });
}
