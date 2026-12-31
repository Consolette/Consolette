namespace Consolette;

/// <summary>Makes the help page of a command from its definition.</summary>
internal static class CommandHelp
{
    public static UiComponent Of(CommandDefinition command) => new HelpPage(command, Page(command));

    /// <summary>The page for people. Another program gets the description instead, with <c>--help --json</c>.</summary>
    private sealed class HelpPage(CommandDefinition command, Stack page) : UiBlock<HelpPage>
    {
        internal override bool HasData => true;

        internal override void WriteData(DataWriter data) => CommandDescription.Write(data, command);

        private protected override List<Row> Layout(int width, UiTheme theme) => page.RowsFor(width);
    }

    private static Stack Page(CommandDefinition command)
    {
        var page = new Stack().Gap(1);
        StyledLine title = UI.Line().Styled(command.FullName, UI.Theme.HeadingStyle).Text("  " + command.Help);
        page.Add(title);
        if (command.About is { } about) page.Add(about);
        page.Add(Part(Said("Usage"), UI.Line(Usage(command))));

        List<CommandDefinition> commands = [.. command.Commands.Where(c => !c.IsHidden)];
        int width = commands.Count == 0 ? 0 : commands.Max(c => Names(c).Length);
        foreach (var group in commands.GroupBy(c => c.Section ?? Said("Commands")))
            page.Add(Part(group.Key, Two(group.Select(c => (Names(c), Line(c.Help, []))), width)));

        Parameter[] arguments = [.. command.Parameters.Where(p => p.Kind is ParameterKind.Argument or ParameterKind.Rest && !p.IsHidden)];
        if (arguments.Length > 0) page.Add(Part(Said("Arguments"), Two(arguments.Select(p => ($"<{p.Name}>", Line(p.Help, Notes(p)))))));

        // The groups of options use the same width, so their texts stand below each other.
        Parameter[] own = [.. command.Options.Where(p => !p.IsHidden)], shared = [.. command.SharedOptions.Where(p => !p.IsHidden)];
        int wide = own.Concat(shared).Select(p => Left(p).Length).DefaultIfEmpty(0).Max();
        foreach (var group in own.GroupBy(p => p.Section ?? Said("Options")))
            page.Add(Part(group.Key, Options(group, wide)));
        if (shared.Length > 0) page.Add(Part(Said("Options of every command"), Options(shared, wide)));

        if (command.Examples.Count > 0)
        {
            var examples = new Stack();
            foreach (var (code, what) in command.Examples) examples.Add(UI.Line().Muted("# " + what)).Add(UI.Line().Accent(code));
            page.Add(Part(Said("Examples"), examples));
        }

        if (command.ExitCodes.Count > 0) page.Add(Part(Said("Exit codes"), Two(ExitCodes(command).Select(e => ($"{e.Code}", UI.Line(e.What))))));
        if (command.Parent is null)
        {
            var more = new Stack();
            if (commands.Count > 0) more.Add(UI.Line().Muted(Said("More about a command:") + " ").Text($"{command.Name} {commands[0].Name} --help"));
            more.Add(UI.Line().Muted(Said("Tab completion:") + " ").Text($"{command.Name} --completion zsh").Muted(" (bash, fish, powershell)"));
            if (command.Shell is not null) more.Add(UI.Line().Muted(Said("Many commands in a row:") + " ").Text(command.Name));
            page.Add(more);
        }

        return page;
    }

    /// <summary>"shop add &lt;name&gt; [&lt;color&gt;] [options]".</summary>
    public static string Usage(CommandDefinition command)
    {
        var parts = new List<string> { command.FullName };
        if (command.Commands.Count > 0) parts.Add(command.Handler is null ? $"<{Said("command")}>" : $"[{Said("command")}]");
        foreach (Parameter p in command.Arguments.Where(p => !p.IsHidden))
        {
            string name = $"<{p.Name}>" + (p.IsMany ? "..." : "");
            parts.Add(p.HasFallback ? $"[{name}]" : name);
        }

        parts.AddRange(command.Options.Where(p => !p.HasFallback && !p.IsHidden).Select(p => $"{p.Label} <{Value(p)}>"));
        if (command.Options.Concat(command.SharedOptions).Any(p => p.HasFallback && !p.IsHidden)) parts.Add($"[{Said("options")}]");
        if (command.Rest is { } rest) parts.Add($"-- <{rest.Name}>...");
        return string.Join(' ', parts);
    }

