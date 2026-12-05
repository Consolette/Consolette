using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Progress;

/// <summary>
/// A status indicator showing semantic state (success, warning, error, info).
/// </summary>
public sealed class StatusIndicator : IUiComponent
{
    private string _message = string.Empty;
    private StatusLevel _level = StatusLevel.Info;
    private string? _symbol;
    private UiStyle _messageStyle = UiStyle.Plain;
    private StatusStyle _style = StatusStyles.Default;

    /// <summary>Applies a <see cref="StatusStyle"/> preset (glyph set and emphasis).</summary>
    public StatusIndicator WithStyle(StatusStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>The active style.</summary>
    public StatusStyle Style => _style;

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

    /// <summary>Measures the size the component wants at the given maximum width.</summary>
    public (int Width, int Height) Measure(int availableWidth)
    {
        var buffer = ScreenBuffer.Create(Math.Max(1, availableWidth), 1);
        Render(buffer, 0, 0, buffer.Width);
        int width = 0;
        int height = 0;
        for (int row = 0; row < buffer.Height; row++)
        {
            bool any = false;
            for (int col = 0; col < buffer.Width; col++)
            {
                if (buffer.ReadCell(col, row).Rune != new System.Text.Rune(' '))
                {
                    width = Math.Max(width, col + 1);
                    any = true;
                }
            }
            if (any) height = row + 1;
        }
        return (Math.Min(width, availableWidth), Math.Max(1, height));
    }

    /// <summary>Renders the component into the buffer at (x, y), using at most (width, height).</summary>
    public int RenderComponent(ScreenBuffer buffer, int x, int y, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        return Region.Draw(buffer, x, y, width, height, part =>
        {
            Render(part, 0, 0, part.Width);
            return 1;
        });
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
            StatusLevel.Success => _style.Success,
            StatusLevel.Warning => _style.Warning,
            StatusLevel.Error => _style.Error,
            StatusLevel.Info => _style.Info,
            _ => "●",
        };
    }

    private UiStyle GetLevelStyle()
    {
        UiStyle style = Level switch
        {
            StatusLevel.Success => UiStyle.Plain.WithForeground(ThemeManager.Current.Success),
            StatusLevel.Warning => UiStyle.Plain.WithForeground(ThemeManager.Current.Warning),
            StatusLevel.Error => UiStyle.Plain.WithForeground(ThemeManager.Current.Error),
            StatusLevel.Info => UiStyle.Plain.WithForeground(ThemeManager.Current.Accent),
            _ => UiStyle.Plain,
        };
        return _style.Bold ? style.WithBold() : style;
    }
}

public enum StatusLevel
{
    Info,
    Success,
    Warning,
    Error
}