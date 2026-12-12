using System.Text.Json;

namespace Consolette.Cli;

/// <summary>The commands that show files: source code, JSON, changes, Markdown and pictures.</summary>
internal static class CodeCommands
{
    public static void Add(UiCommand cui)
    {
        cui.Command("code", "Shows source code with colors", c => c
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

        cui.Command("json", "Shows JSON with colors", c => c
            .Argument<string?>("file", "The file; without it the pipe", null).File()
            .Option<int?>("depth|d", "Show only so many levels", null).Check(d => d > 0, "must be more than 0").Called("levels")
            .Option<string?>("hide", "Show the values of these names as dots", null).Called("a,b")
            .Option<string?>("title|t", "A title", null)
            .Option<JsonStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<JsonStyle>(typeof(JsonStyles))).Called("name")
            .Do(Json)
            .Example("curl -s https://api.github.com/users/dotnet | cui json", "An answer of a server")
            .Example("cui json settings.json --hide password,token", "Without secrets"));

        cui.Command("diff", "Shows the changes between two files, or a patch", c => c
            .Argument<string?>("before", "The old file; without files a patch from the pipe", null).File()
            .Argument<string?>("after", "The new file", null).File()
            .Option<int?>("context", "How many equal lines around a change", null).Called("lines")
            .Option<DiffStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<DiffStyle>(typeof(DiffStyles))).Called("name")
            .Do(Diff)
            .Example("git diff | cui diff --style SideBySide", "The changes of a project")
            .Example("cui diff old.json new.json", "Two files"));

        cui.Command("markdown", "Shows a Markdown file", c => c
            .Argument<string?>("file", "The file; without it the pipe", null).File()
            .Option<MarkdownStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<MarkdownStyle>(typeof(MarkdownStyles))).Called("name")
            .Do((file, style) => Program.Print(new Markdown(Text(file)).Style(style ?? MarkdownStyles.Page)))
            .Example("cui markdown README.md", "A readme"));

        cui.Command("picture", "Shows a PNG or BMP picture", c => c
            .Argument<string>("file", "The file").File()
            .Option<int?>("height", "The largest height", null).Check(h => h > 0, "must be more than 0").Called("rows")
            .Flag("gray", "Without colors")
            .Option<PixelStyle?>("style|s", "How it looks", null).OneOf(Styles.Of<PixelStyle>(typeof(PixelStyles))).Called("name")
            .Do(Show)
            .Example("cui picture logo.png --height 12", "A small one"));
    }

    private static string Text(string? file) =>
        Source.Piped(file) ?? throw new UiAppException("Nothing to show. Give a file, or send something through a pipe.", 2);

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
        if (title is not null) code.Title(UI.Markup(title));
        Program.Print(code);
    }

    // "10-" goes to the end and "-20" begins at the first line.
    private static int Line(string text, int open) => text.Length == 0
        ? open
        : int.TryParse(text, out int line) && line > 0 ? line : throw new UiAppException($"\"{text}\" is not a line. Write lines like 10-20.", 2);

    private static void Json(string? file, int? depth, string? hide, string? title, JsonStyle? style)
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
        if (title is not null) view.Title(UI.Markup(title));
        if (style is not null) view.Style(style);
        Program.Print(view);
    }

    private static void Diff(string? before, string? after, int? context, DiffStyle? style)
    {
        if (before is not null && after is null) throw new UiAppException("Give two files, or send a patch through the pipe.", 2);
        DiffView view = before is null ? DiffView.FromPatch(Text(null)) : DiffView.Of(Text(before), Text(after)).Language(Path.GetFileName(after)!);
        if (context is not null) view.Context(context.Value);
        if (style is not null) view.Style(style);
        Program.Print(view);
    }

    private static void Show(string file, int? height, bool gray, PixelStyle? style)
    {
        if (!File.Exists(file)) throw new UiAppException($"There is no file \"{file}\".", 2);
        Picture picture;
        try
        {
            picture = Picture.Load(file);
        }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException or FormatException)
        {
            throw new UiAppException(e.Message, 1);
        }

        if (height is not null) picture.MaxHeight(height.Value);
        if (gray) picture.Gray();
        if (style is not null) picture.Style(style);
        Program.Print(picture);
    }
}
