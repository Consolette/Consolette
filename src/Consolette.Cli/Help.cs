namespace Consolette.Cli;

/// <summary>The help, made from the list of commands.</summary>
internal static class Help
{
    public static int All()
    {
        UI.Say($"<bold accent>cui</> <muted>{Program.Version}</>  Beautiful output and questions for your shell.");
        UI.Write("");
        foreach (var group in Program.Commands.GroupBy(c => c.Group))
        {
            UI.Heading(group.Key);
            UI.Print(Two(group.Select(c => (c.Name, c.Summary)), 12));
            UI.Write("");
        }

        UI.Say("<muted>More about one command:</> cui help table");
        UI.Say("<muted>Tab completion and functions:</> eval \"$(cui init zsh)\" <muted>(or bash, fish, powershell)</>");
        return Exit.Ok;
    }

    public static int Of(Command command)
    {
        UI.Say($"<bold accent>cui {command.Name}</>  {command.Summary}");
        UI.Write("");
        UI.Heading("Usage");
        UI.Print(UI.Line(command.Usage).Pad(2));
        UI.Write("");
        if (command.Examples.Length > 0)
        {
            UI.Heading("Examples");
            foreach (var (what, code) in command.Examples)
            {
                UI.Print(UI.Line().Muted("# " + what).Pad(2));
                UI.Print(UI.Line().Accent(code).Pad(2));
            }

            UI.Write("");
        }

        UI.Heading("Options");
        UI.Print(Two(command.AllOptions.Select(o => (
            (o.Short == '\0' ? "    " : $"-{o.Short}, ") + "--" + o.Name + (o.Value is null ? "" : " " + o.Value),
            o.Help + Possible(o))), 0));
        return Exit.Ok;
    }

    // A long list has its own command.
    private static string Possible(Option option)
    {
        if (option.Choices is null || option.Name == "theme") return string.Empty;
        return ": " + string.Join(", ", option.Choices());
    }

    private static UiComponent Two(IEnumerable<(string Left, string Right)> lines, int least)
    {
        var table = new Table("", "").ShowHeader(false).Style(TableStyles.Borderless);
        table.Column("", c => c.Tone(Tone.Accent).MinWidth(least));
        foreach (var (left, right) in lines) table.Row(left, right);
        return table.Pad(2);
    }
}
