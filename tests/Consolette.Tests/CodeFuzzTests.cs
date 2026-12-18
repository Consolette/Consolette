using System.Text;

namespace Consolette.Tests;

/// <summary>Random and nasty texts for everything that reads a text. Nothing throws, nothing is lost, nothing is slow.</summary>
public class CodeFuzzTests
{
    private static readonly string[] Languages =
        ["csharp", "json", "xml", "html", "yaml", "sql", "sh", "powershell", "python", "javascript", "typescript", "go", "rust", "diff", "", "klingon",
            "java", "kotlin", "swift", "c", "cpp", "php", "ruby", "css", "toml", "ini", "dockerfile", "fsharp", "vb", "lua", "dart", "scala"];

    private static readonly string[] Pieces =
    [
        "\"", "'", "`", "```", "~~~", "$\"", "$@\"", "@\"", "\"\"\"", "{", "}", "{{", "(", ")", "[", "]", "](", "![", "[^", "]:", "<", ">", "</", "/>", "<!--", "-->",
        "//", "/*", "*/", "#", "# ", "## ", "--", "---", "+++ ", "@@ -1,2 +1,2 @@", "@@", "*", "**", "***", "_", "__", "~~", "> ", ">", "- ", "1. ", "1) ", "- [ ] ", "- [x] ",
        "|", "|---|", ":-:", "|:-|", "===", "\\", "\\\n", "  \n", "\n", "\n\n", "\r\n", "\t", " ", "    ", ":", ";", ",", ".", "..", "=", "=>", "&", "&amp;", "&#27;", "&#x0;", "!",
        "a", "var", "if", "null", "true", "123", "0x1F", "1.5e-3", "1e", "name", "https://a.b/c", "http://", "<b>", "</b>", "<br>", "<a href=\"x\">", "<img alt='z'>", "語", "👩‍💻", "é",
        "\u001b[31m", "\u0000", "\u0007", "\ud83d", "\u200b", "at A.B(C d) in /x/y.cs:line 3", "+a", "-b", "\\ No newline", "END", "<<EOF", "@'", "'@", "r#\"", "\"#", "$(", "${", "$",
    ];

    private static string Random(Random random, int count)
    {
        var text = new StringBuilder();
        for (int i = 0; i < count; i++) text.Append(Pieces[random.Next(Pieces.Length)]);
        return text.ToString();
    }

    [Fact]
    public void The_colors_never_change_the_text()
    {
        var random = new Random(1);
        for (int i = 0; i < 1500; i++)
        {
            string text = Random(random, random.Next(1, 40));
            string plain = Shown.Text(new CodeBlock(text).Style(CodeStyles.Plain), 400);
            foreach (string language in Languages) Assert.Equal(plain, Shown.Text(new CodeBlock(text, language).Style(CodeStyles.Plain), 400));
        }
    }

    [Fact]
    public void Long_lines_lose_nothing()
    {
        var random = new Random(2);
        for (int i = 0; i < 3000; i++)
        {
            string text = Random(random, random.Next(1, 30));
            CodeBlock block = new CodeBlock(text, Languages[i % Languages.Length]).Style(CodeStyles.Plain);
            Assert.Equal(Letters(Shown.Text(block, 600)), Letters(Shown.Text(block, random.Next(2, 40))));
        }

        static string Letters(string text) => text.Replace("↪", "").Replace(" ", "").Replace("\n", "");
    }

    [Fact]
    public void Random_texts_never_throw()
    {
        var random = new Random(3);
        int[] widths = [1, 2, 7, 13, 30, 80, 200];
        for (int i = 0; i < 2500; i++)
        {
            string text = Random(random, random.Next(0, 50)), other = Random(random, random.Next(0, 50));
            int width = widths[random.Next(widths.Length)];
            UiComponent[] all =
            [
                new Markdown(text).Style(MarkdownStyles.All[i % MarkdownStyles.All.Count]).Addresses(i % 2 == 0),
                JsonView.From(text).Style(JsonStyles.All[i % JsonStyles.All.Count]),
                DiffView.FromPatch(text).Style(DiffStyles.All[i % DiffStyles.All.Count]),
                DiffView.Of(text, other).Style(DiffStyles.All[i % DiffStyles.All.Count]).Language(Languages[i % Languages.Length]).Context(i % 4),
                new CodeBlock(text, Languages[i % Languages.Length]).Style(CodeStyles.All[i % CodeStyles.All.Count]).Highlight(1, 3).Note(2, i % 90, other).From(i % 200),
                new ExceptionView(new Traced(text, other, new Traced(other, text))).Style(ExceptionStyles.All[i % ExceptionStyles.All.Count]).Full(i % 2 == 0),
                new TextPath(text).Style(PathStyles.All[i % PathStyles.All.Count]).Line(i % 3),
            ];
            foreach (UiComponent component in all)
            {
                try
                {
                    (int wide, _) = component.Measure(width);
                    Assert.True(wide <= width, $"{component.GetType().Name} wants {wide} of {width}");
                    Shown.Text(component, width);
                }
                catch (Exception error) when (error is not Xunit.Sdk.XunitException)
                {
                    Assert.Fail($"{component.GetType().Name} at {width}, round {i}: {error}\n{text}");
                }
            }
        }
    }

    [Theory]
    [InlineData("*a ", "a* ")]
    [InlineData("[", "]")]
    [InlineData("![", "](x)")]
    [InlineData("[a](", "b")]
    [InlineData("> ", "x")]
    [InlineData("- ", "x")]
    [InlineData("<b>", "</b>")]
    [InlineData("`a ``b ", "x")]
    [InlineData("**a _b ", "c")]
    [InlineData("|a", "\n|-")]
    [InlineData("<!--", "x")]
    [InlineData("&a", ";")]
    public void Nasty_markdown_is_not_slow(string start, string end)
    {
        string text = string.Concat(Enumerable.Repeat(start, 10_000)) + string.Concat(Enumerable.Repeat(end, 10_000));
        Speed.AssertFast(1000, () => new Markdown(text).Measure(80));
    }

    private sealed class Traced(string message, string trace, Exception? cause = null) : Exception(message, cause)
    {
        public override string StackTrace => trace;
    }
}
