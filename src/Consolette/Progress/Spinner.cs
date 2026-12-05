using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Progress;

/// <summary>Shows that something happens when nobody knows how long it takes.</summary>
public sealed class Spinner : UiBlock<Spinner>
{
    private readonly string[]? _ownFrames;
    private SpinnerStyle _style = SpinnerStyles.Default;
    private UiStyle? _spinnerStyle;
    private UiStyle? _labelStyle;
    private string _label = string.Empty;
    private int _currentFrame;
    private Timer? _timer;

    public Spinner(string[]? frames = null) => _ownFrames = frames is { Length: > 0 } ? frames : null;

    private string[] Frames => _ownFrames ?? _style.Frames ?? SpinnerStyles.DefaultFrames;

    /// <summary>The frame that is shown now.</summary>
    public string CurrentFrame => Frames[_currentFrame % Frames.Length];

    /// <summary>Number of frames this spinner goes through.</summary>
    public int CurrentFrameCount => Frames.Length;

    public string Label { get => _label; set => _label = value ?? string.Empty; }

    public bool IsRunning => _timer is not null;

    /// <summary>Applies a preset from <see cref="SpinnerStyles"/>. Frames and colors set by hand still win.</summary>
    public Spinner Style(SpinnerStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        _currentFrame = 0;
        return this;
    }

    /// <summary>Applies a preset from <see cref="SpinnerStyles"/>.</summary>
    public Spinner WithStyle(SpinnerStyle style) => Style(style);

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

    public Spinner WithLabel(string label)
    {
        Label = label;
        return this;
    }

    /// <summary>Goes to a frame without waiting, 0 is the first one.</summary>
    public Spinner ShowFrame(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        _currentFrame = index % Frames.Length;
        return this;
    }

    /// <summary>Moves to the next frame again and again until <see cref="Stop"/>.</summary>
    public void Start(int intervalMs = 100) =>
        _timer ??= new Timer(_ => _currentFrame = (_currentFrame + 1) % Frames.Length, null, intervalMs, intervalMs);

    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        UiStyle glyph = _spinnerStyle ?? (_style.Color is { } color ? UiStyle.Plain.WithForeground(color)
            : _style.Accent ? theme.AccentStyle.WithBold(false) : theme.TextStyle);
        if (_style.Bold) glyph = glyph.WithBold();
        UiStyle label = _labelStyle ?? (_style.MutedLabel ? theme.MutedStyle : theme.TextStyle);

        // All frames get the same width, so the label never moves.
        Row row = Rows.Of(CurrentFrame, glyph);
        return [_label.Length == 0 ? row : row.Pad(Frames.Max(f => CharacterWidth.Width(f)) + 1).Put(_label, label)];
    }

    /// <summary>Draws the current frame and the label into the buffer.</summary>
    public void Render(ScreenBuffer buffer, int x, int y, int width) => RenderComponent(buffer, x, y, width, 1);
}
