using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Progress;

/// <summary>
/// A spinner animation showing activity.
/// </summary>
public sealed class Spinner : IUiComponent
{
    private string[] _frames;
    private int _currentFrame;
    private string _label = string.Empty;
    private UiStyle _spinnerStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Accent);
    private UiStyle _labelStyle = UiStyle.Plain;
    private Timer? _timer;
    private bool _running;
    private SpinnerStyle? _style;

    /// <summary>Applies a <see cref="SpinnerStyle"/> preset (frame set and colors).</summary>
    public Spinner Style(SpinnerStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        if (style.Frames is not null)
        {
            _currentFrame = 0;
            ApplyStyle();
        }

        return this;
    }

    /// <summary>Fluent builder entry point: returns this so calls can be chained.</summary>
    public Spinner Align(TextAlignment alignment) => this;

    /// <summary>Prints a single spinner frame followed by the label (plain-text safe).</summary>
    public void Print()
    {
        RenderToConsole();
        Console.Out.WriteLine();
    }

    /// <summary>The frame that would render next, for tests.</summary>
    public string CurrentFrame => _frames[_currentFrame % _frames.Length];

    /// <summary>Number of animation frames this spinner cycles through.</summary>
    public int CurrentFrameCount => _frames.Length;

    /// <summary>
    /// Advances the animation to the given frame index without timing (used for
    /// recordings and deterministic tests). <c>0</c> is the first frame.
    /// </summary>
    public Spinner ShowFrame(int index)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(index, 0);
        _currentFrame = index % _frames.Length;
        return this;
    }

    private SpinnerStyle ResolvedStyle => _style ?? SpinnerStyle.Default;

    private void ApplyStyle()
    {
        if (_style is null)
        {
            return;
        }

        SpinnerStyle style = _style;
        if (style.Frames is not null)
        {
            // Swap in the preset frame set (same slot, so Start/Stop keep working).
            Array.Copy(style.Frames, _frames, Math.Min(style.Frames.Length, _frames.Length));
        }

        if (style.Bold)
        {
            _spinnerStyle = _spinnerStyle.WithBold();
        }

        if (style.Accent)
        {
            _spinnerStyle = _spinnerStyle.WithForeground(ThemeManager.Current.Accent);
        }

        if (style.Color is UiColor color)
        {
            _spinnerStyle = _spinnerStyle.WithForeground(color);
        }

        if (style.MutedLabel)
        {
            _labelStyle = ThemeManager.Current.MutedStyle;
        }
    }

    public string Label { get => _label; set => _label = value ?? string.Empty; }
    public bool IsRunning => _running;

    public Spinner(string[]? frames = null)
    {
        _frames = frames ?? new[] { "⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏" };
    }

    public Spinner WithLabel(string label)
    {
        Label = label;
        return this;
    }

    public Spinner WithStyle(UiStyle style)
    {
        _spinnerStyle = style;
        return this;
    }

    /// <summary>Applies a <see cref="SpinnerStyle"/> preset (frame set, bold, accent, label color).</summary>
    public Spinner WithStyle(SpinnerStyle style) => Style(style);

    public Spinner WithLabelStyle(UiStyle style)
    {
        _labelStyle = style;
        return this;
    }

    public void Start(int intervalMs = 100)
    {
        if (_running)
        {
            return;
        }

        _running = true;
        _timer = new Timer(_ =>
        {
            _currentFrame = (_currentFrame + 1) % _frames.Length;
        }, null, intervalMs, intervalMs);
    }

    private void RenderToConsole()
    {
        (int width, _) = Consolette.Rendering.TerminalDetection.GetSize();
        var buffer = Rendering.ScreenBuffer.Create(Math.Max(1, width), 1);
        Render(buffer, 0, 0, buffer.Width);
        UI.PrintBuffer(buffer);
    }

    public void Stop()
    {
        if (!_running)
        {
            return;
        }

        _running = false;
        _timer?.Dispose();
        _timer = null;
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
        string frame = _frames[_currentFrame % _frames.Length];
        
        if (!string.IsNullOrEmpty(Label))
        {
            string fullText = frame + " " + Label;
            
            int availableWidth = Math.Max(0, width);
            if (fullText.Length > availableWidth)
            {
                fullText = fullText.Substring(0, availableWidth);
            }

            buffer.WriteText(x, y, frame, _spinnerStyle);
            buffer.WriteText(x + 2, y, Label, _labelStyle);
        }
        else
        {
            buffer.WriteText(x, y, frame, _spinnerStyle);
        }
    }
}