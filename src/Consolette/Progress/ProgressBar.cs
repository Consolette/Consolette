using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Progress;

/// <summary>
/// A progress bar showing completion of a task.
/// </summary>
public sealed class ProgressBar
{
    private string _label = string.Empty;
    private double _progress;
    private double _max = 100;
    private char _fillChar = '█';
    private char _emptyChar = '░';
    private UiStyle _fillStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Accent);
    private UiStyle _emptyStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Muted);
    private UiStyle _labelStyle = UiStyle.Plain;
    private bool _showPercentage = true;
    private ProgressBarStyle? _style;

    /// <summary>Applies a <see cref="ProgressBarStyle"/> preset. Later With* calls still win.</summary>
    public ProgressBar Style(ProgressBarStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        return this;
    }

    /// <summary>Fluent builder entry point: returns this so calls can be chained.</summary>
    public ProgressBar Align(TextAlignment alignment) => this;

    /// <summary>Renders the bar at the current cursor position (plain-text safe).</summary>
    public void Print() => UI.Print(this);

    /// <summary>Applies the active preset if one was set via <see cref="Style"/>.</summary>
    private ProgressBarStyle ResolvedStyle => _style ?? ProgressBarStyle.Default;

    /// <summary>Applies the current preset to the mutable fields (call at render start).</summary>
    private void ApplyStyle()
    {
        if (_style is null)
        {
            return;
        }

        ProgressBarStyle style = _style;
        if (style.ShowPercentage)
        {
            ShowPercentage = true;
        }

        if (style.FillChar is char fillGlyph)
        {
            FillChar = fillGlyph;
        }

        if (style.EmptyChar is char emptyGlyph)
        {
            EmptyChar = emptyGlyph;
        }

        if (style.Bold)
        {
            _fillStyle = _fillStyle.WithBold();
        }

        if (style.Dim)
        {
            _fillStyle = _fillStyle.WithDim();
        }

        UiColor? fillColor = style.FillColor;
        if (fillColor is null)
        {
            fillColor = style.Tone switch
            {
                Tone.Success => ThemeManager.Current.Success,
                Tone.Warning => ThemeManager.Current.Warning,
                Tone.Error => ThemeManager.Current.Error,
                Tone.Muted => ThemeManager.Current.Muted,
                _ => ThemeManager.Current.Accent,
            };
        }

        _fillStyle = _fillStyle.WithForeground(fillColor.Value);

        UiColor? emptyColor = style.EmptyColor;
        if (emptyColor is not null)
        {
            _emptyStyle = _emptyStyle.WithForeground(emptyColor.Value);
        }
    }

    public double Progress { get => _progress; set => _progress = Math.Clamp(value, 0, Max); }
    public double Max { get => _max; set => _max = Math.Max(1, value); }
    public string Label { get => _label; set => _label = value ?? string.Empty; }
    public char FillChar { get => _fillChar; set => _fillChar = value; }
    public char EmptyChar { get => _emptyChar; set => _emptyChar = value; }
    public bool ShowPercentage { get => _showPercentage; set => _showPercentage = value; }

    public ProgressBar WithLabel(string label)
    {
        Label = label;
        return this;
    }

    public ProgressBar WithMax(double max)
    {
        Max = max;
        return this;
    }

    public ProgressBar WithFillChar(char fillChar)
    {
        FillChar = fillChar;
        return this;
    }

    public ProgressBar WithEmptyChar(char emptyChar)
    {
        EmptyChar = emptyChar;
        return this;
    }

    public ProgressBar WithFillStyle(UiStyle style)
    {
        _fillStyle = style;
        return this;
    }

    public ProgressBar WithEmptyStyle(UiStyle style)
    {
        _emptyStyle = style;
        return this;
    }

    public ProgressBar WithLabelStyle(UiStyle style)
    {
        _labelStyle = style;
        return this;
    }

    public ProgressBar WithShowPercentage(bool showPercentage)
    {
        ShowPercentage = showPercentage;
        return this;
    }

    public void Advance(double amount = 1)
    {
        Progress += amount;
    }

    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        ApplyStyle();
        int currentY = y;
        double percent = Progress / Max;
        int barWidth = width;
        
        if (ShowPercentage)
        {
            barWidth -= 6; // Leave space for " 100%"
        }

        barWidth = Math.Max(10, barWidth); // Minimum bar width

        int filledWidth = (int)(barWidth * percent);
        int emptyWidth = barWidth - filledWidth;

        // Draw label, bar, and percentage on the same line
        int textX = x;
        if (!string.IsNullOrEmpty(Label))
        {
            int labelWidth = CharacterWidth.Width(Label);
            buffer.WriteText(textX, currentY, Label, _labelStyle);
            textX += labelWidth + 1;
        }

        string filled = new string(FillChar, filledWidth);
        string empty = new string(EmptyChar, emptyWidth);
        
        buffer.WriteText(textX, currentY, filled, _fillStyle);
        textX += filledWidth;
        
        buffer.WriteText(textX, currentY, empty, _emptyStyle);
        
        if (ShowPercentage)
        {
            string percentText = $" {(percent * 100):F0}%";
            buffer.WriteText(textX + emptyWidth, currentY, percentText, _labelStyle);
        }
    }
}