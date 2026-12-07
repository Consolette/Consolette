namespace Consolette.Cli;

/// <summary>The commands that show texts and frames.</summary>
internal static class TextCommands
{
    private enum NoteKind
    {
        Info,
        Tip,
        Success,
        Warning,
        Error,
    }

    public static void Add(UiCommand cui)
    {
        cui.Command("say", "Prints text with colors: \"<green>ok</>\"", c => c
            .Arguments<string>("text", "The text")
            .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
            .Do((words, file) => Program.Print(UI.Markup(Source.TextOf(words, file))))
            .Example("cui say \"Deploy <bold success>finished</> in <accent>12 s</>\"", "Colors by meaning or by name"));

        Line("ok", "Says that something worked", UI.Ok, "cui ok \"12 files copied\"");
        Line("warn", "Says that something needs attention", UI.Warn, "cui warn \"The disk is almost full\"");
        Line("error", "Says that something failed, on the error stream", text => UI.WriteTo(UiOutput.Error, () => UI.Error(text)), "cp a b || cui error \"The copy failed\"");

        cui.Command("note", "Shows a message that must not be overlooked", c => c
            .Arguments<string>("text", "The text")
            .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
            .Option<string?>("title|t", "A title", null)
            .Option("kind|k", "What it is about", NoteKind.Info)
            .Option<CalloutStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<CalloutStyle>(typeof(CalloutStyles))).Called("name")
            .Do(Note)
            .Example("cui note --kind warning \"The certificate ends in 5 days.\"", "A warning"));

        cui.Command("rule", "Draws a line across the window, with a title", c => c
            .Arguments<string>("title", "The title")
            .Option<RuleStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<RuleStyle>(typeof(RuleStyles))).Called("name")
            .Do((words, style) => Program.Print(new Rule(string.Join(' ', words)).Style(style ?? RuleStyles.Line)))
            .Example("cui rule Tests --style Heavy", "Between two parts of a script"));

        cui.Command("badge", "Shows short facts as small labels", c => c
            .Arguments<string>("labels", "Labels like stable or build=passing", 1)
            .Option("tone", "The color", Tone.Accent)
            .Option<BadgeStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<BadgeStyle>(typeof(BadgeStyles))).Called("name")
            .Do(Badges)
            .Example("cui badge build=passing coverage=93% --tone success", "Labels"));

        cui.Command("pane", "Puts a frame around text or the output of a command", c => c
            .Arguments<string>("text", "The text")
            .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
            .Option<string?>("title|t", "A title", null)
            .Option<string?>("footer", "A text in the lower border", null)
            .Option<Tone?>("tone", "The color of the border", null)
            .Flag("expand", "As wide as the window")
            .Option<PaneStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<PaneStyle>(typeof(PaneStyles))).Called("name")
            .Do(Frame)
            .Example("git log --oneline --color=always -5 | cui pane --title \"Last commits\"", "Around a command, colors stay"));

        cui.Command("columns", "Puts several texts beside each other", c => c
            .Arguments<string>("texts", "The texts, one word for each column", 1)
            .Option<ColumnsStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<ColumnsStyle>(typeof(ColumnsStyles))).Called("name")
            .Do((texts, style) => Program.Print(new Columns([.. texts.Select(UiComponent (text) => UI.Ansi(text.Replace("\\n", "\n", StringComparison.Ordinal)))]).Style(style ?? ColumnsStyles.Plain)))
            .Example("cui columns \"$(cui chart a=1 b=2 --color always)\" \"$(cui pane Hello)\"", "Two pictures"));

        void Line(string name, string summary, Action<string> show, string example) => cui.Command(name, summary, c => c
            .Arguments<string>("text", "The text")
            .Do(words => show(Source.TextOf(words, null)))
            .Example(example, "In a script"));
    }

    // Text with the colors of another program keeps them, other text can have tags.
    private static UiComponent Colored(string text, bool tags) => text.Contains('\x1b') || !tags ? UI.Ansi(text) : UI.Markup(text);

    private static void Note(string[] words, string? file, string? title, NoteKind kind, CalloutStyle? style)
    {
        Callout note = kind switch
        {
            NoteKind.Tip => Callout.Tip(),
            NoteKind.Success => Callout.Success(),
            NoteKind.Warning => Callout.Warning(),
            NoteKind.Error => Callout.Error(),
            _ => Callout.Info(),
        };
        note.Add(Colored(Source.TextOf(words, file), tags: true));
        if (title is not null) note.Title(UI.Markup(title));
        if (style is not null) note.Style(style);
        Program.Print(note);
    }

    private static void Badges(string[] labels, Tone tone, BadgeStyle? style)
    {
        var badge = new Badge();
        foreach (string label in labels)
        {
            string[] parts = label.Split('=', 2);
            if (parts.Length == 2) badge.Add(parts[0], parts[1], tone);
            else badge.Add(label, tone);
        }

        if (style is not null) badge.Style(style);
        Program.Print(badge);
    }

    private static void Frame(string[] words, string? file, string? title, string? footer, Tone? tone, bool expand, PaneStyle? style)
    {
        Pane pane = new Pane(Colored(Source.TextOf(words, file), tags: words.Length > 0)).Expand(expand);
        if (title is not null) pane.Title(UI.Markup(title));
        if (footer is not null) pane.Footer(UI.Markup(footer));
        if (style is not null) pane.Style(style);
        if (tone is not null) pane.Border(tone.Value);
        Program.Print(pane);
    }
}
