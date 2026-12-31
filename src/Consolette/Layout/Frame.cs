using Consolette.Rendering;

namespace Consolette;

/// <summary>Draws a frame around rows. Panes, columns, cards and callouts use it.</summary>
internal sealed class Frame(PaneStyle look, UiTheme theme)
{
    public UiStyle? Border { get; set; }
    public int Sides { get; init; } = 1;
    public int Rows { get; init; }
    public Row Title { get; init; } = [];
    public Row Footer { get; init; } = [];
    public TextAlignment FooterAlignment { get; init; }

    private bool Has(PaneSides side) => (look.Sides & side) != 0;

    /// <summary>The columns that are not content: lines, space and shadow.</summary>
    public int Across => UI.Plain ? 0 : (Has(PaneSides.Left) ? 1 : 0) + (Has(PaneSides.Right) ? 1 : 0) + 2 * Sides + (look.Shadow ? 1 : 0);

    /// <summary>The rows that are not content: lines, title, space and shadow.</summary>
    public int Down => UI.Plain ? Math.Min(1, Title.Count) + Math.Min(1, Footer.Count) : ((Has(PaneSides.Top) && !look.TitleBand) || Title.Count > 0 ? 1 : 0) + (Has(PaneSides.Bottom) ? 1 : 0) + 2 * Rows + (look.Shadow ? 1 : 0);

    /// <summary>The width that title and footer need.</summary>
    public int LeastWidth => Math.Max(Title.Count > 0 ? Title.Columns() + 6 : 0, Footer.Count > 0 ? Footer.Columns() + 6 : 0) + (look.Shadow ? 1 : 0);

    public List<Row> Around(List<Row> content, int width, int height = 0, int least = 0)
    {
        if (UI.Plain) return PlainRows.Framed(Title, content, Footer, Math.Max(height, least));
        int outer = Math.Max(1, width - (look.Shadow && width > 4 ? 1 : 0));
        bool top = Has(PaneSides.Top) && !look.TitleBand, bottom = Has(PaneSides.Bottom);
        bool band = look.TitleBand && Title.Count > 0;
        bool titleRow = !top && !band && Title.Count > 0; // no line that could carry the title
        int inside = height > 0 ? Math.Max(0, height - Down) : Math.Max(content.Count, least - Down);
        int total = inside + Down - (look.Shadow ? 1 : 0);

        var rows = new List<Row>(total + 1);
        if (top) rows.Add(Edge(look.TopLeft, look.Horizontal, look.TopRight, outer, 0, total, Title, look.TitleAlignment));
        if (band)
        {
            UiStyle fill = RowKit.Filled(Paint(0, 0, outer, total).Foreground).Bold();
            string text = " " + RowKit.Shorten(string.Concat(Title.Select(s => s.Text)), outer - 2) + " ";
            rows.Add(RowKit.Of(text, fill).Aligned(outer, look.TitleAlignment).OnStyle(fill));
        }

        if (titleRow) rows.Add(Side(Title, outer, rows.Count, total));
        for (int i = 0; i < Rows; i++) rows.Add(Side([], outer, rows.Count, total));
        for (int i = 0; i < inside; i++) rows.Add(Side(i < content.Count ? content[i] : [], outer, rows.Count, total));
        for (int i = 0; i < Rows; i++) rows.Add(Side([], outer, rows.Count, total));
        if (bottom) rows.Add(Edge(look.BottomLeft, look.Bottom ?? look.Horizontal, look.BottomRight, outer, total - 1, total, Footer, FooterAlignment));
        if (!look.Shadow || width <= 4) return rows;

        UiStyle shade = theme.IsLight ? UiColor.Rgb(176, 180, 190) : UiColor.Rgb(72, 76, 88);
        for (int i = 1; i < rows.Count; i++) rows[i] = rows[i].Pad(outer).Put("█", shade);
        rows.Add(new Row().Put(" ", default).Put(RowKit.Repeat('▀', outer), shade));
        return rows;
    }

    /// <summary>A line instead of this row of the frame. It grows out of the sides when there is a character for it.</summary>
    public Row Divided(Row row)
    {
        int width = row.Columns(), left = Has(PaneSides.Left) ? 1 : 0, right = Has(PaneSides.Right) ? 1 : 0;
        return End(row.Take(0, left), "├┠╟").Put(RowKit.Repeat(look.Ascii ? '-' : '─', width - left - right), theme.BorderStyle).Put(End(row.Take(width - right, width), "┤┨╢"));

        static Row End(Row edge, string joints) => [.. edge.Select(s => new TextSegment(s.Text switch
        {
            "│" => joints[..1], "┃" => joints[1..2], "║" => joints[2..], _ => s.Text,
        }, s.Style))];
    }

    private UiStyle Paint(int column, int row, int width, int height)
    {
        if (Border is { } own) return own;
        if (look.Gradient) return theme.Gradient.At((column + 2.0 * row) / Math.Max(1, width - 1 + 2.0 * (height - 1)));
        return look.BorderTone is { } tone ? tone.Style(theme).Bold(false) : theme.BorderStyle;
    }

    /// <summary>A horizontal line with a text in it.</summary>
    private Row Edge(char left, char line, char right, int width, int y, int height, Row text, TextAlignment alignment)
    {
        if (width == 1) return RowKit.Of(line.ToString(), Paint(0, y, 1, height));
        string glyphs = left + RowKit.Repeat(line, width - 2) + right;
        int room = width - 6;
        Row label = text.Count > 0 && room > 0 ? new Row().Put(" ", default).Put(text.Cut(room)).Put(" ", default) : [];
        int columns = label.Columns();
        int start = alignment switch
        {
            TextAlignment.Center => (width - columns) / 2,
            TextAlignment.Right => width - columns - 2,
            _ => 2,
        };
        if (columns == 0) return Line(glyphs, 0, y, width, height);
        return Line(glyphs[..start], 0, y, width, height).Put(label).Put(Line(glyphs[(start + columns)..], start + columns, y, width, height));
    }

    private Row Line(string glyphs, int start, int y, int width, int height)
    {
        if (!look.Gradient || Border is not null) return RowKit.Of(glyphs, Paint(start, y, width, height));
        var row = new Row(glyphs.Length);
        for (int i = 0; i < glyphs.Length; i++) row.Put(glyphs[i].ToString(), Paint(start + i, y, width, height));
        return row;
    }

    /// <summary>A row of content between the lines at the sides.</summary>
    private Row Side(Row content, int width, int y, int height)
    {
        int left = Has(PaneSides.Left) && width > 1 ? 1 : 0, right = Has(PaneSides.Right) && width > 1 ? 1 : 0;
        int space = Math.Min(Sides, Math.Max(0, width - left - right - 1) / 2);
        int inner = Math.Max(0, width - left - right - 2 * space);
        Row middle = new Row().Put(RowKit.Space(space), default).Put(content.Cut(inner)).Pad(width - left - right);
        if (look.Filled) middle = middle.On(theme.Surface);
        var row = new Row();
        if (left > 0) row.Put(look.Vertical.ToString(), look.Filled ? Paint(0, y, width, height).On(theme.Surface) : Paint(0, y, width, height));
        row.Put(middle);
        if (right > 0) row.Put((look.Right ?? look.Vertical).ToString(), Paint(width - 1, y, width, height));
        return row;
    }
}
