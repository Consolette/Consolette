using System.Text;
using System.Text.RegularExpressions;
using Consolette.Showcase.Catalog.Site;

namespace Consolette.Showcase.Catalog;

// The pages that show examples: one per component and the gallery.
internal sealed partial class SiteWriter
{
    /// <summary>The windows in which an example is drawn: a usual one, and a narrow one for phones and small boxes.</summary>
    private static readonly int[] Usual = [64, 40];

    /// <summary>The gallery shows as many pictures as fit into this many characters of HTML.</summary>
    private const int GalleryBudget = 330_000;

    private readonly Dictionary<Example, SitePicture> _drawn = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<Topic, Dictionary<object, string>> _ids = new(ReferenceEqualityComparer.Instance);

    private SitePicture Drawn(Example example)
    {
        if (!_drawn.TryGetValue(example, out SitePicture? picture))
        {
            int most = MostPictures(example);
            _drawn[example] = picture = _book.Draw((theme, width) => example.DrawFilm(theme, width, most), Usual, example.Theme);
        }

        return picture;
    }

    /// <summary>
    /// The page holds every picture of a film, so it has only some of them: about seven in a second, at most twenty. The film takes the
    /// same time. A spinner keeps all of its pictures.
    /// </summary>
    private static int MostPictures(Example example) => Math.Clamp(example.Film(UiThemes.Aurora).Sum(step => step.Milliseconds) / 150, 12, 20);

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
        var taken = new HashSet<string>(SiteText.PartNames);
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
        bool themePage = themes.Count > 5 && themes.Count == parts.Count;
        Index(topic.Name, topic.File, topic.Group, topic.Blurb);

        var body = new StringBuilder($"<h1>{SiteText.Escape(topic.Name)}</h1><p class=\"lead\">{SiteText.Escape(topic.Blurb)}</p>");
        if (HasProgram && CanTry(topic)) body.Append(TryIt(topic.Name));
        if (themePage) body.Append("<p>Press a button to use the theme for all pictures of this website. The program itself takes it with <code>ThemeManager.Current</code>.</p>");
        var list = new StringBuilder();
        var toc = new StringBuilder();
        string page = topic.File;
        if (parts.Count > 0)
        {
            if (themePage) list.Append("<div class=\"tiles\">");
            foreach (Example example in parts)
            {
                string id = ids[example];
                Index(example.Name, $"{page}#{id}", topic.Name, example.Description ?? "");
                if (!themePage) toc.Append($"<a href=\"#{id}\">{SiteText.Escape(example.Name)}</a>");
                list.Append(ExampleHtml(example, id, themePage ? "h2" : "h3", themePage));
            }

            if (themePage) list.Append("</div>");
        }

        foreach (var group in looks.GroupBy(e => LookOf(e)!))
        {
            string id = ids[group.Key];
            int columns = group.Max(e => Drawn(e).Columns);
            Index(group.Key, $"{page}#{id}", topic.Name, $"{group.Count()} looks");
            toc.Append($"<a href=\"#{id}\">{group.Count()} looks</a>");
            list.Append($"<h2 id=\"{id}\"><a href=\"#{id}\">{group.Key}</a></h2><p>{group.Count()} ready-made looks. Take one with <code>.Style({group.Key}.{SiteText.Escape(group.First().Description.Split('.')[1])})</code>, or start from one and change what you want.</p>");
            // All pictures of one grid have letters of the same size.
            int largest = group.Max(e => Drawn(e).Cuts[^1].Columns);
            list.Append($"<div class=\"tiles{(columns <= 26 ? " small" : "")}\" style=\"--m:{largest}\">");
            foreach (Example example in group)
            {
                string own = ids[example];
                Index(example.Description, $"{page}#{own}", topic.Name);
                list.Append(ExampleHtml(example, own, "h3", tile: true));
            }

            list.Append("</div>");
        }

