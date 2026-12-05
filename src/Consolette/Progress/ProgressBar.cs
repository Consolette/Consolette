using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Progress;

/// <summary>
/// A progress bar showing completion of a task.
/// </summary>
public sealed class ProgressBar : IUiComponent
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
    /// <summary>Alignment of the bar within its render area.</summary>
    public TextAlignment Alignment { get; private set; } = TextAlignment.Left;

    /// <summary>Aligns the bar within its render area .</summary>
    public ProgressBar Align(TextAlignment alignment)
    {
        Alignment = alignment;
        return this;
    }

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
        ApplyStyle();
        int currentY = y;
        double percent = Math.Clamp(Progress / Max, 0, 1);

        // label width and percentage space are subtracted from the
        // available width BEFORE clamping, so the row never overflows and the
        // percentage is visible next to labeled bars.
        int labelWidth = string.IsNullOrEmpty(Label) ? 0 : CharacterWidth.Width(Label) + 1;
        int percentWidth = ShowPercentage ? 6 : 0; // " 100%"
        int barWidth = width - labelWidth - percentWidth;
        barWidth = Math.Max(4, barWidth);

        int textX = Alignment switch
        {
            TextAlignment.Right => x + Math.Max(0, width - (labelWidth + barWidth + percentWidth)),
            TextAlignment.Center => x + Math.Max(0, (width - (labelWidth + barWidth + percentWidth)) / 2),
            _ => x,
        };

        if (labelWidth > 0)
        {
            buffer.WriteText(textX, currentY, Label, _labelStyle);
            textX += labelWidth;
        }

        int filledWidth = (int)(barWidth * percent);
        int emptyWidth = barWidth - filledWidth;

        if (filledWidth > 0)
        {
            buffer.WriteText(textX, currentY, new string(FillChar, filledWidth), _fillStyle);
        }

        if (emptyWidth > 0)
        {
            buffer.WriteText(textX + filledWidth, currentY, new string(EmptyChar, emptyWidth), _emptyStyle);
        }

        if (ShowPercentage)
        {
            string percentText = $" {(percent * 100):F0}%";
            buffer.WriteText(textX + barWidth, currentY, percentText, _labelStyle);
        }
    }
}