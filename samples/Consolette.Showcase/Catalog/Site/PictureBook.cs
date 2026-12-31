using System.Text;
using System.Text.RegularExpressions;
using Consolette.Playground;
using Consolette.Rendering;

namespace Consolette.Showcase.Catalog.Site;

/// <summary>
/// Turns pictures into HTML that is written once for all themes. A run of characters gets a class, the class
/// takes its colors from CSS variables, and every theme has a small file with the values of these variables.
/// Runs that have the same colors in every theme share one variable.
/// </summary>
internal sealed class PictureBook
{
    /// <summary>What a style of the library can have beside its colors, and the value of letters without it.</summary>
    private static readonly (string Property, string None)[] Effects = [("font-weight", "400"), ("opacity", "1"), ("font-style", "normal"), ("text-decoration", "none")];

    private readonly IReadOnlyList<(string Name, UiTheme Theme)> _themes = ThemeNames.All;
    private readonly Dictionary<string, string> _variables = [];
    private readonly List<string?[]> _values = [];
    private readonly Dictionary<string, string> _classes = [];

    /// <summary>
    /// The picture as one or more boxes, exactly one of them is visible: the frames of an animation, a second
    /// drawing for every other width where it looks different, and one more when a theme has other characters.
    /// </summary>
    /// <param name="draw">The frames in a theme at a width, each with its milliseconds.</param>
    /// <param name="widths">The widths in columns, the largest first.</param>
    /// <param name="only">The only theme of the picture, or null for all.</param>
    public SitePicture Draw(Func<UiTheme, int, IReadOnlyList<(ScreenBuffer Picture, int Milliseconds)>> draw, IReadOnlyList<int> widths, UiTheme? only = null)
    {
        var cuts = new List<Cut>();
        foreach (int width in widths)
        {
            Cut cut = DrawCut(theme => draw(theme, width), width, only);
            if (cuts.Count > 0 && cuts[^1].Html.SequenceEqual(cut.Html)) cuts[^1] = cuts[^1] with { Smallest = width };
            else cuts.Add(cut);
        }

        // A picture of one theme keeps its colors, all others take those of the page.
        Drawing? own = only is null ? null : Drawing.Read(0, ScreenText.Html(draw(only, 1)[0].Picture, only));
        return new SitePicture(cuts, own is null ? "" : $"--bg:{own.Page};--fg:{own.Front}");
    }

    private Cut DrawCut(Func<UiTheme, IReadOnlyList<(ScreenBuffer Picture, int Milliseconds)>> draw, int width, UiTheme? only)
    {
        var frames = new List<List<Drawing>>();
        List<int> times = [];
        for (int t = 0; t < _themes.Count; t++)
        {
            UiTheme theme = _themes[t].Theme;
            if (only is not null && !ReferenceEquals(only, theme)) continue;
            foreach ((int f, (ScreenBuffer picture, int milliseconds)) in draw(theme).Index())
            {
                if (frames.Count == f)
                {
                    frames.Add([]);
                    times.Add(milliseconds);
                }

                frames[f].Add(Drawing.Read(t, ScreenText.Html(picture, theme)));
            }
        }

        // A theme of the user can be on the page too. It has no name here, so it is drawn with its own colors.
        if (frames.Count == 0 && only is not null)
        {
            var film = draw(only);
            frames = [.. film.Select(frame => new List<Drawing> { Drawing.Read(-1, ScreenText.Html(frame.Picture, only)) })];
            times = [.. film.Select(frame => frame.Milliseconds)];
        }

        var boxes = new List<(string Tag, string Pre)>();
        int columns = 1, rows = 1;
        for (int f = 0; f < frames.Count; f++)
        {
            bool first = true;
            foreach (var same in frames[f].GroupBy(d => d.Shape))
            {
                string[] lines = string.Concat(same.First().Runs.Select(r => r.Text)).Split('\n');
                columns = Math.Max(columns, lines.Max(CharacterWidth.Width));
                rows = Math.Max(rows, lines.Length);
                string names = same.Count() == _themes.Count ? "*" : string.Join(' ', same.Select(d => d.Theme < 0 ? "Custom" : _themes[d.Theme].Name.Replace(' ', '-')));
                boxes.Add(($" data-theme=\"{names}\" data-frame=\"{f}\"{(f == 0 && first ? "" : " hidden")}", Pre([.. same])));
                first = false;
            }
        }

        // --n is the number of columns: a small box makes the letters smaller until all of them fit.
        return new Cut(width, width, columns, rows, times, [.. boxes.Select(b => $"{b.Tag} style=\"--n:{columns}\">{b.Pre}</div>")]);
    }