        if (toc.Length > 0 && parts.Count + looks.Count > 3) body.Append($"<div class=\"toc\" role=\"group\" aria-label=\"On this page\">{toc}</div>");
        if (topic.Examples.Any(e => SampleName().IsMatch(e.Code ?? ""))) body.Append(SampleDataHtml());
        if (topic.Examples.Count == 0) body.Append("<p>There are no examples yet.</p>");
        body.Append(list).Append(Pager(topic));
        string blurb = topic.Blurb.Length > 0 ? topic.Blurb : $"Examples of {topic.Name}.";
        Page(topic.File, topic.Name, $"{blurb} {topic.Examples.Count} examples with code for .NET.", body.ToString());
    }

    private string Pager(Topic topic)
    {
        int at = _topics.IndexOf(topic);
        string Link(int to, string kind, string label) => to < 0 || to >= _topics.Count ? "<span></span>"
            : $"<a class=\"{kind}\" rel=\"{kind}\" href=\"{_topics[to].File}\"><small>{label}</small>{SiteText.Escape(_topics[to].Name)}</a>";
        return $"<div class=\"pager\">{Link(at - 1, "prev", "Before")}{Link(at + 1, "next", "Next")}</div>";
    }

    // ------------------------------------------------------------------ one example

    /// <param name="heading">The tag of the name: h2 or h3.</param>
    /// <param name="tile">In a grid: the code is closed and the text is short.</param>
    /// <param name="living">The component that takes the place of the picture when somebody presses a key.</param>
    private string ExampleHtml(Example example, string id, string heading, bool tile, string? living = null)
    {
        SitePicture picture = Drawn(example);
        string? own = OwnTheme(example);
        var html = new StringBuilder($"<div class=\"example{(tile ? " tile" : "")}\" id=\"{id}\"{Fixed(own)}{DrawingOf(example)}>");
        html.Append($"<div class=\"head\"><{heading}><span class=\"name\"><a href=\"#{id}\">{SiteText.Escape(example.Name)}</a></span></{heading}>");
        if (!tile && !string.IsNullOrWhiteSpace(example.Description)) html.Append($"<p class=\"desc\">{SiteText.Escape(example.Description)}</p>");
        if (tile && own is not null && own != "Custom") html.Append($"<button type=\"button\" class=\"use\" data-use=\"{SiteText.Escape(own)}\">Use {SiteText.Escape(own)}</button>");
        if (picture.Frames > 1) html.Append(PlayButton(picture));
        html.Append("</div>").Append(Screen(picture, living));
        if (!string.IsNullOrWhiteSpace(example.Code)) html.Append(CodeHtml(example.Code, open: !tile));
        return html.Append("</div>\n").ToString();
    }

    /// <summary>The name of the theme that the example always keeps, or null.</summary>
    private static string? OwnTheme(Example example) =>
        example.Theme is null ? null : ThemeNames.All.FirstOrDefault(t => ReferenceEquals(t.Theme, example.Theme)).Name ?? "Custom";

    /// <summary>Tells tests/site/site_check.py that the letters of this picture are pixels and not a text to read.</summary>
    private static string DrawingOf(Example example) => example.IsDrawing ? " data-drawing" : "";

    private static string Fixed(string? theme) => theme is null ? "" : $" data-fixed-theme=\"{SiteText.Escape(theme)}\"";

    private static string PlayButton(SitePicture picture) =>
        $"<div class=\"playbar\"{TimesOf(picture)}><span class=\"frameno\">1/{picture.Frames}</span><button type=\"button\" class=\"playbtn\">Play</button></div>";

    /// <summary>The number of pictures and the milliseconds of each of them. site.js plays the film with these times.</summary>
    private static string TimesOf(SitePicture picture) => $" data-frames=\"{picture.Frames}\" data-times=\"{string.Join(' ', picture.Times)}\"";

    private static string CodeHtml(string code, bool open) =>
        $"<details class=\"code\"{(open ? " open" : "")}><summary>Code</summary><div class=\"codebox\">{SiteMarkdown.CopyButton}{SiteText.Code(code)}</div></details>";

    /// <summary>The picture in its box. The box shows the drawing that fits its width.</summary>
    private static string Screen(SitePicture picture, string? living = null)
    {
        string data = living is null ? "" : $" data-living=\"{SiteText.Escape(living)}\"";
        var html = new StringBuilder($"<div class=\"screen{(picture.Cuts.Count > 1 ? " two" : "")}\"{ColorsOf(picture)}{data}>");
        for (int i = 0; i < picture.Cuts.Count; i++)
            foreach (string box in picture.Cuts[i].Html)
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
        + $"<div class=\"codebox\">{SiteText.Code(SiteGenerator.ReadEmbedded("SampleData.cs").Split('\n', 3)[2].Trim())}</div></details>";

    // ------------------------------------------------------------------ gallery

    private void GalleryPage()
    {
        Index("Gallery", "gallery.html", "Page", "Pictures of every component");
        var body = new StringBuilder("<h1>Gallery</h1><p class=\"lead\">Pictures of every component. Press one to see its code.</p>");
        body.Append("<div class=\"toc\" role=\"group\" aria-label=\"On this page\">").AppendJoin("", _topics.Select(t => $"<a href=\"#{SiteText.Slug(t.File[..^5])}\">{SiteText.Escape(t.Name)}</a>")).Append("</div>");
        int share = GalleryBudget / Math.Max(1, _topics.Count), left = 0;
        foreach (Topic topic in _topics)
        {
            string id = SiteText.Slug(topic.File[..^5]);
            body.Append($"<section class=\"wall\"><h2 id=\"{id}\"><a href=\"{topic.File}\">{SiteText.Escape(topic.Name)}</a></h2><div class=\"tiles\">");
            // What one component does not need, the next ones can use.
            left += share;
            int shown = 0;
            foreach (Example example in Mixed(topic.Examples))
            {
                string html = Thumb(example, topic, "");
                if (shown >= 12 || (shown > 0 && html.Length > left)) break;
                body.Append(html);
                left -= html.Length;
                shown++;
            }

            left = Math.Max(0, left);
            body.Append("</div>");
            if (shown < topic.Examples.Count) body.Append($"<p><a href=\"{topic.File}\">All {topic.Examples.Count} pictures of {SiteText.Escape(topic.Name)}</a></p>");
            body.Append("</section>\n");
        }

        Page("gallery.html", "Gallery", "Pictures of every component of Consolette, a library for .NET console programs.", body.ToString());
    }

    /// <summary>Examples and looks in turns, so the first pictures show both.</summary>
    private static IEnumerable<Example> Mixed(IReadOnlyList<Example> examples)
    {
        List<Example> looks = [.. examples.Where(e => LookOf(e) is not null)], others = [.. examples.Where(e => LookOf(e) is null)];
        for (int i = 0; i < Math.Max(looks.Count, others.Count); i++)
        {
            if (i < others.Count) yield return others[i];
            if (i < looks.Count) yield return looks[i];
        }
    }

    /// <summary>A small picture that is a link to its example. It does not move.</summary>
    private string Thumb(Example example, Topic topic, string label)
    {
        SitePicture picture = Drawn(example);
        Cut cut = picture.Cuts[^1];
        // The first frame of an animation is often empty, the middle one shows more.
        string frame = $"\" data-frame=\"{(LookOf(example) is null ? cut.Times.Count / 2 : 0)}\"";
        // Usually one box, and more when a theme draws the picture with other characters.
        IEnumerable<string> boxes = cut.Html.Where(box => box[..box.IndexOf('>')].Contains(frame, StringComparison.Ordinal))
            .Select((box, i) => $"<div class=\"theme-combo\"{Anchor().Replace(i > 0 ? box : box.Replace(" hidden ", " ", StringComparison.Ordinal), "")}");
        string name = label.Length > 0 ? label : example.Name;
        return $"<a class=\"thumb\" href=\"{topic.File}{(label.Length > 0 ? "" : "#" + Ids(topic)[example])}\"{Fixed(OwnTheme(example))}{DrawingOf(example)}><div class=\"screen\"{ColorsOf(picture)}>{string.Concat(boxes)}</div><span class=\"what\">{SiteText.Escape(name)}</span></a>";
    }
}
