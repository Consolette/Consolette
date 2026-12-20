namespace Consolette;

/// <summary>The colors of code while somebody types it: one style for every <c>char</c> of the text.</summary>
internal sealed class TypedColors(string language)
{
    private readonly CodeLanguage.Kind _language = CodeLanguage.Find(language);
    private string? _text;
    private CodePaint? _paint;
    private UiStyle[] _styles = [];

    /// <summary>The styles for this text. They are kept until the text or the theme is another one.</summary>
    public UiStyle[] Of(string text, UiTheme theme)
    {
        CodePaint paint = CodePaint.For(theme);
        if (ReferenceEquals(text, _text) && ReferenceEquals(paint, _paint)) return _styles;
        (_text, _paint) = (text, paint);
        if (_styles.Length < text.Length) _styles = new UiStyle[Math.Max(64, text.Length * 2)];
        _styles.AsSpan().Fill(theme.TextStyle);
        int line = 0;
        // A tab is one character here, so every part of a row stands at its place in the text.
        foreach (Row row in Highlighter.Rows(text.Replace('\t', ' '), _language, paint))
        {
            int at = line;
            foreach (TextSegment part in row)
            {
                _styles.AsSpan(at, part.Text.Length).Fill(part.Style);
                at += part.Text.Length;
            }

            line = text.IndexOf('\n', line) + 1;
            if (line == 0) break;
        }

        return _styles;
    }
}
