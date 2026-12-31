using System.Text;
using Consolette.Showcase.Catalog.Site;

namespace Consolette.Showcase.Catalog;

// The programs to copy: a film of each one, and below it the whole file.
internal sealed partial class SiteWriter
{
    private const string ProgramsFile = "programs.html", ProgramFilms = "programs";

    /// <summary>What people type when they look for one of the programs.</summary>
    private static readonly Dictionary<string, string[]> WordsFor = new()
    {
        ["chat"] = ["chat", "ai", "llm", "model", "assistant", "chat completions", "streaming", "conversation"],
        ["dashboard"] = ["cards", "live numbers", "metrics", "threads"],
        ["setup"] = ["wizard", "settings", "configuration", "json", "form"],
        ["deploy"] = ["deployment", "release", "publish", "pipeline", "rollback", "undo"],
        ["logs"] = ["log viewer", "log file", "tail", "follow", "errors", "filter"],
    };

    private void ProgramsPage()
    {
        IReadOnlyList<ProgramToCopy> programs = ProgramToCopy.All();
        const string Description = "Whole programs for the terminal to copy: a chat with an AI model, a dashboard, a setup, a deployment and a log that grows. Each one is a single file of C# with fewer than 100 lines.";
        Index("page", "Programs to copy", ProgramsFile, "", Description, ["programs", "copy", "sample", "starter", "template", "single file", "dotnet run"]);
        var body = new StringBuilder("<section class=\"hero ground\"><div class=\"full\"><h1>Programs to copy</h1>")
            .Append("<p class=\"lead\">Useful as they are, and short enough to read. Each one is a single file with fewer than 100 lines: copy it, start it, change what you need.</p></div></section>\n");
        Directory.CreateDirectory(Path.Combine(_directory, ProgramFilms));
        foreach (ProgramToCopy program in programs)
        {
            Index("example", program.Title, $"{ProgramsFile}#{program.Name}", "Programs", program.About, WordsFor.GetValueOrDefault(program.Name));
            Save($"{ProgramFilms}/{program.Name}.svg", program.Film);
            bool isNew = _new.IsIn(program);
            body.Append($"<section class=\"board ground\"><div class=\"full\"><h2 id=\"{program.Name}\"><a href=\"#{program.Name}\">{SiteText.Escape(program.Title)}</a>{SoonHtml(isNew)}</h2><p>{SiteMarkdown.Inline(program.About)}</p>")
                .Append(FilmHtml(program)).Append(FileHtml(program.Code, program.Name + "-code", isNew)).Append("</div></section>\n");
        }

        Page(ProgramsFile, "Programs to copy", Description, body.ToString(), Kind.Show, PlainLink(ProgramsFile));
        _plain.Add(new PlainPage(Start, "Programs to copy", PlainOf(ProgramsFile), Description, string.Concat(programs.Select(program =>
            $"## {program.Title}{SoonText(_new.IsIn(program))}\n\n{program.About} {PlainFile(program.Code)}"))));
    }

    private static string FilmHtml(ProgramToCopy program)
    {
        // The size is in the picture, so the page does not jump when it comes.
        string size = program.Film[program.Film.IndexOf(" width=", StringComparison.Ordinal)..program.Film.IndexOf(" viewBox=", StringComparison.Ordinal)];
        return $"<img class=\"film\" src=\"{ProgramFilms}/{program.Name}.svg\"{size} loading=\"lazy\" alt=\"A film of {program.Code.File}. {SiteText.Escape(program.About)}\">";
    }
}
