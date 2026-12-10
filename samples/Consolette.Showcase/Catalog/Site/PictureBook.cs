using System.Globalization;
using System.Net;
using System.Text;
using Consolette.Rendering;

namespace Consolette.Showcase.Catalog.Site;

/// <summary>
/// Turns pictures into HTML that is written once for all themes. A run of characters gets a class, the class
/// takes its colors from CSS variables, and every theme has a small file with the values of these variables.
/// Runs that have the same colors in every theme share one variable.
/// </summary>
internal sealed class PictureBook
{
    /// <summary>One run of the HTML that the library writes: the text and its style.</summary>
    private readonly record struct Run(string Text, string Front, string Back, string Effects, string Link);

    /// <summary>A picture in one theme.</summary>
    private sealed record Drawing(int Theme, string Page, string Front, List<Run> Runs)
    {
        /// <summary>The same in two themes when only the colors are different.</summary>
        public string Shape
        {
            get
            {
                var shape = new StringBuilder();
                string last = "";
                foreach (Run run in Runs)
                {
                    string effects = $"\u0001{run.Effects}\u0002{run.Link}\u0003";
                    if (effects != last) shape.Append(last = effects);
                    shape.Append(run.Text);
                }

                return shape.ToString();
            }
        }
    }

    private readonly IReadOnlyList<(string Name, UiTheme Theme)> _themes = ThemeNames.All;
    private readonly Dictionary<string, string> _variables = [];
    private readonly List<string?[]> _values = [];
    private readonly Dictionary<string, string> _classes = [];

    /// <summary>
    /// The picture as one or more boxes, exactly one of them is visible: the frames of an animation, a second
    /// drawing for every other width where it looks different, and one more when a theme has other characters.
    /// </summary>
    /// <param name="draw">The frames in a theme at a width.</param>
    /// <param name="widths">The widths in columns, the largest first.</param>
    /// <param name="only">The only theme of the picture, or null for all.</param>
    public SitePicture Draw(Func<UiTheme, int, IReadOnlyList<ScreenBuffer>> draw, IReadOnlyList<int> widths, UiTheme? only = null)
    {
        var cuts = new List<Cut>();
        foreach (int width in widths)
        {
            Cut cut = DrawCut(theme => draw(theme, width), width, only);
            if (cuts.Count > 0 && cuts[^1].Html.SequenceEqual(cut.Html)) cuts[^1] = cuts[^1] with { Smallest = width };
            else cuts.Add(cut);
        }

        // A picture of one theme keeps its colors, all others take those of the page.
        Drawing? own = only is null ? null : Read(0, ScreenText.Html(draw(only, 1)[0], only));
        return new SitePicture(cuts, own is null ? "" : $"--bg:{own.Page};--fg:{own.Front}");
    }

    private Cut DrawCut(Func<UiTheme, IReadOnlyList<ScreenBuffer>> draw, int width, UiTheme? only)
    {
        var frames = new List<List<Drawing>>();
        for (int t = 0; t < _themes.Count; t++)
        {
            UiTheme theme = _themes[t].Theme;
            if (only is not null && !ReferenceEquals(only, theme)) continue;
            IReadOnlyList<ScreenBuffer> buffers = draw(theme);
            for (int f = 0; f < buffers.Count; f++)
            {
                if (frames.Count == f) frames.Add([]);
                frames[f].Add(Read(t, ScreenText.Html(buffers[f], theme)));
            }
        }

        // A theme of the user can be on the page too. It has no name here, so it is drawn with its own colors.
        if (frames.Count == 0 && only is not null) frames = [.. draw(only).Select(b => new List<Drawing> { Read(-1, ScreenText.Html(b, only)) })];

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
        return new Cut(width, width, columns, rows, frames.Count, StepOf([.. frames.Select(f => string.Concat(f[0].Runs.Select(r => r.Text)))]), [.. boxes.Select(b => $"{b.Tag} style=\"--n:{columns}\">{b.Pre}</div>")]);
    }