    // ------------------------------------------------------------------ one picture

    /// <summary>A part of a picture with its class. In a flat one a space looks like every other space, because it has no background and no line.</summary>
    private readonly record struct Part(string Text, string Colors, string Link, bool IsFlat);

    private string Pre(List<Drawing> drawings)
    {
        IReadOnlyList<int> themes = [.. drawings.Select(d => d.Theme)];
        string html = Tags(Drawing.Parts(drawings).Select(part => new Part(part[0].Text,
            ClassOf(themes, i => part[i].Front == drawings[i].Front ? "" : part[i].Front, i => part[i].Back, i => drawings[i].Front, i => part[i].Effects),
            part[0].Link, part[0].Link.Length == 0 && part.All(run => run.Back.Length == 0 && !run.Effects.Contains("decoration")))));
        return $"<pre class=\"term\">{(html.StartsWith('\n') ? "\n" : "")}{html}</pre>"; // a browser leaves out the first line break of a pre
    }

    /// <summary>The rows of a film, every different one once. A row is complete: no tag goes on in the next one.</summary>
    public IReadOnlyList<string> Rows(DashboardFilm film)
    {
        IReadOnlyList<int> themes = [.. Enumerable.Range(0, _themes.Count)];
        Part[] looks = [.. film.Looks.Select(look => new Part("", ClassOf(themes, i => look.Front[i], i => look.Back[i], i => film.Fronts[i], i => look.Effects[i]), "",
            look.Back.All(back => back.Length == 0) && !look.Effects.Any(effects => effects.Contains("decoration"))))];
        return [.. film.Rows.Select(row => Tags(row.Select(piece => looks[piece.Look] with { Text = piece.Text })))];
    }

    private static string Tags(IEnumerable<Part> parts)
    {
        var html = new StringBuilder();
        string open = "\n";
        bool openIsFlat = true;
        foreach (Part part in parts)
        {
            // Without a background or a line, a space looks the same in every style: it joins the run before it, or stands alone.
            if (part.IsFlat && part.Text.AsSpan().Trim(" \n").IsEmpty)
            {
                if (!openIsFlat)
                {
                    Close(html, open);
                    (open, openIsFlat) = ("\n", true);
                }

                html.Append(part.Text);
                continue;
            }

            string block = HtmlCells.BlockClass(part.Text[0]), name = $"{part.Colors} {block}".Trim();
            string key = part.Link + "\n" + name;
            if (key != open)
            {
                Close(html, open);
                if (part.Link.Length > 0) html.Append($"<a href=\"{part.Link}\">");
                if (name.Length > 0) html.Append(name.Contains(' ') ? $"<b class=\"{name}\">" : $"<b class={name}>"); // short, because half of the site is these tags
                open = key;
                openIsFlat = part.IsFlat && block.Length == 0; // a bar has a background here, and a space behind it must not get it
            }

            HtmlCells.Append(html, part.Text);
        }

        Close(html, open);
        return html.ToString();
    }

    private static void Close(StringBuilder html, string open)
    {
        if (!open.EndsWith('\n')) html.Append("</b>");
        if (!open.StartsWith('\n')) html.Append("</a>");
    }

    // ------------------------------------------------------------------ colors

    /// <summary>The class for a style.</summary>
    /// <param name="themes">The numbers of the themes, all functions get a place in this list.</param>
    /// <param name="front">The color of the text, or an empty text for the usual one.</param>
    /// <param name="back">The color behind the text, or an empty text for none.</param>
    /// <param name="usual">The usual color of the text.</param>
    /// <param name="effects">Lines and weight as CSS.</param>
    private string ClassOf(IReadOnlyList<int> themes, Func<int, string> front, Func<int, string> back, Func<int, string> usual, Func<int, string> effects)
    {
        var css = new StringBuilder();
        IEnumerable<int> places = Enumerable.Range(0, themes.Count);
        if (places.Any(i => front(i).Length > 0)) css.Append($"color:{Value(themes, i => front(i).Length == 0 ? usual(i) : front(i))};");
        if (places.Any(i => back(i).Length > 0)) css.Append($"background:{Value(themes, i => back(i).Length == 0 ? "transparent" : back(i))};");
        if (places.All(i => effects(i) == effects(0))) css.Append(effects(0));
        else
            foreach ((string property, string none) in Effects)
                if (places.Any(i => Drawing.Property(effects(i), property).Length > 0))
                    css.Append($"{property}:{Value(themes, i => Drawing.Property(effects(i), property) is { Length: > 0 } value ? value : none)};");

        if (css.Length == 0) return "";
        string rule = css.ToString();
        if (!_classes.TryGetValue(rule, out string? name)) _classes[rule] = name = "S" + Short(_classes.Count);
        return name;
    }

