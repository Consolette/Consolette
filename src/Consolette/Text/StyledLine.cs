using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>
/// Text in one or more colors, built by chaining: <c>UI.Line("Build ").Success("passed").Muted(" in 3 s")</c>, or
/// written with tags: <c>UI.Markup("Build &lt;success&gt;passed&lt;/&gt;")</c>. It wraps between words when the window is
/// narrow; every word keeps its color. The colors come from the theme that is active when it is drawn.
/// </summary>
public sealed partial class StyledLine : UiComponent
{
    private readonly List<Markup.Piece> _pieces;
    private bool _oneRow;

    internal StyledLine(string text)
    {
        _pieces = [];
        Text(text);
    }

    internal StyledLine(List<Markup.Piece> pieces) => _pieces = pieces;

    /// <summary>A plain text can stand where a styled one is expected.</summary>
    public static implicit operator StyledLine(string text) => new(text);

    /// <summary>Adds text in the normal color.</summary>
    public StyledLine Text(string text) => Add(text, Tone.Default);

    /// <summary>Adds text in the theme's accent color.</summary>
    public StyledLine Accent(string text) => Add(text, Tone.Accent);

    /// <summary>Adds text in the theme's success color.</summary>
    public StyledLine Success(string text) => Add(text, Tone.Success);

    /// <summary>Adds text in the theme's warning color.</summary>
    public StyledLine Warning(string text) => Add(text, Tone.Warning);

    /// <summary>Adds text in the theme's error color.</summary>
    public StyledLine Error(string text) => Add(text, Tone.Error);

    /// <summary>Adds text in the theme's information color.</summary>
    public StyledLine Info(string text) => Add(text, Tone.Info);

    /// <summary>Adds muted text.</summary>
    public StyledLine Muted(string text) => Add(text, Tone.Muted);

    /// <summary>Adds bold text.</summary>
    public StyledLine Bold(string text) => Add(text, Tone.Default, UiStyle.Plain.Bold());

    /// <summary>Adds italic text.</summary>
    public StyledLine Italic(string text) => Add(text, Tone.Default, UiStyle.Plain.Italic());

    /// <summary>Adds text with any style. A color is a style too: <c>.Styled("hot", UiColor.Orange)</c>.</summary>
    public StyledLine Styled(string text, UiStyle style) => Add(text, Tone.Default, style);

    /// <summary>Adds text in the color of a tone.</summary>
    public StyledLine Styled(string text, Tone tone) => Add(text, tone);

    /// <summary>Adds text that opens a web address or a file on a click: <c>.Link("open", "/tmp/my file.txt")</c>.</summary>
    public StyledLine Link(string text, string address) => Add(text, Tone.Accent, UiStyle.Plain.Underline().Link(address));

    /// <summary>Adds text whose color flows through the gradient of the theme.</summary>
    public StyledLine Gradient(string text)
    {
        if (!string.IsNullOrEmpty(text)) _pieces.Add(new Markup.Piece(RowKit.Clean(text), new Markup.Paint(Tone.Default, default, string.Empty)));
        return this;
    }

    /// <summary>Adds text with tags such as <c>&lt;b&gt;</c> or <c>&lt;orange&gt;</c>.</summary>
    public StyledLine Markup(string text)
    {
        _pieces.AddRange(Consolette.Markup.Parse(RowKit.Clean(text ?? string.Empty)));
        return this;
    }

    /// <summary>Adds text with tags. The values in it are never read as tags.</summary>
    [OverloadResolutionPriority(1)]
    public StyledLine Markup(MarkupText text)
    {
        _pieces.AddRange(text.Pieces());
        return this;
    }

    /// <summary>Stays in one row: what does not fit is cut and ends with "…".</summary>
    public StyledLine Shorten()
    {
        _oneRow = true;
        return this;
    }

    /// <summary>The text without colors.</summary>
    public string PlainText => string.Concat(_pieces.Select(p => p.Text));

