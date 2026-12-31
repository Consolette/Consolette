using System.Net;
using System.Text.RegularExpressions;

namespace Consolette.Showcase.Catalog.Site;

/// <summary>
/// A program of samples/Programs with its film. What it does, how it is started and what a reader changes in it are lines of the README there, so
/// everything is written once.
/// </summary>
/// <param name="Name">"chat" for chat.cs.</param>
/// <param name="Title">What stands above its film.</param>
/// <param name="About">What it does.</param>
/// <param name="Code">The file.</param>
/// <param name="Film">The picture that plays, see tools/film.cs.</param>
internal sealed partial record ProgramToCopy(string Name, string Title, string About, CodeFile Code, string Film)
{
    [GeneratedRegex(@"^\| \[((\w+)\.cs)\]\(\1\) \| (.+) \| `(.+)` \|$", RegexOptions.Multiline)] private static partial Regex Line();
    [GeneratedRegex("<title>(.*?)</title>")] private static partial Regex TitleOf();

    /// <summary>All of them, in the order of the README.</summary>
    public static IReadOnlyList<ProgramToCopy> All()
    {
        string readme = Read("program:README.md");
        return [.. Line().Matches(readme).Select(line =>
        {
            string file = line.Groups[1].Value, name = line.Groups[2].Value, film = Read($"film:{name}.svg");
            string change = Regex.Match(readme, $@"^- \*\*{Regex.Escape(file)}\*\*: (.+)$", RegexOptions.Multiline).Groups[1].Value;
            var code = new CodeFile(file, line.Groups[4].Value, change, Read("program:" + file).Trim());
            return new ProgramToCopy(name, WebUtility.HtmlDecode(TitleOf().Match(film).Groups[1].Value), line.Groups[3].Value, code, film);
        })];
    }

    private static string Read(string name) => SiteGenerator.ReadEmbedded(name).ReplaceLineEndings("\n");
}
