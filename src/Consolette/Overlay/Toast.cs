namespace Consolette;

/// <summary>
/// A short message that lies in a corner of the picture and goes by itself: <c>UI.Toast("Saved")</c>. With more settings:
/// <c>new Toast("3 files are waiting", Tone.Warning).Title("Copy").At(Spot.BottomRight).Show()</c>. It works in a full screen and
/// over everything that moves; without a moving picture it is one normal line.
/// </summary>
public sealed class Toast : UiBlock<Toast>
{
    private const int MostColumns = 44;

    private readonly UiComponent _content;
    private readonly Tone _tone;
    private string? _sign;
    private ToastStyle? _style;
    private Spot? _spot;
    private TimeSpan? _stays;
    private bool _waits;

    /// <summary>Creates a message: a text or any component. The tone says what it means and chooses the sign.</summary>
    public Toast(UiComponent message, Tone tone = Tone.Success) => (_content, _tone) = (message ?? throw new ArgumentNullException(nameof(message)), tone);

    /// <summary>Sets another sign. An empty text means none.</summary>
    public Toast Sign(string sign)
    {
        _sign = sign ?? string.Empty;
        return this;
    }

    /// <summary>Sets the place. Without it <see cref="UI.Toasts"/> decides.</summary>
    public Toast At(Spot spot)
    {
        _spot = spot;
        return this;
    }

    /// <summary>Sets how long the message stays.</summary>
    public Toast Stays(TimeSpan time)
    {
        _stays = time;
        return this;
    }

    /// <summary>The message stays until <see cref="Close"/>, for example as long as there is no connection.</summary>
    public Toast UntilClosed()
    {
        _waits = true;
        return this;
    }

    /// <summary>Applies a preset from <see cref="ToastStyles"/>.</summary>
    public Toast Style(ToastStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Shows the message now. The same as <see cref="UI.Toast(Toast)"/>.</summary>
    public Toast Show()
    {
        UI.Toast(this);
        return this;
    }

    /// <summary>Takes the message away before its time.</summary>
    public void Close() => IsClosed = true;

    internal bool IsClosed { get; private set; }

    internal Spot Spot => _spot ?? UI.Toasts.Spot;

    /// <summary>How long it stays. Null: until it is closed.</summary>
    internal TimeSpan? Time => !_waits && (_stays ?? UI.Toasts.Stays) is var time && time != Timeout.InfiniteTimeSpan ? time : null;

    internal ToastStyle Look => _style ?? UI.Toasts.Style;

    /// <summary>The message can be shown again after it was closed.</summary>
    internal void Open() => IsClosed = false;

    private protected override bool DrawsTitle => true;

    private protected override bool IsAscii => Look.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme) => Build(width, 0, 1, Look.Shape, theme);

    /// <summary>The rows on a screen. All messages in one corner have the same width, at least <paramref name="least"/>.</summary>
    internal List<Row> Rows(int width, int least, double timeLeft, bool low, UiTheme theme)
    {
        // In a very low window a frame would take the rows of the message.
        List<Row> rows = Build(Math.Min(width, MostColumns), least, timeLeft, low ? ToastShape.Pill : Look.Shape, theme);
        return Look.Ascii || theme.Glyphs == ThemeGlyphs.Ascii ? [.. rows.Select(RowKit.ToAscii)] : rows;
    }

    private string SignText => _sign ?? _tone switch
    {
        Tone.Success => "✓",
        Tone.Warning => "!",
        Tone.Error => "✗",
        Tone.Info => "i",
        Tone.Accent => "◆",
        _ => string.Empty,
    };

    /// <summary>The message as normal output, when there is no picture to lie on.</summary>
    internal UiComponent AsLine()
    {
        var line = new StyledLine(string.Empty);
        if (SignText.Length > 0) line.Styled(SignText + " ", _tone);
        string title = TitleText;
        if (_content.AsText is { } text) return line.Append(title.Length > 0 ? new StyledLine(title + ": ") : null).Append(text);
        return title.Length > 0 || SignText.Length > 0 ? new Stack(line.Text(title), _content) : _content;
    }

    private List<Row> Build(int width, int least, double timeLeft, ToastShape shape, UiTheme theme)
    {
        UiStyle color = _tone.Style(theme).Bold(false);
        if (_tone == Tone.Default) color = theme.AccentStyle.Bold(false);
        bool framed = shape == ToastShape.Card && width >= 8;
        int around = framed ? 4 : shape == ToastShape.Line || width < 8 ? 0 : shape == ToastShape.Bar ? 3 : 2;
        int room = Math.Max(1, width - around);
        string sign = SignText;
        int indent = sign.Length == 0 || room < 6 ? 0 : CharacterWidth.Width(sign) + 1;

        var rows = new List<Row>();
        Row title = TitleRow(theme, color.Bold());
        if (title.Count > 0) rows.AddRange(TextLayout.Wrap(title, room - indent));
        rows.AddRange(_content.RowsFor(room - indent));
        if (rows.Count == 0) rows.Add([]);
        if (indent > 0) rows = [.. rows.Select((row, i) => RowKit.Of(i == 0 ? sign + " " : RowKit.Space(indent), color.Bold()).Put(row))];
        int inner = Math.Min(room, Math.Max(RowKit.Widest(rows), least - around));

        switch (shape)
        {
            case ToastShape.Card when framed:
                List<Row> card = RowKit.Frame(rows, inner + 4, Look.Frame, color, theme);
                if (Look.ShowsTime) card[^1] = TimeLine(card[^1], inner + 4, timeLeft, color, theme);
                return card;
            case ToastShape.Bar when around > 0:
                return [.. rows.Select(row => RowKit.Of("▌", color).Put(" ", default).Put(row).Pad(inner + around).On(theme.Surface))];
            case ToastShape.Soft when around > 0:
                UiStyle edge = theme.Surface;
                return
                [
                    RowKit.Of(RowKit.Repeat('▄', inner + 2), edge),
                    .. rows.Select(row => RowKit.Of(" ", default).Put(row).Pad(inner + 2).On(theme.Surface)),
                    RowKit.Of(RowKit.Repeat('▀', inner + 2), edge),
                ];
            case ToastShape.Pill when around > 0:
                UiStyle fill = RowKit.Filled(color.Foreground);
                return [.. rows.Select(row => RowKit.Of("▐", color).Put([.. row.Pad(inner).Select(s => new TextSegment(s.Text, s.Style.IsBold ? fill.Bold() : fill))]).Put("▌", color))];
            default:
                return rows;
        }
    }

    /// <summary>The lower line of the frame. Its thick part is the time that is left.</summary>
    private static Row TimeLine(Row line, int width, double left, UiStyle color, UiTheme theme)
    {
        int thick = (int)Math.Round((width - 2) * Math.Clamp(left, 0, 1));
        return line.Take(0, 1).OnStyle(theme.BorderStyle).Put(RowKit.Repeat('━', thick), color)
            .Put(RowKit.Repeat('─', width - 2 - thick), theme.BorderStyle).Put(line.Take(width - 1, width).OnStyle(theme.BorderStyle));
    }
}
