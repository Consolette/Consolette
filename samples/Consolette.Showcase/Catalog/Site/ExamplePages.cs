using System.Text;
using System.Text.RegularExpressions;
using Consolette.Showcase.Catalog.Reference;
using Consolette.Showcase.Catalog.Site;

namespace Consolette.Showcase.Catalog;

// The pages that show examples: one per component, and one with a picture of every component.
internal sealed partial class SiteWriter
{
    /// <summary>The windows in which an example is drawn: a usual one, and a narrow one for phones and small boxes.</summary>
    private static readonly int[] Usual = [64, 40];

    /// <summary>The same for the examples of the start page: the half of its columns, and a phone.</summary>
    private static readonly int[] Halves = [58, 44];

    private const string ComponentsFile = "components.html";

    /// <summary>A component with at least this many looks shows some of them at the top of its page.</summary>
    private const int ManyLooks = 8;

    private readonly Dictionary<Example, SitePicture> _drawn = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Topic, Dictionary<object, string>> _ids = new(ReferenceEqualityComparer.Instance);

    private SitePicture Drawn(Example example)
    {
        if (!_drawn.TryGetValue(example, out SitePicture? picture))
        {
            int most = MostPictures(example);
            _drawn[example] = picture = _book.Draw((theme, width) => example.DrawFilm(theme, width, most), example.Component is "Home" or "Dashboards" ? Halves : Usual, example.Theme);
        }

        return picture;
    }

    /// <summary>
    /// The page holds every picture of a film, so it has only some of them: about seven in a second, at most twenty. The film takes the
    /// same time. A film without an end, such as a spinner or the light of a skeleton, keeps all of its pictures, or it would stumble.
    /// </summary>
    private static int MostPictures(Example example) => Math.Clamp(example.Film(UiThemes.Aurora).Sum(step => step.Milliseconds) / 150, 16, 20);

    /// <summary>"TableStyles.Rounded" is one look of many, all others are examples.</summary>
    private static string? LookOf(Example example) =>
        LookName().Match(example.Description ?? "") is { Success: true } match ? match.Groups[1].Value : null;

    [GeneratedRegex(@"^(\w+Styles)\.\w+$")] private static partial Regex LookName();
    [GeneratedRegex(@"\b(servers|project|load|sales|serverLog)\b")] private static partial Regex SampleName();
    [GeneratedRegex("<a [^>]*>|</a>")] private static partial Regex Anchor();

    /// <summary>The addresses on the page of a component: of every example and of every class with looks.</summary>
    private Dictionary<object, string> Ids(Topic topic)
    {
        if (_ids.TryGetValue(topic, out Dictionary<object, string>? ids)) return ids;
        _ids[topic] = ids = [];
        var taken = new HashSet<string>(SiteText.PartNames) { SimilarPart, OptionsPart };
        void Take(object owner, string name)
        {
            string id = SiteText.Slug(name);
            for (int n = 2; !taken.Add(id); n++) id = $"{SiteText.Slug(name)}-{n}";
            ids[owner] = id;
        }

        foreach (string looks in topic.Examples.Select(LookOf).OfType<string>().Distinct()) Take(looks, looks);
        foreach (Example example in topic.Examples) if (!ids.ContainsKey(example)) Take(example, example.Name);
        return ids;
    }