    /// <summary>
    /// The milliseconds of one frame. When only a few characters change it is a spinner, and it turns quickly.
    /// Everything else shows how work goes on, and people want to read it.
    /// </summary>
    private static int StepOf(List<string> frames)
    {
        int changed = 0;
        for (int f = 1; f < frames.Count; f++)
            changed = Math.Max(changed, Math.Abs(frames[f].Length - frames[f - 1].Length) + frames[f].Zip(frames[f - 1]).Count(p => p.First != p.Second));
        return changed <= 6 && frames.Count > 1 && frames.All(f => !f.Contains('\n')) ? 110 : Math.Clamp(4000 / Math.Max(1, frames.Count), 120, 420);
    }

    // ------------------------------------------------------------------ one picture

    private string Pre(List<Drawing> drawings)
    {
        var html = new StringBuilder("<pre class=\"term\">");
        string open = "\n";
        bool openIsFlat = true;
        foreach (Run[] part in Parts(drawings))
        {
            // Without a background or a line, a space looks the same in every style: it joins the run before it.
            string link = part[0].Link;
            bool flat = link.Length == 0 && part.All(r => r.Back.Length == 0 && !r.Effects.Contains("decoration"));
            if (flat && openIsFlat && part[0].Text.AsSpan().Trim(" \n").IsEmpty)
            {
                html.Append(part[0].Text);
                continue;
            }

            string name = ClassOf(drawings, part);
            string key = link + "\n" + name;
            if (key != open)
            {
                Close(html, open);
                if (link.Length > 0) html.Append($"<a href=\"{link}\">");
                if (name.Length > 0) html.Append($"<b class={name}>"); // short, because half of the site is these tags
                open = key;
                openIsFlat = flat;
            }

            Characters(html, part[0].Text);
        }

        Close(html, open);
        return html.Append("</pre>").ToString();
    }

    private static void Close(StringBuilder html, string open)
    {
        if (!open.EndsWith('\n')) html.Append("</b>");
        if (!open.StartsWith('\n')) html.Append("</a>");
    }

    /// <summary>Cuts the runs of all themes at the same places: every part has one style per theme.</summary>
    private static IEnumerable<Run[]> Parts(List<Drawing> drawings)
    {
        int[] run = new int[drawings.Count], offset = new int[drawings.Count];
        while (run[0] < drawings[0].Runs.Count)
        {
            int length = drawings.Select((d, i) => d.Runs[run[i]].Text.Length - offset[i]).Min();
            // Full blocks are a part of their own, see ClassOf.
            ReadOnlySpan<char> text = drawings[0].Runs[run[0]].Text.AsSpan(offset[0], length);
            int blocks = text[0] == '█' ? text.IndexOfAnyExcept('█') : text.IndexOf('█');
            if (blocks > 0) length = blocks;
            var part = new Run[drawings.Count];
            for (int i = 0; i < part.Length; i++)
            {
                Run whole = drawings[i].Runs[run[i]];
                part[i] = whole with { Text = whole.Text.Substring(offset[i], length) };
                offset[i] += length;
                if (offset[i] == whole.Text.Length) (run[i], offset[i]) = (run[i] + 1, 0);
            }

            yield return part;
        }
    }

    /// <summary>
    /// Escapes the text and gives characters that many fonts take from another font their own cell,
    /// so the columns stay straight.
    /// </summary>
    private static void Characters(StringBuilder html, string text)
    {
        int start = 0;
        while (start < text.Length)
        {
            int end = start;
            while (end < text.Length && IsInEveryFont(text[end]) && (end + 1 == text.Length || IsInEveryFont(text[end + 1]))) end++;
            if (end > start)
            {
                html.Append(Escape(text[start..end]));
                start = end;
                continue;
            }

            int length = StringInfo.GetNextTextElementLength(text, start);
            string element = text.Substring(start, length);
            html.Append(CharacterWidth.Width(element) switch
            {
                1 when length == 1 && IsInEveryFont(element[0]) => Escape(element),
                > 1 => $"<i class=\"w\">{Escape(element)}</i>",
                _ => $"<i>{Escape(element)}</i>",
            });
            start += length;
        }
    }

    /// <summary>Letters, signs, lines and blocks: every font for terminals has them.</summary>
    private static bool IsInEveryFont(char c) => c < 0x300 || c is >= '\u0370' and < '\u0530' or >= '\u2010' and <= '\u2026' or '€' or >= '\u2500' and <= '\u259f';

