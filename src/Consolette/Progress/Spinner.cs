using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Progress;

/// <summary>
/// A spinner animation showing activity.
/// </summary>
public sealed class Spinner
{
    private readonly string[] _frames;
    private int _currentFrame;
    private string _label = string.Empty;
    private UiStyle _spinnerStyle = UiStyle.Plain.WithForeground(ThemeManager.Current.Accent);
    private UiStyle _labelStyle = UiStyle.Plain;
    private Timer? _timer;
    private bool _running;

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

    public void Render(ScreenBuffer buffer, int x, int y, int width)
    {
        string frame = _frames[_currentFrame];
        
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