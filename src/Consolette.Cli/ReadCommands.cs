namespace Consolette.Cli;

/// <summary>The commands for long texts, logs and bytes.</summary>
internal static class ReadCommands
{
    public static void Add(UiCommand cui)
    {
        cui.AddCommand("pager", "Shows a long text on the whole window, with search", c => c
            .Argument<string?>("file", "The file; without it the pipe", null).File()
            .Option<string?>("search", "Begin at this word and mark it", null).Called("word")
            .Option<string?>("language|l", "Color it as code of this language", null).Called("name")
            .Flag("end", "Begin at the end")
            .Flag("follow", "Stay at the end and show new lines when they come, for a log")
            .Flag("wrap", "Long lines go on in the next row, else the arrows move the text", true)
            .Option<string?>("title|t", "A title, else the name of the file", null)
            .Option<PagerStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<PagerStyle>(typeof(PagerStyles))).Called("name")
            .Do(Show)
            .Example("git log --color=always | cui pager", "The colors of other programs stay")
            .Example("cui pager app.log --follow", "New lines appear by themselves")
            .Example("cui pager README.md", "Markdown is shown as a page")
            .About("When everything fits into the window it is simply printed, and also in a pipe."));

        cui.AddCommand("highlight", "Colors the numbers, addresses, times and words of any text", c => c
            .Argument<string?>("file", "The file; without it the pipe, line by line", null).File()
            .Options<string>("word|w", "This word too, with a color or a tone like error").Called("word=color")
            .Do(Highlight)
            .Example("tail -f app.log | cui highlight", "While it grows")
            .Example("cui highlight app.log --word timeout=error --word api=teal", "Your own words"));

        cui.AddCommand("hex", "Shows the bytes of a file", c => c
            .Argument<string?>("file", "The file; without it the pipe", null).File()
            .Option<int?>("rows|n", "Only so many rows", null).Check(n => n > 0, "must be more than 0")
            .Option<string?>("find", "Mark this text everywhere", null).Called("text")
            .Option<HexStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<HexStyle>(typeof(HexStyles))).Called("name")
            .Do(Hex)
            .Example("cui hex logo.png --rows 8 --find PNG", "The beginning of a picture"));
    }

    // ------------------------------------------------------------------ pager

    private static void Show(string? file, string? search, string? language, bool end, bool follow, bool wrap, string? title, PagerStyle? style)
    {
        // In a pipe a file is only its text.
        string? name = title ?? (file is null or "-" || !UI.Output.IsInteractive ? null : Path.GetFileName(file));
        Pager Of(UiComponent content) => new Pager(content).Wrap(wrap).If(name, (pager, text) => pager.Title(text)).If(search, (pager, word) => pager.Search(word)).If(style, (pager, look) => pager.Style(look));
        if (follow)
        {
            Follow.Run(file, name ?? "Pipe", Of);
            return;
        }

        string text = Source.Lines(Source.Piped(file) ?? throw Source.Missing());
        if (text.Length == 0) return;
        Pager pager = Of(Content(text, file, language));
        if (end) pager.StartAtEnd();
        pager.Show();
    }

    private static UiComponent Content(string text, string? file, string? language)
    {
        if (language is not null) return new CodeBlock(text, language);
        return Path.GetExtension(file)?.ToUpperInvariant() is ".MD" or ".MARKDOWN" ? new Markdown(text) : UI.Ansi(text);
    }

    // ------------------------------------------------------------------ highlight

    private static void Highlight(string? file, string[] words)
    {
        var marks = words.Select(Mark).ToList();
        // A program that reads the lines gets each of them whole and at once, however long it is.
        foreach (string line in Source.LinesOf(file))
        {
            if (marks.Count == 0 || line.Contains('\x1b'))
            {
                UI.Highlight(line);
                continue;
            }

            StyledLine text = UI.Line(line).Highlight();
            foreach (Action<StyledLine> mark in marks) mark(text);
            UI.Write(text.Text("\n")); // it does not wrap: the reader gets the line as it was
        }
    }

    // "timeout=error" has a tone, "api=teal" a color, and "api" alone gets the color of the theme.
    private static Action<StyledLine> Mark(string word)
    {
        int at = word.LastIndexOf('=');
        if (at <= 0) return line => line.Highlight(word);
        string text = word[..at], color = word[(at + 1)..];
        if (Enum.TryParse(color, ignoreCase: true, out Tone tone) && Enum.IsDefined(tone)) return line => line.Highlight(text, tone);
        if (!UiColor.TryParse(color, out UiColor own)) throw new UiAppException($"\"{color}\" is no color and no tone. Write words like timeout=error or api=teal.", 2);
        return line => line.Highlight(text, own);
    }

    // ------------------------------------------------------------------ bytes

    private static void Hex(string? file, int? rows, string? find, HexStyle? style)
    {
        HexView view = file is null or "-" ? new HexView(Bytes()) : Source.Read(file, path => HexView.FromFile(path));
        Program.Print(view.If(rows, (bytes, count) => bytes.MaxRows(count)).If(find, (bytes, text) => bytes.Find(System.Text.Encoding.UTF8.GetBytes(text), text)).If(style, (bytes, look) => bytes.Style(look)));
    }

    private static byte[] Bytes()
    {
        if (!Pipe.IsThere) throw Source.Missing();
        using Stream from = Pipe.Open();
        using var all = new MemoryStream();
        from.CopyTo(all);
        return all.ToArray();
    }
}