    // ------------------------------------------------------------------ colors

    private string ClassOf(List<Drawing> drawings, Run[] part)
    {
        var css = new StringBuilder();
        bool textColor = true, noBack = true;
        for (int i = 0; i < part.Length; i++)
        {
            textColor &= part[i].Front.Length == 0 || part[i].Front == drawings[i].Front;
            noBack &= part[i].Back.Length == 0;
        }

        if (!textColor) css.Append($"color:{Value(drawings, i => part[i].Front.Length == 0 ? drawings[i].Front : part[i].Front)};");
        if (!noBack) css.Append($"background:{Value(drawings, i => part[i].Back.Length == 0 ? "transparent" : part[i].Back)};");
        // Full blocks in a row must look like one bar, without fine lines between the characters.
        if (noBack && part[0].Text.AsSpan().Trim('█').IsEmpty) css.Append("background:currentColor;");
        css.Append(part[0].Effects);
        if (css.Length == 0) return "";
        string rule = css.ToString();
        if (!_classes.TryGetValue(rule, out string? name)) _classes[rule] = name = "S" + Short(_classes.Count);
        return name;
    }

    /// <summary>A color that is the same in all themes stays as it is, all others become a variable.</summary>
    private string Value(List<Drawing> drawings, Func<int, string> color)
    {
        var values = new string?[_themes.Count];
        string first = color(0);
        bool same = true;
        for (int i = 0; i < drawings.Count; i++)
        {
            string value = color(i);
            same &= value == first;
            if (drawings[i].Theme >= 0) values[drawings[i].Theme] = value;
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
        var css = new StringBuilder($"/* {_themes[theme].Name} */\n:root{{--bg:{paint.Page};--fg:{paint.Text};--day:{paint.Day};--night:{paint.Night};{paint.Pad}");
        for (int i = 0; i < _values.Count; i++)
        {
            // This theme draws the picture with other characters, so the one with this color is hidden: no color of its own.
            css.Append($"--c{Short(i)}:{_values[i][theme] ?? "initial"};");
        }

        return css.Append("}\n").ToString();
    }

    // ------------------------------------------------------------------ reading

    /// <summary>Reads the HTML of <see cref="ScreenText.Html"/>: one pre, in it runs of text, span and links.</summary>
    private static Drawing Read(int theme, string html)
    {
        int at = html.IndexOf('>') + 1;
        string page = Property(html[..at], "background"), front = Property(html[..at], "color");
        var runs = new List<Run>();
        string link = "", style = "";
        while (at < html.Length)
        {
            if (html[at] == '<')
            {
                int end = html.IndexOf('>', at) + 1;
                string tag = html[at..end];
                if (tag.StartsWith("<a ", StringComparison.Ordinal)) link = Attribute(tag, "href");
                else if (tag == "</a>") link = "";
                else if (tag.StartsWith("<span", StringComparison.Ordinal)) style = Attribute(tag, "style");
                else if (tag == "</span>") style = "";
                at = end;
                continue;
            }

            int next = html.IndexOf('<', at);
            string text = WebUtility.HtmlDecode(html[at..next]);
            string effects = string.Concat(style.Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Where(p => !p.StartsWith("color:", StringComparison.Ordinal) && !p.StartsWith("background:", StringComparison.Ordinal)).Select(p => p + ";"));
            runs.Add(new Run(text, Property(style, "color"), Property(style, "background"), effects, link));
            at = next;
        }

        return new Drawing(theme, page, front, runs.Select(r => r.Front).Concat(runs.Select(r => r.Back)).Distinct().Count() > ManyColors ? Fewer(runs) : runs);
    }

    /// <summary>A photo has more colors than this, a component never.</summary>
    private const int ManyColors = 64;

    /// <summary>
    /// A photo has hundreds of colors that differ by one step, and each would be a rule that every page loads.
    /// Steps of eight look the same, and equal neighbors become one run.
    /// </summary>
    private static List<Run> Fewer(List<Run> runs)
    {
        var fewer = new List<Run>();
        foreach (Run run in runs)
        {
            Run next = run with { Front = Step(run.Front), Back = Step(run.Back) };
            if (fewer.Count > 0 && fewer[^1] with { Text = next.Text } == next) fewer[^1] = next with { Text = fewer[^1].Text + next.Text };
            else fewer.Add(next);
        }

        return fewer;

        static string Step(string color)
        {
            if (color.Length != 7 || color[0] != '#') return color;
            int[] parts = [.. Enumerable.Range(0, 3).Select(i => Math.Min(255, (Convert.ToInt32(color.Substring(1 + 2 * i, 2), 16) + 4) / 8 * 8))];
            return $"#{parts[0]:x2}{parts[1]:x2}{parts[2]:x2}";
        }
    }

    private static string Attribute(string tag, string name)
    {
        int start = tag.IndexOf(name + "=\"", StringComparison.Ordinal);
        if (start < 0) return "";
        start += name.Length + 2;
        return tag[start..tag.IndexOf('"', start)];
    }

    private static string Property(string css, string name)
    {
        foreach (string part in css.Split(';', '"'))
            if (part.StartsWith(name + ":", StringComparison.Ordinal)) return part[(name.Length + 1)..];
        return "";
    }

    /// <summary>The text color and the page color that the library gives a style in this theme.</summary>
    internal static (string Front, string Page) ColorOf(UiTheme theme, UiColor color)
    {
        // A block and not a letter: the color of letters is changed until they can be read.
        Drawing drawing = Read(0, ScreenText.Html(Buffer(UI.Line().Styled("█", UiStyle.Plain.Color(color))), theme));
        return (drawing.Runs[0].Front.Length == 0 ? drawing.Front : drawing.Runs[0].Front, drawing.Page);

        static ScreenBuffer Buffer(UiComponent component)
        {
            var buffer = ScreenBuffer.Create(1, 1);
            component.RenderComponent(buffer, 0, 0, 1, 1);
            return buffer;
        }
    }

    private static string Escape(string text) => SiteText.Escape(text);
}

/// <summary>One drawing of a picture. It is good for windows from <paramref name="Smallest"/> columns to <paramref name="Largest"/>.</summary>
/// <param name="Columns">The columns that are used.</param>
/// <param name="Step">The milliseconds between two frames.</param>
/// <param name="Html">The boxes, without the start of the first tag: the class comes from the place where the picture is.</param>
internal sealed record Cut(int Largest, int Smallest, int Columns, int Rows, int Frames, int Step, List<string> Html);

/// <summary>A picture at all its widths.</summary>
/// <param name="Colors">CSS with the colors of the box when the picture has a theme of its own.</param>
internal sealed record SitePicture(IReadOnlyList<Cut> Cuts, string Colors)
{
    public int Frames => Cuts[0].Frames;
    public int Step => Cuts[0].Step;
    public int Columns => Cuts[0].Columns;
}

/// <summary>The colors that the page itself takes from a theme.</summary>
/// <param name="Day">The accent for links on light paper.</param>
/// <param name="Night">The accent for links on a dark page.</param>
/// <param name="Pad">The colors of the small picture of the theme.</param>
internal sealed record ThemePaint(string Page, string Text, string Day, string Night, string Pad)
{
    private static readonly UiColor DayPaper = "#eef0f4", NightPaper = "#272b35";

    public static ThemePaint Of(UiTheme theme)
    {
        string Front(UiColor color) => PictureBook.ColorOf(theme, color).Front;
        string page = PictureBook.ColorOf(theme, theme.Text).Page, accent = Front(theme.Accent);
        return new ThemePaint(page, Front(theme.Text), Readable(accent, DayPaper, "#000000"), Readable(accent, NightPaper, "#ffffff"),
            $"--p0:{page};--p1:{accent};--p2:{Front(theme.Secondary)};--p3:{Front(theme.Warning)};");
    }

    /// <summary>Moves the accent towards black or white until it can be read as text on the page.</summary>
    private static string Readable(string accent, UiColor paper, UiColor towards)
    {
        UiColor color = accent;
        for (int step = 0; step < 30 && UiTheme.Contrast(color, paper) < 5.2; step++) color = color.Mix(towards, 0.08);
        return $"#{color.R:x2}{color.G:x2}{color.B:x2}";
    }
}
