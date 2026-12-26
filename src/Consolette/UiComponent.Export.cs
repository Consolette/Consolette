using System.Text;
using Consolette.Rendering;

namespace Consolette;

// Everything that can be shown can also be kept: as a picture, a web page or a text.
public partial class UiComponent
{
    /// <summary>
    /// The component as an SVG picture of a terminal window, in the colors of the current theme. A title adds a title bar.
    /// </summary>
    public string ToSvg(int width = 80, StyledLine? title = null) => ScreenText.Svg(PictureSheet.Without(() => Draw(width)), ThemeManager.Current, title?.PlainText);

    /// <summary>
    /// Saves the component. The ending of the file says how: <c>.svg</c> a picture, <c>.html</c> a web page, <c>.md</c> Markdown,
    /// <c>.txt</c> plain text, <c>.ansi</c> text with color codes for <c>cat</c>.
    /// </summary>
    public void Save(string path, int width = 80, StyledLine? title = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        string content = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".svg" => ToSvg(width, title),
            ".html" or ".htm" => Page(ToHtml(width), title?.PlainText ?? Path.GetFileNameWithoutExtension(path)),
            ".md" or ".markdown" => Fence(ToText(width), title?.PlainText),
            ".txt" or ".log" => ToText(width) + "\n",
            ".ansi" or ".ans" => ToAnsi(width) + "\n",
            var other => throw new ArgumentException($"Cannot save as \"{other}\". Use .svg, .html, .md, .txt or .ansi.", nameof(path)),
        };
        if (Path.GetDirectoryName(path) is { Length: > 0 } folder) Directory.CreateDirectory(folder);
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static string Page(string body, string title)
    {
        UiTheme theme = ThemeManager.Current;
        string page = ScreenText.Hex(ScreenText.PageColor(theme), theme), name = System.Net.WebUtility.HtmlEncode(title);
        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1">
            <title>{{name}}</title>
            <style>
            body { margin: 0; background: {{page}}; }
            pre { margin: 0; padding: 24px; overflow-x: auto; font: 15px/1.25 ui-monospace, SFMono-Regular, Menlo, Consolas, "DejaVu Sans Mono", monospace; }
            </style>
            </head>
            <body>
            {{body}}
            </body>
            </html>

            """.ReplaceLineEndings("\n");
    }

    /// <summary>A block of code in Markdown. Its fence is longer than every row of ` in the text.</summary>
    private static string Fence(string text, string? title)
    {
        int longest = 0, run = 0;
        foreach (char c in text) longest = Math.Max(longest, run = c == '`' ? run + 1 : 0);
        string fence = new('`', Math.Max(3, longest + 1));
        return (string.IsNullOrEmpty(title) ? "" : $"## {title.ReplaceLineEndings(" ")}\n\n") + $"{fence}text\n{text}\n{fence}\n";
    }
}