    private void TopicPage(Topic topic)
    {
        Dictionary<object, string> ids = Ids(topic);
        List<Example> looks = [.. topic.Examples.Where(e => LookOf(e) is not null)], themes = [.. topic.Examples.Where(e => e.Theme is not null && LookOf(e) is null)];
        List<Example> parts = [.. topic.Examples.Except(looks)];
        bool themePage = themes.Count == parts.Count && themes.Select(e => e.Theme).Distinct().Count() > 5; // a photo has one theme too, but only to keep its colors
        List<(Topic Topic, string When)> similar = SimilarTo(topic);
        Index("component", topic.Name, topic.File, topic.Group, topic.Blurb, Related.Of.GetValueOrDefault(topic.Name)?.Words ?? [], similar.Select(s => (s.Topic.Name, s.When)));

        bool canTry = HasProgram && CanTry(topic);
        var about = new StringBuilder($"<p class=\"crumb\"><a href=\"{ComponentsFile}#{GroupId(topic.Group)}\">{SiteText.Escape(topic.Group)}</a></p><h1>{SiteText.Escape(topic.Name)}{SoonHtml(OptionLists.Of(topic.Name).Any(list => list.Name == topic.Name && _new.Has(list.Type)))}</h1><p class=\"lead\">{SiteText.Escape(topic.Blurb)}</p>");
        string options = OptionsHtml(topic.Name, topic.File, topic.Examples.Where(e => LookOf(e) is not null).DistinctBy(e => e.Description).ToDictionary(e => e.Description, e => ids[e]));
        if (canTry) about.Append(TryIt);
        var toAll = NameLists.Of(topic.Name).Select(list => (list.IsFirst, list.Id, list.Title)).ToList();
        if (options.Length > 0) toAll.Insert(toAll.Count(list => list.IsFirst), (false, OptionsPart, $"All {OptionLists.Of(topic.Name).Where(list => list.Kind != ListKind.Everywhere).Sum(list => list.Options.Count)} options"));
        if (toAll.Count > 0) about.Append("<p class=\"toall\">").AppendJoin(" ", toAll.Select(list => $"<a href=\"#{list.Id}\">{list.Title}</a>")).Append("</p>");
        if (similar.Count > 0) about.Append("<p class=\"near\">Similar: ").AppendJoin(" ", similar.Select(s => $"<a href=\"{s.Topic.File}\" title=\"{SiteText.Escape(s.When)}\">{SiteText.Escape(s.Topic.Name)}</a>")).Append("</p>");
        var body = new StringBuilder(themePage || parts.Count == 0 ? $"<div class=\"intro ground\">{about}</div>\n" : OpeningHtml(parts[0], ids[parts[0]], about.ToString()));
        if (canTry) body.Append(TryHere(topic.Name));
        body.Append("<div class=\"body\">");
        if (themePage) body.Append("<p>Press a button to use the theme for all pictures of this website. The program itself takes it with <code>UI.Theme</code>.</p>");
        int listed = body.Length; // the list of the parts comes here, when all of them are known
        var here = new List<(string Id, string Text)>();
        string page = topic.File;
        if (themePage) body.Append("<div class=\"tiles\">");
        for (int i = 0; i < parts.Count; i++)
        {
            Example example = parts[i];
            string id = ids[example];
            Index("example", example.Name, $"{page}#{id}", topic.Name, example.Description ?? "");
            if (!themePage) here.Add((id, example.Name));
            if (i > 0 || themePage) body.Append(ExampleHtml(example, id, themePage ? "h2" : "h3", themePage)); // the first one stands at the top
            else body.Append(NamesHtml(topic.Name, page, isFirst: true, here)).Append(SomeLooks(topic, looks));
        }

        if (themePage) body.Append("</div>");
        if (parts.Any(e => SampleName().IsMatch(e.Code ?? ""))) body.Append(SampleDataHtml());
        foreach (var group in looks.GroupBy(e => LookOf(e)!))
        {
            string id = ids[group.Key];
            int columns = group.Max(e => Drawn(e).Columns);
            Index("looks", group.Key, $"{page}#{id}", topic.Name, $"{group.Count()} looks");
            here.Add((id, $"{group.Count()} looks" + (group.Key == topic.Name + "Styles" ? "" : $" of {group.Key[..^6]}")));
            body.Append($"<h2 id=\"{id}\"><a href=\"#{id}\">{group.Key}</a></h2><p>{group.Count()} ready-made looks. Take one with <code>.Style({group.Key}.{SiteText.Escape(group.First().Description.Split('.')[1])})</code>, or start from one and change what you want.</p>");
            // All pictures of one grid have letters of the same size.
            int largest = group.Max(e => Drawn(e).Cuts[^1].Columns);
            body.Append($"<div class=\"tiles{(columns <= 26 ? " tight" : "")}\" style=\"--m:{largest}\">");
            foreach (Example example in group)
            {
                string own = ids[example];
                Index("look", example.Description, $"{page}#{own}", topic.Name);
                body.Append(ExampleHtml(example, own, "h3", tile: true, tools: TryLook(topic, example)));
            }

            body.Append("</div>");
        }

        if (topic.Examples.Count == 0) body.Append("<p>There are no examples yet.</p>");
        body.Append(NamesHtml(topic.Name, page, isFirst: false, here));
        if (options.Length > 0)
        {
            here.Add((OptionsPart, "All options"));
            body.Append(options);
        }

        if (similar.Count > 0)
        {
            here.Add((SimilarPart, "Similar components"));
            body.Append($"<h2 id=\"{SimilarPart}\"><a href=\"#{SimilarPart}\">Similar components</a></h2><div class=\"tiles names-below\">")
                .AppendJoin("", similar.Take(4).Select(s => Cover(s.Topic, char.ToUpperInvariant(s.When[0]) + s.When[1..] + "."))).Append("</div>");
        }

        body.Append(Pager(topic));
        string blurb = topic.Blurb.Length > 0 ? topic.Blurb : $"Examples of {topic.Name}.";
        Page(topic.File, topic.Name, $"{blurb} {topic.Examples.Count} examples with code for .NET.", body.Insert(listed, OnThisPage(here)).Append("</div>").ToString(), Kind.Component, PlainLink(topic.File));
        PlainTopic(topic);
    }

