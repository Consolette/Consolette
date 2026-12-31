using Consolette.Rendering;

namespace Consolette;

/// <summary>What a <see cref="StatusIndicator"/> says about its message.</summary>
public enum StatusLevel
{
    /// <summary>A hint.</summary>
    Info,

    /// <summary>It went well.</summary>
    Success,

    /// <summary>It needs attention.</summary>
    Warning,

    /// <summary>It went wrong.</summary>
    Error,
}

/// <summary>
/// A sign and a message: <c>new StatusIndicator().Success("Deployed").Print()</c>. Long messages wrap under
/// themselves, not under the sign.
/// </summary>
public sealed class StatusIndicator : UiBlock<StatusIndicator>
{
    private StyledLine _message;
    private StatusStyle _style { get => UI.Plain ? PlainLooks.Status : field; set; } = StatusStyles.Dots;
    private UiStyle? _messageStyle;
    private string? _symbol;

    /// <summary>A message with its level.</summary>
    public StatusIndicator(StyledLine? message = null, StatusLevel level = StatusLevel.Info)
    {
        _message = message ?? string.Empty;
        Level = level;
    }

    /// <summary>The current level.</summary>
    public StatusLevel Level { get; private set; }

    /// <summary>The current message without colors.</summary>
    public string Message => _message.PlainText;

    /// <summary>Says that it went well.</summary>
    public StatusIndicator Success(StyledLine message) => Show(message, StatusLevel.Success);

    /// <summary>Says that it needs attention.</summary>
    public StatusIndicator Warning(StyledLine message) => Show(message, StatusLevel.Warning);

    /// <summary>Says that it went wrong.</summary>
    public StatusIndicator Error(StyledLine message) => Show(message, StatusLevel.Error);

    /// <summary>Gives a hint.</summary>
    public StatusIndicator Info(StyledLine message) => Show(message, StatusLevel.Info);

    /// <summary>Changes message and level.</summary>
    public StatusIndicator Show(StyledLine message, StatusLevel level)
    {
        _message = message;
        Level = level;
        return Redrawn();
    }

    /// <summary>Applies a look from <see cref="StatusStyles"/>.</summary>
    public StatusIndicator Style(StatusStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return Redrawn();
    }

    /// <summary>Sets the sign. It wins over the look.</summary>
    public StatusIndicator Symbol(string symbol)
    {
        _symbol = symbol;
        return Redrawn();
    }

    /// <summary>Sets color and effects of the message.</summary>
    public StatusIndicator MessageStyle(UiStyle style)
    {
        _messageStyle = style;
        return Redrawn();
    }

    internal override void WriteData(DataWriter data) => data.Text(Message);

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        UiColor color = Level switch
        {
            StatusLevel.Success => theme.Success,
            StatusLevel.Warning => theme.Warning,
            StatusLevel.Error => theme.Error,
            _ => theme.Info,
        };
        string sign = _symbol ?? Level switch
        {
            StatusLevel.Success => _style.Success,
            StatusLevel.Warning => _style.Warning,
            StatusLevel.Error => _style.Error,
            _ => _style.Info,
        };
        UiStyle signStyle = _style.Filled ? RowKit.Filled(color).Bold() : _style.Bold ? UiStyle.Plain.Color(color).Bold() : color;
        UiStyle text = _messageStyle ?? (_style.ColorMessage ? color : theme.TextStyle);
        if (_style.Bold && _messageStyle is null) text = text.Bold();

        int indent = CharacterWidth.Width(sign) + 1;
        if (_message.PlainText.Length == 0) return [RowKit.Of(sign, signStyle)];
        if (width < indent + 4) return TextLayout.Wrap(RowKit.Of(sign, signStyle).Put(" ", default).Put(_message.Row(theme, text)), width);
        List<Row> rows = _message.Layout(width - indent, text);
        for (int i = 0; i < rows.Count; i++) rows[i] = (i == 0 || _style.Bar ? RowKit.Of(sign, signStyle) : []).Pad(indent).Put(rows[i]);
        return rows;
    }

    /// <summary>Draws the message into the buffer at (x, y) and returns the rows used.</summary>
    public int Render(ScreenBuffer buffer, int x, int y, int width) => RenderComponent(buffer, x, y, width, buffer.Height - y);
}