    /// <summary>The exit codes of a command that has some of its own. A wrong call ends with 2, and a list without it would only be half of the truth.</summary>
    public static List<(int Code, string What)> ExitCodes(CommandDefinition command)
    {
        List<(int Code, string What)> all = [.. command.ExitCodes];
        if (all.Count == 0 || all.Exists(e => e.Code == 2)) return all;
        int behind = all.FindIndex(e => e.Code > 2);
        all.Insert(behind < 0 ? all.Count : behind, (2, Said("The command is wrong or incomplete")));
        return all;
    }

    private static string Names(CommandDefinition command) => string.Join(", ", command.Names);

    private static Stack Part(string title, UiComponent content) => new Stack().Add(UI.Line().Styled(title, UI.Theme.HeadingStyle)).Add(content.Pad(2));

    private static Table Options(IEnumerable<Parameter> options, int wide) => Two(options.Select(p => (Left(p), Line(p.Help, Notes(p)))), wide);

    private static string Left(Parameter option)
    {
        // Letters first, so that the long names stand below each other.
        string names = option.Letters.Count == 0 ? "    " : string.Join(", ", option.Letters.Select(l => $"-{l}")) + (option.Names.Count > 0 ? ", " : "");
        bool off = option.Kind == ParameterKind.Flag && option.Fallback is true;
        names += string.Join(", ", option.Names.Select(n => (off ? "--no-" : "--") + n));
        if (!option.TakesValue) return names;
        return names + (option.MayBeAlone ? $"[=<{Value(option)}>]" : $" <{Value(option)}>");
    }

    /// <summary>What stands for the value: few choices at the option itself, many ones behind the text.</summary>
    public static string Value(Parameter option) => Short(option) ?? option.ValueName;

    private static string? Short(Parameter option)
    {
        if (!option.OnlyChoices || option.Offered() is not { Length: > 0 } offered) return null;
        string all = string.Join('|', offered.Take(6));
        return all.Length <= 24 ? all : null;
    }

    private static IEnumerable<string> Notes(Parameter p)
    {
        if (p.OnlyChoices && (p.Kind == ParameterKind.Argument || Short(p) is null) && p.Offered() is { Length: > 0 } all)
        {
            yield return all.Length <= 12 ? string.Join(", ", all) : string.Join(", ", all.Take(6)) + " " + Said($"and {all.Length - 6} more");
        }

        if (CommandDescription.Allowed(p) is { } allowed) yield return allowed;
        if (p.IsMany && p.IsNamed) yield return Said("can be repeated");
        if (p.FallbackText.Length > 0 && !p.IsMany) yield return Said($"without it: {p.FallbackText}");
        if (p.Environment is { } name) yield return Said($"or the variable {name}");
        if (p.Question is not null) yield return Said("asked for if it is missing");
        else if (!p.HasFallback && p.IsNamed) yield return Said("needed");
    }

    private static StyledLine Line(string help, IEnumerable<string> notes)
    {
        StyledLine line = UI.Line(help);
        foreach (string note in notes) line.Muted($"  ({note})");
        return line;
    }

    private static Table Two(IEnumerable<(string Left, StyledLine Right)> all, int least = 0)
    {
        List<(string Left, StyledLine Right)> lines = [.. all];
        least = Math.Max(least, lines.Max(l => l.Left.Length)); // the names are never broken, the texts are
        var table = new Table("", "").ShowHeader(false).Style(TableStyles.Borderless);
        table.Column("", c => c.Tone(Tone.Accent).MinWidth(least));
        foreach (var (left, right) in lines) table.Row(left, right);
        return table;
    }
}
