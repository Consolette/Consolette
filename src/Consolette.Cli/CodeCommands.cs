using System.Globalization;
using System.Text.Json;

namespace Consolette.Cli;

/// <summary>The commands that show files: source code, JSON, changes, Markdown and pictures.</summary>
internal static class CodeCommands
{
    public static void Add(UiCommand cui)
    {
        cui.AddCommand("code", "Shows source code with colors", c => c
            .Argument<string?>("file", "The file; without it the pipe", null).File()
            .Option<string?>("language|l", "The language, if the name of the file does not say it", null).Called("name")
            .Option<string?>("lines|n", "Only these lines", null).Called("10-20")
            .Option<string?>("mark|m", "Lines that stand out", null).Called("12,15")
            .Flag("numbers", "Numbers before the lines")
            .Option<string?>("title|t", "A title", null)
            .Option<CodeStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<CodeStyle>(typeof(CodeStyles))).Called("name")
            .Do(Code)
            .Example("cui code src/Program.cs --lines 10-20 --mark 12", "A part of a file")
            .Example("curl -s https://example.com/script.sh | cui code --language sh", "From a pipe"));

        cui.AddCommand("json", "Shows JSON with colors", c => c
            .Argument<string?>("file", "The file; without it the pipe", null).File()
            .Option<int?>("depth|d", "Show only so many levels", null).Check(d => d > 0, "must be more than 0").Called("levels")
            .Option<string?>("hide", "Show the values of these names as dots", null).Called("a,b")
            .Option<string?>("title|t", "A title", null)
            .Option<JsonStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<JsonStyle>(typeof(JsonStyles))).Called("name")
            .Flag("browse", "Move through it, open and close the groups")
            .Do(Json)
            .Example("curl -s https://api.github.com/users/dotnet | cui json", "An answer of a server")
            .Example("cui json settings.json --hide password,token", "Without secrets")
            .Example("curl -s https://api.github.com/users/dotnet | cui json --browse", "On the whole window, q closes it"));

        cui.AddCommand("diff", "Shows the changes between two files, or a patch", c => c
            .Argument<string?>("before", "The old file; without files a patch from the pipe", null).File()
            .Argument<string?>("after", "The new file", null).File()
            .Option<int?>("context", "How many equal lines around a change", null).Called("lines")
            .Option<DiffStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<DiffStyle>(typeof(DiffStyles))).Called("name")
            .Do(Diff)
            .Example("git diff | cui diff --style SideBySide", "The changes of a project")
            .Example("cui diff old.json new.json", "Two files"));

        cui.AddCommand("markdown", "Shows a Markdown file", c => c
            .Argument<string?>("file", "The file; without it the pipe", null).File()
            .Option<MarkdownStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<MarkdownStyle>(typeof(MarkdownStyles))).Called("name")
            .Do(ShowMarkdown)
            .Example("cui markdown README.md", "A readme")
            .Example("llm \"What is a pipe?\" | cui markdown", "An answer that comes in pieces is shown while it comes"));

        cui.AddCommand("picture", "Shows a PNG, JPEG, GIF or BMP picture", c => c
            .Argument<string>("file", "The file").File()
            .Option<int?>("height", "The largest height", null).Check(h => h > 0, "must be more than 0").Called("rows")
            .Option<string?>("cut", "Only this part, in pixels: from the left, from the top, width, height", null).Called("x,y,w,h")
            .Option<int?>("turn", "Turn it to the right", null).Check(d => d is 0 or 90 or 180 or 270, "must be 90, 180 or 270").Called("degrees")
            .Option<UiColor?>("on", "A color behind transparent parts", null).Called("color")
            .Flag("gray", "Without colors")
            .Option<PixelStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<PixelStyle>(typeof(PixelStyles))).Called("name")
            .Do(ShowPicture)
            .Example("cui picture logo.png --height 12", "A small one")
            .Example("cui picture photo.jpg", "As large as the window, and upright")
            .Example("cui picture logo.png --on white", "A dark logo in a dark terminal")
            .Example("cui picture boat.gif", "Moves until you press a key"));
    }

    private static string Text(string? file) =>
        Source.Piped(file) ?? throw new UiAppException("Nothing to show. Give a file, or send something through a pipe.", 2);

    private static async Task ShowMarkdown(string? file, MarkdownStyle? style)
    {
        // What is written slowly is shown while it comes. A file, a pipe and an own width take the whole text.
        if (file is null or "-" && Pipe.IsThere && UI.Output.IsInteractive && !Program.HasOwnWidth) await UI.Markdown(Pieces(), style).ConfigureAwait(false);
        else Program.Print(new Markdown(Text(file)).Style(style ?? MarkdownStyles.Page));
    }

    /// <summary>What the pipe has, as soon as it has something.</summary>
    private static async IAsyncEnumerable<string> Pieces()
    {
        using StreamReader reader = Pipe.Read();
        var part = new char[4096];
        while (await reader.ReadAsync(part).ConfigureAwait(false) is > 0 and int length) yield return new string(part, 0, length);
    }

    private static void Code(string? file, string? language, string? lines, string? mark, bool numbers, string? title, CodeStyle? style)
    {
        var code = new CodeBlock(Text(file), language ?? Path.GetFileName(file) ?? "");
        if (style is not null) code.Style(style);
        if (numbers) code.LineNumbers();
        if (lines is not null)
        {
            string[] parts = lines.Split('-', 2, StringSplitOptions.TrimEntries);
            int from = Line(parts[0], 1), to = Line(parts[^1], int.MaxValue);
            code.Only(from, Math.Max(from, to));
        }

        if (mark is not null) code.Highlight([.. mark.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(m => Line(m, 1))]);
        if (title is not null) code.Title(title);
        Program.Print(code);
    }

    // "10-" goes to the end and "-20" begins at the first line.
    private static int Line(string text, int open) => text.Length == 0
        ? open
        : int.TryParse(text, out int line) && line > 0 ? line : throw new UiAppException($"\"{text}\" is not a line. Write lines like 10-20.", 2);

    private static void Json(string? file, int? depth, string? hide, string? title, JsonStyle? style, bool browse)
    {
        JsonView view;
        try
        {
            view = JsonView.From(Text(file));
        }
        catch (Exception e) when (e is JsonException or FormatException or ArgumentException)
        {
            throw new UiAppException($"This is not correct JSON. {e.Message}", 2);
        }

        if (depth is not null) view.Depth(depth.Value);
        if (hide is not null) view.Hide(hide.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        if (title is not null) view.Title(title);
        if (style is not null) view.Style(style);
        if (browse && UI.Output.IsInteractive) UI.Browse(view);
        else Program.Print(view);
    }

    private static void Diff(string? before, string? after, int? context, DiffStyle? style)
    {
        if (before is not null && after is null) throw new UiAppException("Give two files, or send a patch through the pipe.", 2);
        DiffView view = before is null ? DiffView.FromPatch(Text(null)) : DiffView.Of(Text(before), Text(after)).Language(Path.GetFileName(after)!);
        if (context is not null) view.Context(context.Value);
        if (style is not null) view.Style(style);
        Program.Print(view);
    }

    /// <summary>Shows a picture, as large as the window. One that moves goes on until a key is pressed.</summary>
    public static void ShowPicture(string file, int? height = null, string? cut = null, int? turn = null, UiColor? on = null, bool gray = false, PixelStyle? style = null)
    {
        Picture picture;
        try
        {
            picture = Source.Read(file, path => Picture.Load(path));
        }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException or FormatException)
        {
            throw new UiAppException(e.Message, 1);
        }

        if (height is not null) picture.MaxHeight(height.Value);
        if (cut is not null) Cut(picture, cut);
        if (turn is not null) picture.Turn(turn.Value);
        if (on is not null) picture.On(on.Value);
        if (gray) picture.Gray();
        if (style is not null) picture.Style(style);
        if (picture.Moves && UI.Terminal.CanMove && !Console.IsInputRedirected) Play(picture);
        else Program.Print(picture);
    }

    private static void Cut(Picture picture, string part)
    {
        string[] parts = Source.Parts(part);
        var numbers = new int[4];
        bool isRight = parts.Length == 4;
        for (int i = 0; isRight && i < 4; i++) isRight = int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out numbers[i]);
        if (!isRight) throw new UiAppException($"\"{part}\" is not a part of a picture. Write four numbers: from the left, from the top, width and height, for example 10,20,300,200.", 2);
        (int width, int height) = picture.Pixels;
        try
        {
            picture.Cut(numbers[0], numbers[1], numbers[2], numbers[3]);
        }
        catch (ArgumentOutOfRangeException)
        {
            throw new UiAppException($"{part} is not inside the picture. It has {width} x {height} pixels.", 2);
        }
    }

    /// <summary>Shows a picture that moves until a key is pressed.</summary>
    private static void Play(Picture picture)
    {
        UiComponent placed = Program.Placed(picture);
        UI.Live(live =>
        {
            live.Show(new Stack(placed, UI.Markup("<muted>Press any key to go on</>")));
            while (!Console.KeyAvailable) Thread.Sleep(30);
            Console.ReadKey(intercept: true);
            live.Show(placed);
        });
    }
}
