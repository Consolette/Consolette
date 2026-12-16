namespace Consolette;

public sealed partial class StyledLine
{
    private HighlightRules? _highlight;

    /// <summary>
    /// Colors the values in the text by themselves: numbers with their units, web addresses, paths, dates, versions, IP
    /// addresses, texts in quotes, true and false, name=value and words such as ERROR. Parts that already have a color keep it.
    /// <c>UI.Line("GET /api/orders took 23 ms").Highlight()</c>
    /// </summary>
    public StyledLine Highlight()
    {
        _highlight = (_highlight ?? HighlightRules.None).WithValues(true);
        return this;
    }

    /// <summary>Gives a word a color wherever it stands in the text: <c>.Highlight("timeout", Tone.Error)</c>. Upper and lower case are the same.</summary>
    public StyledLine Highlight(string word, Tone tone = Tone.Accent)
    {
        _highlight = (_highlight ?? HighlightRules.None).With(word, tone, default);
        return this;
    }

    /// <summary>Gives a word a style wherever it stands in the text: <c>.Highlight("beta", UiColor.Orange)</c>.</summary>
    public StyledLine Highlight(string word, UiStyle style)
    {
        _highlight = (_highlight ?? HighlightRules.None).With(word, Tone.Default, style);
        return this;
    }

    /// <summary>The same with rules that already exist, for a log.</summary>
    internal StyledLine Highlight(HighlightRules? rules)
    {
        if (rules is null) return this;
        StyledLine copy = Copy();
        copy._highlight = _highlight is null ? rules : _highlight.With(rules);
        return copy;
    }

    /// <summary>The piece with its values in color, or null when it stays as it is.</summary>
    private Row? Highlighted(Markup.Piece piece, UiTheme theme, UiStyle under)
    {
        if (_highlight is not { } rules || Consolette.PlainText.IsActive) return null;
        Markup.Paint paint = piece.Paint;
        if (paint.Tone != Tone.Default || paint.Gradient is not null || paint.Style.Foreground.Kind != ColorKind.None) return null;
        return rules.Row(piece.Text, theme, paint.Resolve(theme, under));
    }
}

/// <summary>What gets a color in a text by itself: the values, and words that the program names.</summary>
internal sealed class HighlightRules
{
    public static readonly HighlightRules None = new(false, []);

    [ThreadStatic] private static List<FoundValue>? _found;

    private readonly bool _values;
    private readonly (string Word, Tone Tone, UiStyle Style)[] _words;

    private HighlightRules(bool values, (string, Tone, UiStyle)[] words) => (_values, _words) = (values, words);

    public HighlightRules WithValues(bool values) => new(values, _words);

    public HighlightRules With(string word, Tone tone, UiStyle style)
    {
        ArgumentException.ThrowIfNullOrEmpty(word);
        return new HighlightRules(_values, [.. _words.Where(w => !w.Word.Equals(word, StringComparison.OrdinalIgnoreCase)), (word, tone, style)]);
    }

    public HighlightRules With(HighlightRules more) => new(_values || more._values, [.. more._words, .. _words]);

    /// <summary>The text with its colors, or null when nothing was found.</summary>
    public Row? Row(string text, UiTheme theme, UiStyle style)
    {
        if (_words.Length == 0) return Values(text, theme, style, null);
        Row? row = null;
        int done = 0;
        for (int i = 0; i < text.Length;)
        {
            (string word, Tone tone, UiStyle own) = WordAt(text, i);
            if (word is null)
            {
                i++;
                continue;
            }

            row ??= [];
            if (i > done) row = Values(text[done..i], theme, style, row);
            row!.Put(text.Substring(i, word.Length), own.Over(tone == Tone.Default ? style : tone.Style(theme)).Over(style));
            done = i += word.Length;
        }

        return row is null ? Values(text, theme, style, null) : done < text.Length ? Values(text[done..], theme, style, row) : row;
    }

    private (string Word, Tone Tone, UiStyle Style) WordAt(string text, int at)
    {
        foreach ((string Word, Tone Tone, UiStyle Style) rule in _words)
        {
            string word = rule.Word;
            if (string.Compare(text, at, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) != 0 || at + word.Length > text.Length) continue;
            // "error" is not a part of "terrors".
            if (char.IsLetterOrDigit(word[0]) && at > 0 && char.IsLetterOrDigit(text[at - 1])) continue;
            if (char.IsLetterOrDigit(word[^1]) && at + word.Length < text.Length && char.IsLetterOrDigit(text[at + word.Length])) continue;
            return rule;
        }

        return default;
    }

    /// <summary>Adds a text with its values in color to a row. Without a row: null when there are none.</summary>
    private Row? Values(string text, UiTheme theme, UiStyle style, Row? row)
    {
        if (!_values) return row?.Put(text, style);
        List<FoundValue> found = _found ??= [];
        found.Clear();
        ValueScanner.Scan(text, found);
        if (found.Count == 0) return row?.Put(text, style);
        row ??= [];
        int done = 0;
        foreach (FoundValue value in found)
        {
            if (value.Start > done) row.Put(text[done..value.Start], style);
            row.Put(text.Substring(value.Start, value.Length), StyleOf(value.Kind, theme).Over(style));
            done = value.Start + value.Length;
        }

        if (done < text.Length) row.Put(text[done..], style);
        return row;
    }

    /// <summary>The colors are the ones of code, so a number has the same color in a log and in JSON.</summary>
    private static UiStyle StyleOf(FoundKind kind, UiTheme theme)
    {
        CodePaint paint = CodePaint.For(theme);
        return kind switch
        {
            FoundKind.Number or FoundKind.Unit or FoundKind.Version => paint[CodePart.Number],
            FoundKind.Address or FoundKind.Email => paint[CodePart.Function].Underline(),
            FoundKind.Path or FoundKind.Network => paint[CodePart.Function],
            FoundKind.Date => paint[CodePart.Type],
            FoundKind.Quote => paint[CodePart.String],
            FoundKind.Literal => paint[CodePart.Literal],
            FoundKind.Good => theme.SuccessStyle.Bold(),
            FoundKind.Bad => theme.ErrorStyle.Bold(),
            FoundKind.Doubt => theme.WarningStyle.Bold(),
            FoundKind.Note => theme.InfoStyle.Bold(),
            _ => theme.MutedStyle, // names, ids and details
        };
    }
}
