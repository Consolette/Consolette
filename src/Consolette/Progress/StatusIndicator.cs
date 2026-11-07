using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Progress;

/// <summary>
/// A status indicator showing semantic state (success, warning, error, info).
/// </summary>
public sealed class StatusIndicator
{
    private string _message = string.Empty;
    private StatusLevel _level = StatusLevel.Info;
    private string? _symbol;
    private UiStyle _messageStyle = UiStyle.Plain;

    public string Message { get => _message; set => _message = value ?? string.Empty; }
    public StatusLevel Level { get => _level; set => _level = value; }
    public string? Symbol { get => _symbol; set => _symbol = value; }

    public StatusIndicator WithMessage(string message)
    {
        Message = message;
        return this;
    }

    public StatusIndicator WithLevel(StatusLevel level)
    {
        Level = level;
        return this;
    }

    public StatusIndicator WithSymbol(string? symbol)
    {
        Symbol = symbol;
        return this;
    }

    public StatusIndicator WithMessageStyle(UiStyle style)
    {
        _messageStyle = style;
        return this;
    }

    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        string symbol = Symbol ?? GetDefaultSymbol();
        UiStyle symbolStyle = GetLevelStyle();
        
        buffer.WriteText(x, y, symbol, symbolStyle);
        
        if (!string.IsNullOrEmpty(Message))
        {
            int symbolWidth = Text.CharacterWidth.Width(symbol);
            int availableWidth = Math.Max(0, width - symbolWidth - 1);
            
            string displayMessage = Message;
            if (displayMessage.Length > availableWidth)
            {
                displayMessage = displayMessage.Substring(0, availableWidth);
            }

            buffer.WriteText(x + symbolWidth + 1, y, displayMessage, _messageStyle);
        }
    }

    private string GetDefaultSymbol()
    {
        return Level switch
        {
            StatusLevel.Success => "●",
            StatusLevel.Warning => "●",
            StatusLevel.Error => "●",
            StatusLevel.Info => "●",
            _ => "●"
        };
    }

    private UiStyle GetLevelStyle()
    {
        return Level switch
        {
            StatusLevel.Success => UiStyle.Plain.WithForeground(ThemeManager.Current.Success),
            StatusLevel.Warning => UiStyle.Plain.WithForeground(ThemeManager.Current.Warning),
            StatusLevel.Error => UiStyle.Plain.WithForeground(ThemeManager.Current.Error),
            StatusLevel.Info => UiStyle.Plain.WithForeground(ThemeManager.Current.Accent),
            _ => UiStyle.Plain
        };
    }
}

public enum StatusLevel
{
    Info,
    Success,
    Warning,
    Error
}