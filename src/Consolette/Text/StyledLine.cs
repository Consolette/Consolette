using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>
/// Text in one or more colors, built by chaining: <c>UI.Line("Build ").Success("passed").Muted(" in 3 s")</c>, or
/// written with tags: <c>UI.Markup("Build &lt;success&gt;passed&lt;/&gt;")</c>. It wraps between words when the window is
/// narrow; every word keeps its color. The colors come from the theme that is active when it is drawn.
/// </summary>
[InterpolatedStringHandler]
public sealed partial class StyledLine : UiComponent
{
    private readonly string _plain = string.Empty; // most texts have no colors, they need no list
    private readonly string? _coded; // the text with the color codes that it came with
    private readonly bool _isNull;
    private List<Markup.Piece>? _pieces;
    private bool _oneRow;

    internal StyledLine(string? text)
    {
        // Codes of another program would give wrong widths. Its colors come in with UI.Ansi.
        _plain = text is null ? string.Empty : RowKit.Clean(text);
        _isNull = text is null;
        if (text is not null && _plain.Length != text.Length) _coded = text;
    }

    internal StyledLine(List<Markup.Piece> pieces) => _pieces = pieces;

    /// <summary>Used by the compiler for <c>$"…"</c>: every place that takes a text reads the tags and the formats in it.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public StyledLine(int literalLength, int formattedCount) : base(literalLength, formattedCount)
    {
    }

    /// <summary>A plain text can stand where a styled one is expected. It is shown as it is, tags in it are not read.</summary>
    public static implicit operator StyledLine(string? text) => new(text);

    private List<Markup.Piece> Pieces => _pieces ??= Draft?.Pieces() ?? (_plain.Length == 0 ? [] : [new Markup.Piece(_plain, default)]);

    internal override StyledLine? AsText => this;

    /// <summary>True for a text without any color, tag or other setting: <see cref="PlainText"/> is all of it.</summary>
    internal bool IsPlain => _pieces is null && Draft is null && !_oneRow && _highlight is null;

    /// <summary>The pieces with their colors, for a text that takes this one in.</summary>
    internal List<Markup.Piece> Parts => Pieces;

    /// <summary>A plain text with the codes of another program, for the lines of a log.</summary>
    internal string Source => _coded ?? _plain;

    /// <summary>The text for a place that takes any value: a plain string stays one, and no string stays no value.</summary>
    internal object? AsValue => _isNull ? null : IsPlain ? _coded ?? _plain : this;

    /// <summary>True when there is nothing to show.</summary>
    internal bool IsEmpty => _pieces is null && Draft is null ? _plain.Length == 0 : Pieces.TrueForAll(piece => piece.Text.Length == 0);

    /// <summary>Adds text in the normal color.</summary>
    public StyledLine Text(StyledLine text) => Add(text, Tone.Default);

    /// <summary>Adds text in the theme's accent color.</summary>
    public StyledLine Accent(StyledLine text) => Add(text, Tone.Accent);

    /// <summary>Adds text in the theme's success color.</summary>
    public StyledLine Success(StyledLine text) => Add(text, Tone.Success);

    /// <summary>Adds text in the theme's warning color.</summary>
    public StyledLine Warning(StyledLine text) => Add(text, Tone.Warning);

    /// <summary>Adds text in the theme's error color.</summary>
    public StyledLine Error(StyledLine text) => Add(text, Tone.Error);

    /// <summary>Adds text in the theme's information color.</summary>
    public StyledLine Info(StyledLine text) => Add(text, Tone.Info);

    /// <summary>Adds muted text.</summary>
    public StyledLine Muted(StyledLine text) => Add(text, Tone.Muted);

    /// <summary>Adds bold text.</summary>
    public StyledLine Bold(StyledLine text) => Add(text, Tone.Default, UiStyle.Plain.Bold());

    /// <summary>Adds italic text.</summary>
    public StyledLine Italic(StyledLine text) => Add(text, Tone.Default, UiStyle.Plain.Italic());

    /// <summary>Adds text with any style. A color is a style too: <c>.Styled("hot", UiColor.Orange)</c>.</summary>
    public StyledLine Styled(StyledLine text, UiStyle style) => Add(text, Tone.Default, style);

    /// <summary>Adds text in the color of a tone.</summary>
    public StyledLine Styled(StyledLine text, Tone tone) => Add(text, tone);

    /// <summary>Adds text that opens a web address or a file on a click: <c>.Link("open", "/tmp/my file.txt")</c>.</summary>
    public StyledLine Link(StyledLine text, string address) => Add(text, Tone.Accent, UiStyle.Plain.Underline().Link(address));

    /// <summary>Adds text whose color flows through the gradient of the theme.</summary>
    public StyledLine Gradient(StyledLine text) => Add(text, new Markup.Paint(Tone.Default, default, string.Empty));

