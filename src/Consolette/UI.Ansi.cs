namespace Consolette;

public static partial class UI
{
    /// <summary>The colored output of another program as a component, for example to put it into a pane.</summary>
    public static AnsiText Ansi(string output) => new(output);
}
