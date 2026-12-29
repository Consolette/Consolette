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
        cui.AddCommand("say", "Prints text with colors: \"<green>ok</>\"", c => c
            .Arguments<string>("text", "The text")
            .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
            .Do((words, file) => Program.Print(UI.Markup(Source.TextOf(words, file))))
            .Example("cui say \"Deploy <bold success>finished</> in <accent>12 s</>\"", "Colors by meaning or by name")
            .About("Only this command and \"cui guide say\" read tags. For a real \"<\" write \"\\<\": cui say 'List\\<b>'"));

        Line("ok", "Says that something worked", text => Program.Print(() => UI.Ok(text)), "cui ok \"12 files copied\"");
        Line("warn", "Says that something needs attention", text => Program.Print(() => UI.Warn(text)), "cui warn \"The disk is almost full\"");
        Line("error", "Says that something failed, on the error stream", text => UI.WriteTo(UiOutput.Error, () => Program.Print(() => UI.Error(text))), "cp a b || cui error \"The copy failed\"");

        cui.AddCommand("note", "Shows a message that must not be overlooked", c => c
            .Arguments<string>("text", "The text")
            .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
            .Option<string?>("title|t", "A title", null)
            .Option("kind|k", "What it is about", NoteKind.Info)
            .Option<CalloutStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<CalloutStyle>(typeof(CalloutStyles))).Called("name")
            .Do(Note)
            .Example("cui note --kind warning \"The certificate ends in 5 days.\"", "A warning"));

        cui.AddCommand("rule", "Draws a line across the window, with a title", c => c
            .Arguments<string>("title", "The title")
            .Option<RuleStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<RuleStyle>(typeof(RuleStyles))).Called("name")
            .Do((words, style) => Program.Print(new Rule(string.Join(' ', words)).Style(style ?? RuleStyles.Line)))
            .Example("cui rule Tests --style Heavy", "Between two parts of a script"));

        cui.AddCommand("badge", "Shows short facts as small labels", c => c
            .Arguments<string>("labels", "Labels like stable or build=passing", 1)
            .Option("tone", "The color", Tone.Accent)
            .Option<BadgeStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<BadgeStyle>(typeof(BadgeStyles))).Called("name")
            .Do(Badges)
            .Example("cui badge build=passing coverage=93% --tone success", "Labels"));

        cui.AddCommand("chips", "Shows words as small labels that wrap to the next row", c => c
            .Arguments<string>("words", "The words; without them the lines of the pipe")
            .Option<string?>("chosen", "Words that stand out", null).Called("a,b")
            .Option<int?>("rows|n", "Only so many rows, the rest is a number", null).Check(n => n > 0, "must be more than 0")
            .Option<ChipsStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<ChipsStyle>(typeof(ChipsStyles))).Called("name")
            .Do(ShowChips)
            .Example("cui chips Travel Food Music --chosen Food", "Words")
            .Example("git tag | cui chips --rows 3", "From a pipe"));

        cui.AddCommand("pane", "Puts a frame around text or the output of a command", c => c
            .Arguments<string>("text", "The text")
            .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
            .Option<string?>("title|t", "A title", null)
            .Option<string?>("footer", "A text in the lower border", null)
            .Option<Tone?>("tone", "The color of the border", null)
            .Flag("expand", "As wide as the window")
            .Option<PaneStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<PaneStyle>(typeof(PaneStyles))).Called("name")
            .Do(Frame)
            .Example("git log --oneline --color=always -5 | cui pane --title \"Last commits\"", "Around a command, colors stay"));

        cui.AddCommand("columns", "Puts several texts beside each other", c => c
            .Arguments<string>("texts", "The texts, one word for each column", 1)
            .Option<ColumnsStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<ColumnsStyle>(typeof(ColumnsStyles))).Called("name")
            .Do((texts, style) => Program.Print(new Columns([.. texts.Select(UiComponent (text) => UI.Ansi(text))]).Style(style ?? ColumnsStyles.Plain)))
            .Example("cui columns \"$(cui chart a=1 b=2 --color always)\" \"$(cui pane Hello)\"", "Two pictures"));

        cui.AddCommand("banner", "Shows very large letters", c => c
            .Arguments<string>("text", "The text")
            .Option<string?>("font", "Big, Small, or a FIGlet font file", null).Called("name")
            .Options<UiColor>("colors", "Colors from left to right").Called("color")
            .Option<BannerStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<BannerStyle>(typeof(BannerStyles))).Called("name")
            .Option<BannerMove?>("move", "How it moves for a moment, then it stays", null).Called("how")
            .Flag("list|l", "Show the text in every look")
            .Do(Large)
            .Example("cui banner Release --style Gradient", "The beginning of a script")
            .Example("cui banner \"Ship it\" --style Slant --move light", "A light runs over the letters")
            .Example("cui banner \"My tool\" --list", "Choose a look"));

        cui.AddCommand("steps", "Shows where you are in a row of steps", c => c
            .Arguments<string>("names", "The steps", 1)
            .Option<string?>("current|c", "The step that runs now, by name or number", null).Called("step")
            .Option<string?>("failed", "A step that failed", null).Called("step")
            .Options<string>("skip", "A step that was skipped").Called("step")
            .Flag("done", "All steps are done")
            .Option<StepsStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<StepsStyle>(typeof(StepsStyles))).Called("name")
            .Do(ShowSteps)
            .Example("cui steps Build Test Deploy --current Test", "In a script"));

        cui.AddCommand("timeline", "Shows what happened, one below the other", c => c
            .Arguments<string>("events", "Events like 08:30=Build, or lines of the pipe")
            .Option<string?>("file|f", "Read this file instead of the pipe", null).File()
            .Option<string?>("title|t", "A title", null)
            .Option<TimelineStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<TimelineStyle>(typeof(TimelineStyles))).Called("name")
            .Do(Events)
            .Example("git log -8 --format='%as=%s' | cui timeline --style Compact", "The last commits"));

        cui.AddCommand("quote", "Shows a quotation", c => c
            .Arguments<string>("text", "The text")
            .Option<string?>("by", "Who said it", null).Called("name")
            .Option<QuoteStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<QuoteStyle>(typeof(QuoteStyles))).Called("name")
            .Do((words, by, style) =>
            {
                var quote = new Quote(UI.Ansi(Source.TextOf(words, null)));
                if (by is not null) quote.Author(UI.Line(by));
                Program.Print(quote.Style(style ?? QuoteStyles.Bar));
            })
            .Example("cui quote \"Small steps, every day.\" --by Ann", "With a name"));

        cui.AddCommand("qr", "Shows a QR code", c => c
            .Arguments<string>("text", "The text or address")
            .Option<string?>("caption", "A text below", null)
            .Option<QrStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<QrStyle>(typeof(QrStyles))).Called("name")
            .Do(Qr)
            .Example("cui qr https://example.com --caption \"Scan me\"", "For a phone"));

        cui.AddCommand("path", "Shows a path with colors, never too wide", c => c
            .Argument<string>("path", "The path").File()
            .Option<PathStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<PathStyle>(typeof(PathStyles))).Called("name")
            .Do((path, style) => Program.Print(new TextPath(path).Style(style ?? PathStyles.Colored)))
            .Example("cui path \"$PWD\" --style Crumbs", "Where you are"));

        void Line(string name, string summary, Action<string> show, string example) => cui.AddCommand(name, summary, c => c
            .Arguments<string>("text", "The text")
            .Do(words => show(Source.TextOf(words, null)))
            .Example(example, "In a script"));
    }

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
        note.Add(UI.Ansi(Source.TextOf(words, file)));
        if (title is not null) note.Title(title);
        if (style is not null) note.Style(style);
        Program.Print(note);
    }

    private static void Large(string[] words, string? font, UiColor[] colors, BannerStyle? style, BannerMove? move, bool list)
    {
        if (list)
        {
            string text = words.Length > 0 ? string.Join(' ', words) : "Hello";
            foreach (var (name, look) in Styles.Of<BannerStyle>(typeof(BannerStyles)))
            {
                UI.Say(UI.Line().Muted(name));
                Show(text, look, null);
                UI.Say();
            }

            return;
        }

        Show(Source.TextOf(words, null), style, move);

        void Show(string text, BannerStyle? look, BannerMove? moves) => ShowLarge(text, font, colors, look, moves);
    }

    private static void ShowLarge(string text, string? font, UiColor[] colors, BannerStyle? style, BannerMove? move)
    {
        var banner = new Banner(text);
        if (style is not null) banner.Style(style);
        if (font is not null)
        {
            if (BannerFonts.All.FirstOrDefault(f => f.Name.Equals(font, StringComparison.OrdinalIgnoreCase)) is { } known) banner.Font(known);
            else if (!File.Exists(font)) throw UiAppException.Unknown("font", font, BannerFonts.All.Select(f => f.Name));
            else
            {
                try
                {
                    banner.Font(Source.Read(font, BannerFont.Load));
                }
                catch (Exception e) when (e is FormatException or InvalidDataException)
                {
                    throw new UiAppException(e.Message, 1);
                }
            }
        }

        if (colors.Length == 1) banner.Color(colors[0]);
        else if (colors.Length > 1) banner.Gradient(colors);
        if (move is not { } how) Program.Print(banner);
        else (Program.HasOwnWidth ? banner.Width(Program.Width) : banner).Play(how);
    }

    private static void ShowSteps(string[] names, string? current, string? failed, string[] skipped, bool done, StepsStyle? style)
    {
        var steps = new Steps(names);
        if (done) steps.Done();
        if (current is not null) steps.Current(At(current));
        foreach (string step in skipped) steps.Skipped(At(step));
        if (failed is not null) steps.Failed(At(failed));
        if (style is not null) steps.Style(style);
        Program.Print(steps);

        int At(string step)
        {
            int at = Array.FindIndex(names, n => n.Equals(step, StringComparison.OrdinalIgnoreCase));
            if (at < 0 && int.TryParse(step, out int number) && number >= 1 && number <= names.Length) at = number - 1;
            return at >= 0 ? at : throw UiAppException.Unknown("step", step, names);
        }
    }

    private static void Events(string[] words, string? file, string? title, TimelineStyle? style)
    {
        var timeline = new Timeline();
        string[] lines = words.Length > 0 && words is not ["-"] ? words : Source.TextOf(words, file, "events").Split('\n');
        foreach (string line in lines.Where(l => l.Trim().Length > 0))
        {
            string[] parts = line.Split('=', 2, StringSplitOptions.TrimEntries);
            if (parts.Length == 2) timeline.Add(parts[0], UI.Line(parts[1]));
            else timeline.Add(UI.Line(line.Trim()));
        }

        if (title is not null) timeline.Title(title);
        if (style is not null) timeline.Style(style);
        Program.Print(timeline);
    }

    private static void Qr(string[] words, string? caption, QrStyle? style)
    {
        var code = new QrCode(Source.TextOf(words, null));
        if (caption is not null) code.Caption(UI.Line(caption));
        if (style is not null) code.Style(style);
        try
        {
            Program.Print(code);
        }
        catch (ArgumentException e)
        {
            throw new UiAppException(e.Message, 2); // the text is too long
        }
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

    private static void ShowChips(string[] words, string? chosen, int? rows, ChipsStyle? style)
    {
        string[] texts = Source.AreGiven(words) ? words : [.. Source.TextOf(words, null, "words").Split('\n').Where(l => l.Trim().Length > 0)];
        Program.Print(new Chips(texts).Selected(Source.Parts(chosen)).If(rows, (chips, count) => chips.MaxRows(count)).If(style, (chips, look) => chips.Style(look)));
    }

    private static void Frame(string[] words, string? file, string? title, string? footer, Tone? tone, bool expand, PaneStyle? style)
    {
        Pane pane = new Pane(UI.Ansi(Source.TextOf(words, file))).Expand(expand);
        if (title is not null) pane.Title(title);
        if (footer is not null) pane.Footer(footer);
        if (style is not null) pane.Style(style);
        if (tone is not null) pane.Border(tone.Value);
        Program.Print(pane);
    }
}
