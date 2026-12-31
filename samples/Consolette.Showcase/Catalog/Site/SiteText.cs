using System.Text;
using System.Text.RegularExpressions;

namespace Consolette.Showcase.Catalog.Site;

/// <summary>Small tools for text in HTML, and the colors of code.</summary>
internal static partial class SiteText
{
    public static string Escape(string text) =>
        text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    /// <summary>The names of the parts of a page that its script looks for. No example and no heading may have one of them.</summary>
    public static readonly HashSet<string> PartNames =
        ["columncount", "content", "filter", "monitor", "padname", "scheme", "search", "spoken", "theme", "themepick", "try", "width"];

    /// <summary>A name for addresses: "Table, first three" becomes "table-first-three".</summary>
    public static string Slug(string text)
    {
        string slug = NotInAddress().Replace(text.ToLowerInvariant().Replace("#", "-sharp"), "-").Trim('-');
        return slug.Length == 0 ? "part" : slug;
    }

    /// <summary>A block of code with colors. The text inside is exactly the code.</summary>
    public static string Code(string code, string language = "csharp") =>
        $"<pre class=\"source\" tabindex=\"0\"{(language is "csharp" ? "" : $" data-language=\"{Escape(language)}\"")}><code>{Colored(code.Trim('\n'), language)}</code></pre>";

    public static string Colored(string code, string language)
    {
        Regex? words = language.ToLowerInvariant() switch
        {
            "csharp" or "cs" or "c#" => CSharp(),
            "sh" or "bash" or "zsh" or "fish" or "shell" or "console" or "powershell" or "pwsh" or "ps1" => Shell(),
            _ => null,
        };
        if (words is null) return Escape(code);
        var html = new StringBuilder();
        int at = 0;
        foreach (Match match in words.Matches(code))
        {
            html.Append(Escape(code[at..match.Index]));
            // The name of the group that matched is the class: c comment, s string, k keyword, n number, t type, m method.
            string kind = match.Groups.Cast<Group>().Skip(1).First(g => g.Success).Name;
            html.Append($"<b class={kind}>{Escape(match.Value)}</b>"); // short, because the site has more than forty thousand of them
            at = match.Index + match.Length;
        }

        return html.Append(Escape(code[at..])).ToString();
    }

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NotInAddress();

    /// <summary>
    /// The words of C# that get a color. play.js uses the same text for the code that changes in the browser, so there is no blank and no
    /// comment in it.
    /// </summary>
    internal const string CSharpWords =
        """"(?<c>//[^\n]*|/\*.*?\*/)""""
        + """"|(?<s>\$*\"\"\".*?\"\"\"|\$?@?"(?:\\.|[^"\\\n])*"|'(?:\\.|[^'\\\n])+')""""
        + """"|(?<k>\b(?:using|new|var|foreach|for|in|if|else|while|return|await|async|static|public|sealed|record|class|with|string|int|double|bool|decimal|char|object|true|false|null|switch|is|not|and|or|throw|try|catch|finally|void|namespace|params|out|ref|this)\b)""""
        + """"|(?<n>\b\d[\d_]*(?:\.\d+)?[dfmL]?\b)""""
        + """"|(?<m>(?<=\.)[A-Z]\w*(?=\s*(?:<[\w,\s?]+>)?\())""""
        + """"|(?<t>(?<![.\w])[A-Z]\w*)"""";

    [GeneratedRegex(CSharpWords, RegexOptions.Singleline)]
    private static partial Regex CSharp();

    [GeneratedRegex("""
        (?<c>(?<=^|\s)\#[^\n]*)
        |(?<s>"(?:[\\`].|[^"\\`])*"|'[^'\n]*')
        |(?<t>\$\{?\w+\}?)
        |(?<m>(?<=^|\n|[|;(]\s*|&&\s*)[A-Za-z][\w./-]*)
        |(?<k>(?<=\s)--?[A-Za-z][\w-]*)
        """, RegexOptions.IgnorePatternWhitespace | RegexOptions.Singleline)]
    private static partial Regex Shell();
}
