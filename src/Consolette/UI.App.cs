namespace Consolette;

public static partial class UI
{
    /// <summary>
    /// Starts a program with commands, options, help and Tab completion:
    /// <c>return UI.App("greet", "Says hello").Argument&lt;string&gt;("name", "Who").Do(name => UI.Ok($"Hello {name}")).Run(args);</c>
    /// </summary>
    /// <param name="name">What people type to start the program.</param>
    /// <param name="help">One sentence about it.</param>
    public static UiCommand App(string name, StyledLine help) => new(new CommandDefinition(name, help.Plain(), null));
}