    /// <summary>Adds text with tags such as <c>&lt;b&gt;</c> or <c>&lt;orange&gt;</c>, for a text that comes from a file or a setting.</summary>
    public StyledLine Markup(string text)
    {
        Pieces.AddRange(Consolette.Markup.Parse(RowKit.Clean(text ?? string.Empty)));
        return this;
    }

    /// <summary>Adds text with tags: <c>.Markup($"&lt;b&gt;{name}&lt;/&gt;")</c>. The values in it are never read as tags.</summary>
    [OverloadResolutionPriority(1)]
    public StyledLine Markup(MarkupText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        Pieces.AddRange(text.Pieces());
        return this;
    }

    /// <summary>Stays in one row: what does not fit is cut and ends with "…".</summary>
    public StyledLine Shorten()
    {
        _oneRow = true;
        return this;
    }

    /// <summary>The text without colors.</summary>
    public string PlainText => _pieces is null && Draft is null ? _plain : Pieces.Count == 1 ? Pieces[0].Text : string.Concat(Pieces.ConvertAll(p => p.Text));

    /// <summary>Adds the pieces of another text with their colors.</summary>
    internal StyledLine Append(StyledLine? other)
    {
        if (other is not null) Pieces.AddRange(other.Pieces);
        return this;
    }

    /// <summary>The same text, so that more can be added without changing this one.</summary>
    internal StyledLine Copy() => new([.. Pieces]) { _oneRow = _oneRow, _highlight = _highlight };

    /// <summary>The same line; the parts without a color of their own get this style.</summary>
    internal StyledLine In(UiStyle style) =>
        new(Pieces.ConvertAll(piece => piece with { Paint = piece.Paint.On(new Markup.Paint(Tone.Default, style, null)) })) { _oneRow = _oneRow, _highlight = _highlight };

    /// <summary>A copy with other texts in the same colors.</summary>
    internal StyledLine Change(Func<string, string> change) => new(Pieces.ConvertAll(piece => piece with { Text = change(piece.Text) })) { _oneRow = _oneRow, _highlight = _highlight };

    /// <summary>The same text without line breaks and tabs, for a name that has one row.</summary>
    internal StyledLine InOneRow()
    {
        if (IsPlain) return _plain.AsSpan().ContainsAny('\r', '\n', '\t') ? new StyledLine(RowKit.OneRow(_plain)) : this;
        return !Pieces.Exists(piece => piece.Text.AsSpan().ContainsAny('\r', '\n', '\t')) ? this : Change(RowKit.OneRow);
    }

    /// <summary>A copy with this text before or behind it.</summary>
    internal StyledLine With(string before, string after) =>
        new([new Markup.Piece(before, new Markup.Paint(Tone.Default, default, null)), .. Pieces, new Markup.Piece(after, new Markup.Paint(Tone.Default, default, null))]) { _oneRow = _oneRow };

    private StyledLine Add(StyledLine? text, Tone tone, UiStyle style = default) => Add(text, new Markup.Paint(tone, style, null));

    /// <summary>Adds a text. What has a color of its own in it keeps it.</summary>
    private StyledLine Add(StyledLine? text, Markup.Paint paint)
    {
        if (text is null || text.IsEmpty) return this;
        if (text.IsPlain) Pieces.Add(new Markup.Piece(text._plain, paint));
        else Pieces.AddRange(text.Pieces.ConvertAll(piece => piece with { Paint = piece.Paint.On(paint) }));
        return this;
    }

    /// <summary>The text in one row. What has no color of its own gets <paramref name="under"/>.</summary>
    internal Row Row(UiTheme theme, UiStyle under)
    {
        var row = new Row();
        foreach (Markup.Piece one in Pieces)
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
        List<Row> rows = _oneRow && !UI.Plain ? [InOneRow().Row(theme, under).Cut(width)] : TextLayout.Wrap(Row(theme, under), width);
        return theme.Glyphs == ThemeGlyphs.Ascii ? rows.ConvertAll(RowKit.ToAscii) : rows;
    }

    internal override List<Row> RowsFor(int width) => Layout(width);

    internal override List<Row> Fill(int width, int height) => Layout(width);

    /// <summary>Measures the size the component wants at the given maximum width.</summary>
    public override (int Width, int Height) Measure(int availableWidth) => TextLayout.SizeOf(Layout(availableWidth));

    /// <summary>Renders the component into the buffer at (x, y) and returns the rows used.</summary>
    public override int RenderComponent(Rendering.ScreenBuffer buffer, int x, int y, int width, int height)
        => width < 1 || height < 1 ? 0 : TextLayout.Draw(buffer, x, y, Layout(width), height);
}

/// <summary>Helps where only the words of a text count.</summary>
internal static class StyledLines
{
    /// <summary>The text without colors. No text is an empty one.</summary>
    public static string Plain(this StyledLine? text) => text?.PlainText ?? string.Empty;

    /// <summary>The text without colors, or <paramref name="other"/> when there is none.</summary>
    public static string Or(this StyledLine? text, string other) => text is null || string.IsNullOrWhiteSpace(text.PlainText) ? other : text.PlainText;
}