    /// <summary>A value that is the same in all themes stays as it is, all others become a variable.</summary>
    private string Value(IReadOnlyList<int> themes, Func<int, string> color)
    {
        var values = new string?[_themes.Count];
        string first = color(0);
        bool same = true;
        for (int i = 0; i < themes.Count; i++)
        {
            string value = color(i);
            same &= value == first;
            if (themes[i] >= 0) values[themes[i]] = value;
        }

        if (same) return first;
        string key = string.Join('|', values);
        if (_variables.TryGetValue(key, out string? name)) return name;
        name = $"var(--c{Short(_values.Count)})";
        _values.Add(values);
        return _variables[key] = name;
    }

    /// <summary>A short name for a number: 0-9, a-z, 10, 11 …</summary>
    private static string Short(int number)
    {
        const string Digits = "0123456789abcdefghijklmnopqrstuvwxyz";
        string text = "";
        do
        {
            text = Digits[number % 36] + text;
            number /= 36;
        }
        while (number > 0);
        return text;
    }

    /// <summary>The rules of all classes. Call it after the last picture.</summary>
    public string ClassCss() => string.Concat(_classes.Select(c => $".{c.Value}{{{c.Key.TrimEnd(';')}}}\n"));

    /// <summary>The values of all variables in one theme. Call it after the last picture.</summary>
    public string ThemeCss(int theme)
    {
        UiTheme colors = _themes[theme].Theme;
        ThemePaint paint = ThemePaint.Of(colors);
        var css = new StringBuilder($"/* {_themes[theme].Name} */\n:root{{--bg:{paint.Page};--fg:{paint.Text};--day:{paint.Day};--night:{paint.Night};--loud:{paint.Loud};--mute:{paint.Mute};--light:{paint.Light};--dark:{paint.Dark};--ground:{(colors.IsLight ? "light" : "dark")};{paint.Code}{paint.Pad}");
        for (int i = 0; i < _values.Count; i++)
        {
            // This theme draws the picture with other characters, so the one with this color is hidden: no color of its own.
            css.Append($"--c{Short(i)}:{_values[i][theme] ?? "initial"};");
        }

        return css.Append("}\n").ToString();
    }

    /// <summary>The colors that a picture needs to stand on the page in this theme and not in the one of the page.</summary>
    /// <param name="html">The picture.</param>
    /// <param name="theme">The number of the theme.</param>
    public string ColorsOf(string html, int theme)
    {
        ThemePaint paint = ThemePaint.Of(_themes[theme].Theme);
        var css = new StringBuilder($"--bg:{paint.Page};--fg:{paint.Text}");
        foreach (var (rule, _) in _classes.Where(c => Regex.IsMatch(html, $"\\b{c.Value}\\b")))
            foreach (int i in Enumerable.Range(0, _values.Count).Where(i => rule.Contains($"var(--c{Short(i)})")))
                css.Append($";--c{Short(i)}:{_values[i][theme]}");
        return css.ToString();
    }

    /// <summary>The text color and the page color that the library gives a style in this theme.</summary>
    internal static (string Front, string Page) ColorOf(UiTheme theme, UiColor color)
    {
        // A block and not a letter: the color of letters is changed until they can be read.
        Drawing drawing = Drawing.Read(0, ScreenText.Html(Buffer(UI.Line().Styled("█", UiStyle.Plain.Color(color))), theme));
        return (drawing.Runs[0].Front.Length == 0 ? drawing.Front : drawing.Runs[0].Front, drawing.Page);

        static ScreenBuffer Buffer(UiComponent component)
        {
            var buffer = ScreenBuffer.Create(1, 1);
            component.RenderComponent(buffer, 0, 0, 1, 1);
            return buffer;
        }
    }
}

/// <summary>One drawing of a picture. It is good for windows from <paramref name="Smallest"/> columns to <paramref name="Largest"/>.</summary>
/// <param name="Columns">The columns that are used.</param>
/// <param name="Times">The milliseconds of every frame.</param>
/// <param name="Html">The boxes, without the start of the first tag: the class comes from the place where the picture is.</param>
internal sealed record Cut(int Largest, int Smallest, int Columns, int Rows, IReadOnlyList<int> Times, List<string> Html);