    /// <summary>The address of the part with the similar components. No example has it, see <see cref="Ids"/>.</summary>
    private const string SimilarPart = "similar";

    /// <summary>The components that can fit better than this one, see <see cref="Related"/>.</summary>
    private List<(Topic Topic, string When)> SimilarTo(Topic topic) =>
        [.. (Related.Of.GetValueOrDefault(topic.Name)?.Similar ?? []).Select(s => (_topics.Find(t => t.Name == s.Name)!, s.When)).Where(s => s.Item1 is not null)];

    /// <summary>
    /// The first looks in a row, because the full list of them is far below the examples. Their pictures are there too, so site.js copies
    /// them from there.
    /// </summary>
    private string SomeLooks(Topic topic, List<Example> looks)
    {
        if (looks.Count < ManyLooks) return "";
        Dictionary<object, string> ids = Ids(topic);
        string all = ids[LookOf(looks[0])!];
        return $"<div class=\"strip\"><p><span>{looks.Count} looks</span><a href=\"#{all}\">See them all</a></p><div>{string.Concat(looks.Take(6).Select(look => $"<a class=\"thumb\" href=\"#{ids[look]}\"><div class=\"screen\" aria-hidden=\"true\"></div><span class=\"what\">{SiteText.Escape(look.Name)}</span></a>"))}</div></div>";
    }

    private static string GroupId(string group) => "group-" + SiteText.Slug(group);

    private string Pager(Topic topic)
    {
        int at = _topics.IndexOf(topic);
        string Link(int to, string kind, string label) => to < 0 || to >= _topics.Count ? "<span></span>"
            : $"<a class=\"{kind}\" rel=\"{kind}\" href=\"{_topics[to].File}\"><small>{label}</small>{SiteText.Escape(_topics[to].Name)}</a>";
        return $"<div class=\"pager\">{Link(at - 1, "prev", "Before")}{Link(at + 1, "next", "Next")}</div>";
    }

    // ------------------------------------------------------------------ one example

    /// <summary>The top of the page of a component: what it is, large what it looks like, and below both the code for exactly this.</summary>
    private string OpeningHtml(Example example, string id, string about)
    {
        SitePicture picture = Drawn(example);
        string text = string.IsNullOrWhiteSpace(example.Description) ? "" : $"<p class=\"desc\">{SiteText.Escape(example.Description)}</p>", moves = picture.Frames > 1 ? PlayButton(picture, example.Name) : "";
        string code = string.IsNullOrWhiteSpace(example.Code) ? "" : CodeHtml(example.Code, open: true, example.Name);
        int longest = (example.Code ?? "").Split('\n').Max(line => line.Length); // a short line has large letters
        return $"<div class=\"intro ground cells\"><div class=\"example opening\" id=\"{id}\" style=\"--longest:{longest}\"{(picture.Frames > 1 ? TimesOf(picture) : "")}{Fixed(OwnTheme(example))}{DrawingOf(example)}><div class=\"about\">{about}</div>{Screen(picture, null, example.Name)}"
            + $"<div class=\"head\"><h3><span class=\"name\"><a href=\"#{id}\">{SiteText.Escape(example.Name)}</a></span>{SoonHtml(_new.IsIn(example))}</h3>{text}{moves}</div>{code}</div></div>\n";
    }

    /// <param name="heading">The tag of the name: h2 or h3.</param>
    /// <param name="tile">In a grid: the code is closed and the text is short.</param>
    /// <param name="living">The component that takes the place of the picture when somebody presses a key.</param>
    private string ExampleHtml(Example example, string id, string heading, bool tile, string? living = null, string tools = "")
    {
        SitePicture picture = Drawn(example);
        string? own = OwnTheme(example);
        string frames = picture.Frames > 1 ? TimesOf(picture) : "";
        var html = new StringBuilder($"<div class=\"example{(tile ? " tile" : "")}\" id=\"{id}\"{frames}{Fixed(own)}{DrawingOf(example)}>");
        html.Append($"<div class=\"head\"><{heading}><span class=\"name\"><a href=\"#{id}\">{SiteText.Escape(example.Name)}</a></span>{SoonHtml(_new.IsIn(example))}</{heading}>");
        if (!tile && !string.IsNullOrWhiteSpace(example.Description)) html.Append($"<p class=\"desc\">{SiteText.Escape(example.Description)}</p>");
        bool offersTheme = tile && example.Component == "Themes";
        if (offersTheme && own is not null and not "Custom") html.Append($"<button type=\"button\" class=\"use\" data-use=\"{SiteText.Escape(own)}\">Use {SiteText.Escape(own)}</button>");
        html.Append(tools);
        if (tile && !offersTheme && !string.IsNullOrWhiteSpace(example.Code)) html.Append(SiteMarkdown.CopyButton(example.Name));
        if (picture.Frames > 1) html.Append(PlayButton(picture, example.Name));
        html.Append("</div>").Append(Screen(picture, living, example.Name));
        if (!string.IsNullOrWhiteSpace(example.Code)) html.Append(CodeHtml(example.Code, open: !tile, example.Name));
        return html.Append("</div>\n").ToString();
    }

    /// <summary>The name of the theme that the example always keeps, or null.</summary>
    private static string? OwnTheme(Example example) =>
        example.Theme is null ? null : ThemeNames.All.FirstOrDefault(t => ReferenceEquals(t.Theme, example.Theme)).Name ?? "Custom";

    /// <summary>Tells tests/site/site_check.py that the letters of this picture are pixels and not a text to read.</summary>
    private static string DrawingOf(Example example) => example.IsDrawing ? " data-drawing" : "";

    private static string Fixed(string? theme) => theme is null ? "" : $" data-fixed-theme=\"{SiteText.Escape(theme)}\"";

    /// <summary>The number of pictures and the milliseconds of each of them. site.js plays the film with these times.</summary>
    private static string TimesOf(SitePicture picture) => $" data-frames=\"{picture.Frames}\" data-times=\"{string.Join(' ', picture.Times)}\"";

    private static string PlayButton(SitePicture picture, string name) =>
        $"<div class=\"playbar\"><button type=\"button\" class=\"playbtn\" aria-label=\"Play {SiteText.Escape(name)}\">Play</button><span class=\"frameno\" aria-hidden=\"true\">1/{picture.Frames}</span></div>";

    private static string CodeHtml(string code, bool open, string name) =>
        $"<details class=\"code\"{(open ? " open" : "")}><summary>Code</summary>{SiteMarkdown.CodeBox(code, "csharp", name)}</details>";

    /// <summary>The picture in its box. The box shows the drawing that fits its width.</summary>
    private static string Screen(SitePicture picture, string? living = null, string name = "")
    {
        // A screen reader says the name, because lines and blocks read aloud help nobody. The code beside it says what is in the picture.
        bool hasLinks = picture.Cuts.Any(cut => cut.Html.Any(box => box.Contains("<a ", StringComparison.Ordinal)));
        string data = living is not null ? $" data-living=\"{SiteText.Escape(living)}\"" : hasLinks || name.Length == 0 ? "" : $" role=\"img\" aria-label=\"Picture: {SiteText.Escape(name)}\"";
        var html = new StringBuilder($"<div class=\"screen{(picture.Cuts.Count > 1 ? " two" : "")}\"{ColorsOf(picture)}{data}>");
        for (int i = 0; i < picture.Cuts.Count; i++)
            foreach (string box in FilmText.Short(picture.Cuts[i].Html))
                html.Append($"<div class=\"theme-combo{(i > 0 ? " slim" : "")}\"{box}");
        return html.Append("</div>").ToString();
    }

    private static string ColorsOf(SitePicture picture) => picture.Colors.Length == 0 ? "" : $" style=\"{picture.Colors}\"";

    /// <summary>A picture without a name and code, for a text.</summary>
    private string Plain(Func<UiComponent> build, UiTheme? theme = null)
    {
        var example = new Example { Component = "", Name = "", Description = "", Code = "", Build = _ => build(), Theme = theme };
        return Screen(Drawn(example));
    }

    private static string SampleDataHtml() =>
        "<details class=\"sample\"><summary>The data of the examples: <code>servers</code>, <code>project</code>, <code>load</code>, <code>sales</code> and others</summary>"
        + SiteMarkdown.CodeBox(SampleCode(), "csharp", "the data") + "</details>";

    private static string SampleCode() => SiteGenerator.ReadEmbedded("SampleData.cs").Split('\n', 3)[2].Trim();

    // ------------------------------------------------------------------ all components

    private void ComponentsPage()
    {
        string description = $"All {_topics.Count} components of Consolette with a picture: texts, tables, charts, progress, questions and layouts for .NET console programs.";
        Index("page", "Components", ComponentsFile, "", "A picture of every component", ["overview", "gallery", "all pictures", "showcase", "screenshots"]);
        var groups = _topics.GroupBy(t => t.Group).ToList();
        var body = new StringBuilder($"<div class=\"gallery ground cells\"><h1>Components</h1><p class=\"lead\">All {_topics.Count} at a glance. Press one to see its examples, its code and all options. The <a href=\"{ReferenceFile}\">reference</a> has every class.</p><div class=\"groups\" role=\"group\" aria-label=\"Groups\">");
        foreach (var group in groups) body.Append($"<a href=\"#{GroupId(group.Key)}\">{SiteText.Escape(group.Key)}</a>");
        body.Append("</div>");
        foreach (var group in groups)
        {
            string id = GroupId(group.Key);
            body.Append($"<section class=\"group\"><h2 id=\"{id}\"><a href=\"#{id}\">{SiteText.Escape(group.Key)}</a></h2><div class=\"tiles\">")
                .AppendJoin("\n", group.Select(topic => Cover(topic, topic.Blurb))).Append("</div></section>\n");
        }

        Page(ComponentsFile, "Components", description, body.Append("</div>").ToString());
    }

    /// <summary>The picture that stands for a component, with its name and a sentence. It is a link to its page when nothing else is given.</summary>
    private string Cover(Topic topic, string text, string? link = null)
    {
        string words = $"<span class=\"what\">{SiteText.Escape(topic.Name)}</span><span class=\"desc\">{SiteText.Escape(text)}</span></a>";
        return CoverOf(topic) is { } example
            ? Thumb(example, topic, topic.Name, link).Replace($"<span class=\"what\">{SiteText.Escape(topic.Name)}</span></a>", words, StringComparison.Ordinal)
            : $"<a class=\"thumb\" href=\"{link ?? topic.File}\"><span class=\"screen\"></span>{words}";
    }

    /// <summary>The picture of a component alone, for the search.</summary>
    private string Small(Topic topic)
    {
        if (CoverOf(topic) is not { } example) return "";
        string html = Thumb(example, topic, topic.Name);
        return html[html.IndexOf("<div class=\"screen\"", StringComparison.Ordinal)..html.LastIndexOf("<span class=\"what\"", StringComparison.Ordinal)];
    }

    /// <summary>The example that somebody chose for the component, or the one that looks best.</summary>
    private Example? CoverOf(Topic topic) => topic.Examples.FirstOrDefault(e => e.Name == Related.Of.GetValueOrDefault(topic.Name)?.Cover) ?? Best(topic.Examples);

    /// <summary>A small picture that is a link to its example. It does not move.</summary>
    private string Thumb(Example example, Topic topic, string label, string? link = null)
    {
        SitePicture picture = Drawn(example);
        Cut cut = picture.Cuts[^1];
        // The first frame of an animation is often empty, the middle one shows more.
        string frame = $"\" data-frame=\"{(LookOf(example) is null ? cut.Times.Count / 2 : 0)}\"";
        // Usually one box, and more when a theme draws the picture with other characters.
        IEnumerable<string> boxes = cut.Html.Where(box => box[..box.IndexOf('>')].Contains(frame, StringComparison.Ordinal))
            .Select((box, i) => $"<div class=\"theme-combo\"{Anchor().Replace(i > 0 ? box : box.Replace(" hidden ", " ", StringComparison.Ordinal), "")}");
        string name = label.Length > 0 ? label : example.Name;
        link ??= topic.File + (label.Length > 0 ? "" : "#" + Ids(topic)[example]);
        return $"<a class=\"thumb\" href=\"{link}\"{Fixed(OwnTheme(example))}{DrawingOf(example)}><div class=\"screen\" aria-hidden=\"true\"{ColorsOf(picture)}>{string.Concat(boxes)}</div><span class=\"what\">{SiteText.Escape(name)}</span></a>";
    }
}
