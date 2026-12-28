namespace Consolette.Cli;

/// <summary>The commands with which a script says what it does: lines on a guide, and lines of a log.</summary>
internal static class ReportCommands
{
    private enum GuidePiece
    {
        Start,
        Part,
        Say,
        Ok,
        Warn,
        Error,
        End,
    }

    public static void Add(UiCommand cui)
    {
        cui.AddCommand("guide", "Puts the lines of a script on one line, from the start to the end", c => c
            .Argument<GuidePiece>("piece", "What comes now")
            .Arguments<string>("text", "The text; without it the lines of the pipe")
            .Option<GuideStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<GuideStyle>(typeof(GuideStyles))).Called("name").FromEnvironment("CUI_GUIDE")
            .Do(Guide)
            .Example("cui guide start \"New project\"", "The title")
            .Example("cui guide ok \"12 files\"; cui guide warn \"No tests yet\"", "What happened")
            .Example("cui guide end \"Ready\"", "The last words")
            .About("Set CUI_GUIDE to the name of a look, so that all lines of a script have the same one. The text of \"say\" can have tags, as in cui say."));

        cui.AddCommand("log", "Writes a line of a log, with the time and values", c => c
            .Argument<string?>("text", "The text; without it every line of the pipe", null)
            .Arguments<string>("values", "Values like port=5000")
            .Option("kind|level|k", "What it is about", LogKind.Info).OneOf("debug", "info", "success", "warning", "warn", "error").ParseWith(Kind)
            .Option<string?>("category", "The part of the program that says it", null).Called("name")
            .Option<LogStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<LogStyle>(typeof(LogStyles))).Called("name").FromEnvironment("CUI_LOG")
            .Do(Log)
            .Example("cui log \"Server started\" port=5000 --category web", "With a value")
            .Example("make 2>&1 | cui log --category build --style Short", "The output of another command")
            .Example("cui log \"The disk is almost full\" --kind warning >&2", "On the error stream")
            .About("Set CUI_LOG to the name of a look for all lines of a script."));
    }

    // ------------------------------------------------------------------ guide

    /// <summary>
    /// Every line comes from another program that knows nothing of the others. So a whole guide is drawn in memory, and only the
    /// rows of the new line are printed: first the title and an empty row, then the line, then an empty row and the end.
    /// </summary>
    private static void Guide(GuidePiece piece, string[] words, GuideStyle? style)
    {
        string text = Source.TextOf(words, null);
        GuideStyle look = style ?? (UI.Theme.Glyphs == ThemeGlyphs.Ascii ? GuideStyles.Ascii : GuideStyles.Track);
        StyledLine line = UI.Line(piece == GuidePiece.Start ? text : "Start");
        string drawn = UI.Capture(() => new Guide(line).Style(look).Run(guide =>
        {
            switch (piece)
            {
                case GuidePiece.Part: guide.Part(text); break;
                case GuidePiece.Say: guide.Show(words.Length > 0 && !text.Contains('\x1b') ? UI.Markup(text) : UI.Ansi(text)); break;
                case GuidePiece.Ok: guide.Ok(text); break;
                case GuidePiece.Warn: guide.Warn(text); break;
                case GuidePiece.Error: guide.Error(text); break;
                case GuidePiece.End: guide.End(text); break;
            }
        }), Program.Width, UI.Output.Colors);

        string[] rows = Source.Lines(drawn).Split('\n');
        Range part = piece switch
        {
            GuidePiece.Start => ..^2, // without the empty row: a part and the end bring their own
            GuidePiece.End => 1..,
            _ => (piece == GuidePiece.Part || look.Loose ? 1 : 2)..^2,
        };
        foreach (string row in rows[part]) Program.Drawn(row);
    }

    // ------------------------------------------------------------------ log

    // The lines of the log call it "warn", so this word works too.
    private static LogKind Kind(string word) =>
        word == "warn" ? LogKind.Warning : Enum.Parse<LogKind>(word, ignoreCase: true);

    private static void Log(string? text, string[] values, LogKind kind, string? category, LogStyle? style)
    {
        UiLog log = UI.Log.Copy().If(style, (lines, look) => lines.Style(look));
        if (category is not null) log = log.From(category);
        foreach (string value in values)
        {
            string[] parts = value.Split('=', 2);
            if (parts.Length < 2) throw new UiAppException($"\"{value}\" needs a name and a value: port=5000. A text with spaces needs quotes.", 2);
            log = log.With(parts[0], parts[1]); // as it was typed: a port is not 5,000
        }

        if (text is not null and not "-") log.Write(kind, UI.Line(text));
        else foreach (string line in Source.LinesOf(null, "a text")) log.Write(kind, UI.Line(Source.WithoutColors(line)));
    }
}