/// <summary>A picture at all its widths.</summary>
/// <param name="Colors">CSS with the colors of the box when the picture has a theme of its own.</param>
internal sealed record SitePicture(IReadOnlyList<Cut> Cuts, string Colors)
{
    public int Frames => Times.Count;
    public IReadOnlyList<int> Times => Cuts[0].Times;
    public int Columns => Cuts[0].Columns;
}

/// <summary>The colors that the page itself takes from a theme.</summary>
/// <param name="Day">The accent for links on light paper.</param>
/// <param name="Night">The accent for links on a dark page.</param>
/// <param name="Loud">The text of the search, readable also in the chosen row.</param>
/// <param name="Mute">Text that is less important, on the ground of a picture.</param>
/// <param name="Light">The paper of a light page: the ground of the theme itself, or nearly white for a dark theme.</param>
/// <param name="Dark">The paper of a dark page: the ground of the theme itself, or nearly black for a light theme.</param>
/// <param name="Code">The colors of methods, texts and numbers in code, for a light page and for a dark one.</param>
/// <param name="Pad">The colors of the small picture of the theme.</param>
internal sealed record ThemePaint(string Page, string Text, string Day, string Night, string Loud, string Mute, string Light, string Dark, string Code, string Pad)
{
    private static readonly UiColor DayPaper = "#eef0f4", NightPaper = "#272b35";

    public static ThemePaint Of(UiTheme theme)
    {
        string Front(UiColor color) => PictureBook.ColorOf(theme, color).Front;
        string page = PictureBook.ColorOf(theme, theme.Text).Page, accent = Front(theme.Accent);
        // Some themes have quiet colors on purpose. The search needs text that can be read in all of them.
        UiColor ground = page, text = Front(theme.Text), away = UiTheme.Contrast(ground, "#ffffff") > UiTheme.Contrast(ground, "#000000") ? "#ffffff" : "#000000";
        string light = theme.IsLight ? page : Hex(((UiColor)"#ffffff").Mix(accent, 0.02)), dark = theme.IsLight ? Hex(((UiColor)"#0d0e13").Mix(accent, 0.04)) : page;
        string loud = Readable(Hex(text), ground.Mix(accent, 0.2), away), mute = Readable(Hex(text.Mix(ground, 0.24)), ground, away);
        string OnDay(string color) => Readable(Readable(color, DayPaper, "#000000"), light, "#000000");
        string OnNight(string color) => Readable(Readable(color, NightPaper, "#ffffff"), dark, "#ffffff");
        string code = string.Concat(CodeColors(theme).Select(c => $"--day-{c.Kind}:{OnDay(c.Color)};--night-{c.Kind}:{OnNight(c.Color)};"));
        return new ThemePaint(page, Front(theme.Text), OnDay(accent), OnNight(accent), loud, mute, light, dark, code,
            $"--p0:{page};--p1:{accent};--p2:{Front(theme.Secondary)};--p3:{Front(theme.Warning)};");
    }

    /// <summary>The colors of code in this theme. The library draws a line of code, and they are read from it. The kinds are those of <see cref="SiteText.Colored"/>.</summary>
    private static (char Kind, string Color)[] CodeColors(UiTheme theme)
    {
        using IDisposable scope = ThemeManager.Use(theme);
        ScreenBuffer buffer = ScreenBuffer.Create(12, 1);
        new CodeBlock("Say(\"a\", 1);", "csharp").Style(CodeStyles.Plain).RenderComponent(buffer, 0, 0, 12, 1);
        Drawing drawing = Drawing.Read(0, ScreenText.Html(buffer, theme));
        return [('m', ColorOf("Say")), ('s', ColorOf("\"a\"")), ('n', ColorOf("1"))];

        string ColorOf(string text) => drawing.Runs.Find(run => run.Text == text) is { Front.Length: > 0 } run ? run.Front : drawing.Front;
    }

    /// <summary>Moves the accent towards black or white until it can be read as text on the page.</summary>
    private static string Readable(string accent, UiColor paper, UiColor towards)
    {
        UiColor color = accent;
        for (int step = 0; step < 30 && UiTheme.Contrast(color, paper) < 5.2; step++) color = color.Mix(towards, 0.08);
        return Hex(color);
    }

    private static string Hex(UiColor color) => $"#{color.R:x2}{color.G:x2}{color.B:x2}";
}
