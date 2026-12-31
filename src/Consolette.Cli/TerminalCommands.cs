using System.Globalization;

namespace Consolette.Cli;

/// <summary>The commands that use what the terminal can do.</summary>
internal static class TerminalCommands
{
    public static void Add(UiCommand cui)
    {
        cui.AddCommand("copy", "Puts a text into the clipboard, also through ssh", c => c
            .Arguments<string>("text", "The text; without it what comes through the pipe")
            .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
            .Do(Copy)
            .Example("git rev-parse HEAD | cui copy", "The last commit")
            .About("The terminal does it. In tmux it needs: set -g set-clipboard on")
            .ExitCode(1, "The terminal cannot do it"));

        cui.AddCommand("notify", "Shows a message on the desktop", c => c
            .Arguments<string>("text", "The text", 1)
            .Option<string?>("title|t", "A title", null)
            .Do(Notify)
            .Example("make; cui notify \"The build is done\"", "After work that takes long")
            .Example("sleep 5; cui notify Hello", "Look at another window meanwhile")
            .About("It comes only when you look at another window. Terminals that cannot show messages ring their bell.")
            .ExitCode(1, "There is no terminal"));

        cui.AddCommand("terminal", "Shows what the terminal can do", c => c
            .Argument<string?>("fact", "Print only this, for a script", null).OneOf(() => Facts.Keys)
            .Do(Terminal)
            .Example("cui terminal", "Colors, window, pictures and more")
            .Example("[ \"$(cui terminal background)\" = light ] && export CUI_THEME=Paper", "Decide something in a script"));
    }

    private static Dictionary<string, Func<TerminalInfo, string>> Facts { get; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["width"] = terminal => Text(terminal.Size.Width),
        ["height"] = terminal => Text(terminal.Size.Height),
        ["name"] = terminal => terminal.Name,
        ["colors"] = terminal => terminal.Colors switch { ColorMode.TrueColor => "16777216", ColorMode.Ansi256 => "256", ColorMode.Ansi16 => "16", _ => "0" },
        ["background"] = terminal => terminal.IsLight switch { true => "light", false => "dark", _ => "unknown" },
        ["links"] = terminal => YesNo(terminal.HasLinks),
        ["clipboard"] = terminal => YesNo(terminal.CanCopy),
        ["messages"] = terminal => YesNo(terminal.CanNotify),
    };

    private static string Text(int number) => number.ToString(CultureInfo.InvariantCulture);

    private static string YesNo(bool yes) => yes ? "yes" : "no";

    private static int Copy(string[] words, string? file)
    {
        string text = Source.TextOf(words, file); // without the end of the last line, which belongs to the pipe
        if (text.Length == 0) throw new UiAppException("There is nothing to copy.", 1);
        if (UI.Copy(text)) return 0;
        throw new UiAppException("This terminal cannot copy, or the text is too long.", 1);
    }

    private static int Notify(string[] words, string? title)
    {
        if ((title is null ? UI.Notify(string.Join(' ', words)) : UI.Notify(title, string.Join(' ', words)))) return 0;
        if (!LiveCommands.Screen.IsInteractive) return 1;
        (UI.Output.IsInteractive ? Console.Out : Console.Error).Write('\a');
        return 0;
    }

    private static void Terminal(string? fact)
    {
        // "$(cui terminal width)": the output is no terminal then, but the error stream still is.
        TerminalInfo? terminal = null;
        UI.WriteTo(fact is null ? UI.Output : LiveCommands.Screen, () => terminal = UI.Terminal);
        if (fact is null) Program.Print(terminal!);
        else Program.Raw(Facts[fact](terminal!));
    }
}
