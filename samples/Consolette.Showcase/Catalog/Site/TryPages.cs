using System.IO.Compression;
using Consolette.Playground;
using Consolette.Showcase.Catalog.Site;

namespace Consolette.Showcase.Catalog;

// Everything that a visitor can try out: "Try it" on the page of a component, the page "Playground" and the living example of the
// start page. All of it needs the program of samples/Consolette.Web. A site without the program has none of these parts.
internal sealed partial class SiteWriter
{
    private const string PlaygroundFile = "playground.html", ProgramFolder = "play";

    /// <summary>Is only visible when the browser can run the program, see site.js.</summary>
    private const string OnlyLiving = " data-living-only hidden";

    /// <summary>The folder "_framework" of the published program, or null.</summary>
    private readonly string? _program;

    private bool HasProgram => _program is not null;

    /// <summary>
    /// The question of the start page. It becomes a real one when somebody presses a key on it. The same question is in the playground, a
    /// test compares the two.
    /// </summary>
    internal static Example Living { get; } = Example.Of("Home", "Ask a question", "", () => new Select<string>("Which city?").Items(SampleData.cities),
        code: "var city = UI.Select(\"Which city?\", cities);");

    /// <summary>True for a component with something to change or to press.</summary>
    private static bool CanTry(Topic topic) => PlayPanel.Has(topic.Name);

    private static string FindProgram(string folder)
    {
        string framework = Path.Combine(folder, "wwwroot", "_framework");
        return File.Exists(Path.Combine(framework, "dotnet.js")) ? framework
            : throw new ArgumentException($"There is no program in '{folder}'. Make it with: dotnet publish samples/Consolette.Web -c Release -o {folder}", nameof(folder));
    }

    /// <summary>
    /// Copies the program. The large files are packed here and unpacked by play.js, so they are small from every web server, also from
    /// one that does not pack anything. The ending "bin" keeps a server from unpacking them by itself.
    /// </summary>
    private void CopyProgram()
    {
        string target = Path.Combine(_directory, ProgramFolder);
        if (Directory.Exists(target)) Directory.Delete(target, recursive: true); // the names change with every version
        Directory.CreateDirectory(target);
        string used = File.ReadAllText(Path.Combine(_program!, "dotnet.js")); // the folder can have files of an older version too
        foreach (string file in Directory.GetFiles(_program!))
        {
            string name = Path.GetFileName(file);
            if (name != "dotnet.js" && !used.Contains($"\"{name}\"", StringComparison.Ordinal)) continue;
            if (!name.EndsWith(".wasm", StringComparison.Ordinal))
            {
                File.Copy(file, Path.Combine(target, name));
                continue;
            }

            using FileStream whole = File.OpenRead(file), packed = File.Create(Path.Combine(target, name + ".bin"));
            using var zip = new GZipStream(packed, CompressionLevel.SmallestSize);
            whole.CopyTo(zip);
        }

        Save("play.css", SiteGenerator.ReadEmbedded("play.css"));
        Save("play.js", SiteGenerator.ReadEmbedded("play.js").Replace("\"CODE\"", Quote(SiteText.CSharpWords), StringComparison.Ordinal));
    }

    /// <summary>The button on the page of a component.</summary>
    private const string TryIt = $"<p class=\"start\"{OnlyLiving}><button type=\"button\" class=\"button\" data-start>Try it</button><span>Change it, press keys and take the code.</span></p>";

    /// <summary>The place where the living component comes.</summary>
    private static string TryHere(string component) =>
        $"<section id=\"try\" class=\"play ground\" data-component=\"{SiteText.Escape(component)}\" aria-label=\"Try it\" hidden></section>";

    /// <summary>The link that opens the living component with this look. Only for a look that the playground has too.</summary>
    private string TryLook(Topic topic, Example look)
    {
        if (!HasProgram || !CanTry(topic) || LookOf(look) != topic.Name + "Styles") return "";
        string name = look.Description.Split('.')[1];
        return Playbook.Open(topic.Name).Knobs.Any(k => k.Name == "Style" && k.Choices.Contains(name))
            ? $"<a class=\"small\" href=\"#try?Style={name}\" aria-label=\"Try the look {name}\"{OnlyLiving}>Try</a>" : "";
    }

    /// <summary>With these somebody can begin who does not know the names yet.</summary>
    internal static readonly string[] Starts = ["Table", "LineChart", "Select", "Heatmap", "Calendar", "Banner"];

    private void PlaygroundPage()
    {
        const string Description = "Every component in your browser: change it, use it with the keys and take the code.";
        Index("page", "Playground", PlaygroundFile, "", Description, ["try", "online", "demo", "sandbox", "live editor"]);
        string cannot = "This needs a web server and a browser of the last years. <a href=\"components.html\">The list of components</a> shows pictures of everything.";
        Page(PlaygroundFile, "Playground", Description,
            $"<div class=\"intro gallery ground cells\"><h1>Playground</h1><p class=\"lead\" data-no-living>{cannot}</p>"
            + $"<div class=\"start\"{OnlyLiving}><p class=\"lead\">Choose a component. Change it, use it with the keys and take the code. The library itself runs in this page.</p>"
            + "<p><a class=\"button\" href=\"#try\">Start</a></p><section class=\"group\"><h2>Or begin with one of these</h2><div class=\"tiles\">"
            + string.Concat(_topics.Where(t => Starts.Contains(t.Name)).Select(t => Cover(t, t.Blurb, "#" + Path.GetFileNameWithoutExtension(t.File)))) + "</div></section></div></div>\n"
            + $"<section id=\"try\" class=\"play ground\" data-first=\"{(_topics.Find(t => t.Name == "Table") ?? _topics.First(CanTry)).Name}\" aria-label=\"The component\" hidden></section>",
            Kind.Play, "<link rel=\"stylesheet\" href=\"play.css\">\n");
    }

    /// <summary>
    /// The list of the components in the menu of the playground. Without the program a link goes to the page of the component, with it
    /// the component opens here.
    /// </summary>
    private static string PlayLink(Topic topic) => CanTry(topic)
        ? $"<a href=\"{topic.File}\" data-play=\"{SiteText.Escape(topic.Name)}\" data-blurb=\"{SiteText.Escape(topic.Blurb)}\" data-words=\"{SiteText.Escape(string.Join(", ", Related.Of.GetValueOrDefault(topic.Name)?.Words ?? []))}\">{SiteText.Escape(topic.Name)}</a>"
        : "";

    private static string PlayFilter =>
        $"<div class=\"filter\"{OnlyLiving}><input id=\"filter\" type=\"search\" aria-label=\"Filter the components\" placeholder=\"Filter\" autocomplete=\"off\" spellcheck=\"false\"></div>";
}