    /// <summary>Adds the pieces of another text with their colors.</summary>
    internal StyledLine Append(StyledLine? other)
    {
        if (other is not null) _pieces.AddRange(other._pieces);
        return this;
    }

    /// <summary>The same text, so that more can be added without changing this one.</summary>
    internal StyledLine Copy() => new([.. _pieces]) { _oneRow = _oneRow, _highlight = _highlight };

    /// <summary>The same line; the parts without a color of their own get this style.</summary>
    internal StyledLine In(UiStyle style) =>
        new([.. _pieces.Select(piece => piece with { Paint = piece.Paint.On(new Markup.Paint(Tone.Default, style, null)) })]) { _oneRow = _oneRow, _highlight = _highlight };

    /// <summary>A copy with other texts in the same colors.</summary>
    internal StyledLine Change(Func<string, string> change) => new([.. _pieces.Select(piece => piece with { Text = change(piece.Text) })]) { _oneRow = _oneRow, _highlight = _highlight };

    /// <summary>The same text without line breaks, for a name that has one row.</summary>
    internal StyledLine InOneRow() => !_pieces.Exists(piece => piece.Text.AsSpan().ContainsAny('\r', '\n')) ? this
        : new([.. _pieces.Select(piece => new Markup.Piece(piece.Text.ReplaceLineEndings(" "), piece.Paint))]) { _oneRow = _oneRow, _highlight = _highlight };

    /// <summary>A copy with this text before or behind it.</summary>
    internal StyledLine With(string before, string after) =>
        new([new Markup.Piece(before, new Markup.Paint(Tone.Default, default, null)), .. _pieces, new Markup.Piece(after, new Markup.Paint(Tone.Default, default, null))]) { _oneRow = _oneRow };

    private StyledLine Add(string text, Tone tone, UiStyle style = default)
    {
        // Codes of another program would give wrong widths. Its colors come in with UI.Ansi.
        if (!string.IsNullOrEmpty(text)) _pieces.Add(new Markup.Piece(RowKit.Clean(text), new Markup.Paint(tone, style, null)));
        return this;
    }

    /// <summary>The text in one row. What has no color of its own gets <paramref name="under"/>.</summary>
    internal Row Row(UiTheme theme, UiStyle under)
    {
        var row = new Row();
        foreach (Markup.Piece one in _pieces)
        {
            Markup.Piece piece = one.Text.Contains('\t') ? one with { Text = RowKit.Expand(one.Text, row.Columns()) } : one;
            row.Put(Highlighted(piece, theme, under) ?? piece.Paint.Row(piece.Text, theme, under));
        }

        return UI.Plain ? PlainRows.Of(row) : row;
    }

    internal List<Row> Layout(int width) => Layout(width, ThemeManager.Current.TextStyle);

    internal List<Row> Layout(int width, UiStyle under)
    {
        UiTheme theme = ThemeManager.Current;
        Row row = Row(theme, under);
        List<Row> rows = _oneRow && !UI.Plain ? [row.Cut(width)] : TextLayout.Wrap(row, width);
        return theme.Glyphs == ThemeGlyphs.Ascii ? [.. rows.Select(RowKit.ToAscii)] : rows;
    }

    internal override List<Row> RowsFor(int width) => Layout(width);

    internal override List<Row> Fill(int width, int height) => Layout(width);

    /// <summary>Measures the size the component wants at the given maximum width.</summary>
    public override (int Width, int Height) Measure(int availableWidth) => TextLayout.SizeOf(Layout(availableWidth));

    /// <summary>Renders the component into the buffer at (x, y) and returns the rows used.</summary>
    public override int RenderComponent(Rendering.ScreenBuffer buffer, int x, int y, int width, int height)
        => width < 1 || height < 1 ? 0 : TextLayout.Draw(buffer, x, y, Layout(width), height);
}
