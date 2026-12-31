using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Shows that something happens when nobody knows how long it takes: <c>new Spinner("Loading")</c>. With your own icons:
/// <c>new Spinner("Loading").Style("◐", "◓", "◑", "◒")</c>.
/// </summary>
public sealed partial class Spinner : UiBlock<Spinner>
{
    private string[]? _ownFrames; // a look that comes later does not change them
    private SpinnerStyle _style = SpinnerStyles.Dots;
    private UiStyle? _glyphStyle, _labelStyle;
    private StyledLine _label;
    private int _currentFrame;
    private Timer? _timer;
    private bool _stands; // after Stop

    /// <summary>A spinner with a text behind it.</summary>
    public Spinner(StyledLine? label = null) => _label = label ?? string.Empty;

    /// <summary>A spinner with pictures of your own. A look that is set later changes only its color.</summary>
    public Spinner(string[] frames) : this(string.Empty)
    {
        _style = SpinnerStyle.From(frames);
        _ownFrames = _style.Frames;
    }

    private string[] Frames => _style.Frames;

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
        return Redrawn();
    }

    /// <summary>Applies a look from <see cref="SpinnerStyles"/>.</summary>
    public Spinner Style(SpinnerStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        _style = _ownFrames is null ? style : style with { Frames = _ownFrames };
        _currentFrame = 0;
        return Redrawn();
    }

    /// <summary>
    /// Shows your own icons one after the other: <c>.Style("◐", "◓", "◑", "◒")</c>. They can be signs, emoji or words. For another speed or
    /// color there is <see cref="SpinnerStyle.From"/>.
    /// </summary>
    public Spinner Style(params string[] icons)
    {
        _ownFrames = null;
        return Style(SpinnerStyle.From(icons));
    }

    /// <summary>Sets color and effects of the moving part.</summary>
    public Spinner GlyphStyle(UiStyle style)
    {
        _glyphStyle = style;
        return Redrawn();
    }

    /// <summary>Sets color and effects of the text.</summary>
    public Spinner LabelStyle(UiStyle style)
    {
        _labelStyle = style;
        return Redrawn();
    }

    /// <summary>Goes to a picture, 0 is the first one.</summary>
    public Spinner ShowFrame(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        _currentFrame = index % Frames.Length;
        return Redrawn();
    }

    /// <summary>
    /// Moves to the next picture again and again until <see cref="Stop"/>. In a live picture and in a window a spinner does it by itself, this is for
    /// another speed.
    /// </summary>
    public void Start(int intervalMs = 0)
    {
        if (intervalMs <= 0) intervalMs = _style.Interval;
        _stands = false;
        _timer ??= new Timer(_ => ShowFrame(_currentFrame + 1), null, intervalMs, intervalMs);
    }

    /// <summary>Stops the movement. The picture that is shown now stays.</summary>
    public void Stop()
    {
        _timer?.Dispose();
        _timer = null;
        _stands = true;
    }

    private protected override bool IsAscii => _style.Ascii;

    private protected override List<Row> Layout(int width, UiTheme theme)
    {
        UiStyle glyph = _glyphStyle ?? (_style.Tone == Tone.Default ? theme.TextStyle : _style.Tone.Style(theme).Bold(false));
        UiStyle label = _labelStyle ?? (_style.MutedLabel ? theme.MutedStyle : theme.TextStyle);

        // In ASCII most pictures would become the same sign, and nothing would move.
        SpinnerStyle look = _style.IsLostIn(theme) ? SpinnerStyles.Line : _style;
        // In a live picture and in a window it moves by itself, without Start.
        if (_timer is null && !_stands && Motion.Time(look.Interval) is { } time) _currentFrame = SpinnerStyle.FrameAt(time, look.Interval, look.Frames.Length);
        string frame = look.Frames[_currentFrame % look.Frames.Length];
        // All pictures get the same width, so the text never moves.
        int room = look.Room;
        Row row = _style.Gradient && _glyphStyle is null ? RowKit.Paint(frame, theme.Gradient, default, 0, room) : RowKit.Of(frame, glyph);
        return [_label.PlainText.Length == 0 ? row : row.Pad(room > 0 ? room + 1 : 0).Put(_label.Row(theme, label))];
    }

    /// <summary>Draws the current picture and the text into the buffer.</summary>
    public void Render(ScreenBuffer buffer, int x, int y, int width) => RenderComponent(buffer, x, y, width, 1);
}
