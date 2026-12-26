using Consolette.Rendering;

namespace Consolette;

/// <summary>Shows that something happens when nobody knows how long it takes: <c>new Spinner("Loading")</c>.</summary>
public sealed partial class Spinner : UiBlock<Spinner>
{
    private readonly string[]? _ownFrames;
    private SpinnerStyle _style = SpinnerStyles.Dots;
    private UiStyle? _glyphStyle, _labelStyle;
    private StyledLine _label;
    private int _currentFrame;
    private Timer? _timer;

    /// <summary>A spinner with a text behind it.</summary>
    public Spinner(StyledLine? label = null) => _label = label ?? string.Empty;

    /// <summary>A spinner with pictures of your own.</summary>
    public Spinner(string[] frames) : this(string.Empty) => _ownFrames = new SpinnerStyle { Frames = frames }.Frames;

    // A look without pictures shows only the text.
    private string[] Frames => _ownFrames ?? (_style.Frames is { Length: > 0 } frames ? frames : [string.Empty]);

    /// <summary>The picture that is shown now.</summary>
    public string CurrentFrame => Frames[_currentFrame % Frames.Length];

    /// <summary>The number of pictures.</summary>
    public int FrameCount => Frames.Length;

    /// <summary>True between <see cref="Start"/> and <see cref="Stop"/>.</summary>
    public bool IsRunning => _timer is not null;

    /// <summary>Sets the text behind the spinner.</summary>
    public Spinner Label(StyledLine label)
    {
        _label = label;
        return this;
    }

    /// <summary>Applies a look from <see cref="SpinnerStyles"/>.</summary>
    public Spinner Style(SpinnerStyle style)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        _currentFrame = 0;
        return this;
    }

    /// <summary>Sets color and effects of the moving part.</summary>
    public Spinner GlyphStyle(UiStyle style)
    {
        _glyphStyle = style;
        return this;
    }

    /// <summary>Sets color and effects of the text.</summary>
    public Spinner LabelStyle(UiStyle style)
    {
        _labelStyle = style;
        return this;
    }

    /// <summary>Goes to a picture, 0 is the first one.</summary>
    public Spinner ShowFrame(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        _currentFrame = index % Frames.Length;
        return this;
    }

    /// <summary>Moves to the next picture again and again until <see cref="Stop"/>.</summary>
    public void Start(int intervalMs = 0)
    {
        if (intervalMs <= 0) intervalMs = _style.Interval;
        _timer ??= new Timer(_ => _currentFrame = (_currentFrame + 1) % Frames.Length, null, intervalMs, intervalMs);
    }

    /// <summary>Stops the movement.</summary>
    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        UiStyle glyph = _glyphStyle ?? (_style.Tone == Tone.Default ? theme.TextStyle : _style.Tone.Style(theme).Bold(false));
        UiStyle label = _labelStyle ?? (_style.MutedLabel ? theme.MutedStyle : theme.TextStyle);

        // In a live picture it moves by itself, without Start.
        if (LiveStage.Moment is { } time && _timer is null) _currentFrame = SpinnerStyle.FrameAt(time, _style.Interval, Frames.Length);
        // All pictures get the same width, so the text never moves.
        int room = Frames.Max(CharacterWidth.Width);
        Row row = _style.Gradient && _glyphStyle is null ? RowKit.Paint(CurrentFrame, theme.Gradient, default, 0, room) : RowKit.Of(CurrentFrame, glyph);
        return [_label.PlainText.Length == 0 ? row : row.Pad(room > 0 ? room + 1 : 0).Put(_label.Row(theme, label))];
    }

    /// <summary>Draws the current picture and the text into the buffer.</summary>
    public void Render(ScreenBuffer buffer, int x, int y, int width) => RenderComponent(buffer, x, y, width, 1);
}
