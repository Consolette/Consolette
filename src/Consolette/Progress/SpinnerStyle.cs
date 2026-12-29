namespace Consolette;

/// <summary>The look of a <see cref="Spinner"/>.</summary>
public sealed partial record SpinnerStyle
{
    /// <summary>The pictures that follow each other: signs, emoji or words. They may have different widths.</summary>
    public string[] Frames
    {
        get;
        init => field = SignCheck.Frames(value);
    } = ["⠋", "⠙", "⠹", "⠸", "⠼", "⠴", "⠦", "⠧", "⠇", "⠏"];

    /// <summary>How long every picture stays, in milliseconds.</summary>
    public int Interval { get; init; } = 80;

    /// <summary>The color of the moving part. Default means the text color.</summary>
    public Tone Tone { get; init; } = Tone.Accent;

    /// <summary>The moving part has the gradient of the theme.</summary>
    public bool Gradient { get; init; }

    /// <summary>A quiet text.</summary>
    public bool MutedLabel { get; init; }

    /// <summary>Only ASCII characters.</summary>
    public bool Ascii { get; init; }

    /// <summary>The number of the picture after this time. An interval of zero never stops the program.</summary>
    internal static int FrameAt(TimeSpan time, int interval, int frames) =>
        (int)((long)time.TotalMilliseconds / Math.Max(20, interval) % frames);

    /// <summary>The columns of the widest picture.</summary>
    internal int Room => Frames.Max(CharacterWidth.Width);

    /// <summary>The picture after this time, always as wide as the widest one, so that the text beside it never moves.</summary>
    internal Row Row(TimeSpan time, UiTheme theme, UiStyle? style = null)
    {
        // In ASCII most pictures would become the same sign, and nothing would move.
        if (IsLostIn(theme)) return (SpinnerStyles.Line with { Tone = Tone }).Row(time, theme, style);
        string frame = Frames[FrameAt(time, Interval, Frames.Length)];
        int room = Room;
        Row row = Gradient && style is null
            ? RowKit.Paint(frame, theme.Gradient, default, 0, room)
            : RowKit.Of(frame, style ?? (Tone == Tone.Default ? theme.TextStyle : Tone.Style(theme).Bold(false)));
        return row.Pad(room);
    }
}

/// <summary>Built-in looks for a <see cref="Spinner"/>.</summary>
public static class SpinnerStyles
{
    /// <summary>The default: a few dots go around.</summary>
    public static SpinnerStyle Dots { get; } = new();

    /// <summary>A gap goes around in a block of dots.</summary>
    public static SpinnerStyle Gap { get; } = new() { Frames = ["⣾", "⣽", "⣻", "⢿", "⡿", "⣟", "⣯", "⣷"] };

    /// <summary>A ring of dots, two characters wide.</summary>
    public static SpinnerStyle Ring { get; } = new() { Frames = ["⢎ ", "⠎⠁", "⠊⠑", "⠈⠱", " ⡱", "⢀⡰", "⢄⡠", "⢆⡀"] };

    /// <summary>A wave runs through a row of bars.</summary>
    public static SpinnerStyle Wave { get; } = new()
    {
        Frames = [.. Enumerable.Range(0, 12).Select(f => string.Concat(Enumerable.Range(0, 6)
            .Select(i => "▁▂▃▄▅▆▇█"[(int)Math.Round((Math.Sin((f - i) * Math.PI / 6) + 1) * 3.5)])))],
        Gradient = true,
    };

    /// <summary>A light goes from left to right and back.</summary>
    public static SpinnerStyle Scanner { get; } = new()
    {
        Frames = [.. new[] { 0, 1, 2, 3, 4, 5, 4, 3, 2, 1 }.Select(at => string.Concat(Enumerable.Range(0, 6)
            .Select(i => Math.Abs(i - at) switch { 0 => '█', 1 => '▓', 2 => '▒', _ => '░' })))],
    };

    /// <summary>A small bar that fills again and again.</summary>
    public static SpinnerStyle Bar { get; } = new()
    {
        Frames = [.. Enumerable.Range(0, 9).Select(n => new string('▰', n % 9 > 4 ? 8 - n : n) + new string('▱', 4 - (n > 4 ? 8 - n : n)))],
        Interval = 120,
        Gradient = true,
    };

    /// <summary>Three dots, one after another.</summary>
    public static SpinnerStyle Typing { get; } = new() { Frames = ["∙∙∙", "●∙∙", "∙●∙", "∙∙●"], Interval = 160 };

    /// <summary>A row of arrows with a light in it.</summary>
    public static SpinnerStyle Arrows { get; } = new() { Frames = ["▹▹▹▹▹", "▸▹▹▹▹", "▹▸▹▹▹", "▹▹▸▹▹", "▹▹▹▸▹", "▹▹▹▹▸"], Interval = 110 };

    /// <summary>A ball jumps between two walls.</summary>
    public static SpinnerStyle Ball { get; } = new()
    {
        Frames = ["(●     )", "( ●    )", "(  ●   )", "(   ●  )", "(    ● )", "(     ●)", "(    ● )", "(   ●  )", "(  ●   )", "( ●    )"],
    };

    /// <summary>A point that grows and shrinks.</summary>
    public static SpinnerStyle Pulse { get; } = new() { Frames = ["·", "•", "●", "•"], Interval = 140 };

    /// <summary>A star that opens and closes.</summary>
    public static SpinnerStyle Star { get; } = new() { Frames = ["✶", "✸", "✹", "✺", "✹", "✷"], Interval = 100, Tone = Tone.Warning };

    /// <summary>A half circle turns.</summary>
    public static SpinnerStyle Circle { get; } = new() { Frames = ["◐", "◓", "◑", "◒"], Interval = 120 };

    /// <summary>A quarter of a circle turns.</summary>
    public static SpinnerStyle Quarter { get; } = new() { Frames = ["◷", "◶", "◵", "◴"], Interval = 120 };

    /// <summary>An arc turns.</summary>
    public static SpinnerStyle Arc { get; } = new() { Frames = ["◜", "◠", "◝", "◞", "◡", "◟"], Interval = 100 };

    /// <summary>The corner of a triangle turns.</summary>
    public static SpinnerStyle Triangle { get; } = new() { Frames = ["◢", "◣", "◤", "◥"], Interval = 100 };

    /// <summary>A small square walks in a big one.</summary>
    public static SpinnerStyle Square { get; } = new() { Frames = ["◰", "◳", "◲", "◱"], Interval = 140 };

    /// <summary>A column that grows and shrinks.</summary>
    public static SpinnerStyle Column { get; } = new() { Frames = ["▁", "▃", "▄", "▅", "▆", "▇", "▆", "▅", "▄", "▃"], Interval = 100 };

    /// <summary>An arrow turns.</summary>
    public static SpinnerStyle Compass { get; } = new() { Frames = ["←", "↖", "↑", "↗", "→", "↘", "↓", "↙"], Interval = 100 };

    /// <summary>The moon.</summary>
    public static SpinnerStyle Moon { get; } = new() { Frames = ["🌑", "🌒", "🌓", "🌔", "🌕", "🌖", "🌗", "🌘"], Interval = 110 };

    /// <summary>The earth turns.</summary>
    public static SpinnerStyle Earth { get; } = new() { Frames = ["🌍", "🌎", "🌏"], Interval = 180 };

    /// <summary>A clock.</summary>
    public static SpinnerStyle Clock { get; } = new()
    {
        Frames = ["🕛", "🕐", "🕑", "🕒", "🕓", "🕔", "🕕", "🕖", "🕗", "🕘", "🕙", "🕚"],
        Interval = 100,
    };

    /// <summary>The old classic: a line turns. ASCII characters only.</summary>
    public static SpinnerStyle Line { get; } = new() { Frames = ["|", "/", "-", "\\"], Interval = 120, Ascii = true };

    /// <summary>A sign goes from left to right and back. ASCII characters only.</summary>
    public static SpinnerStyle Ascii { get; } = new() { Frames = ["[=   ]", "[ =  ]", "[  = ]", "[   =]", "[  = ]", "[ =  ]"], Interval = 120, Ascii = true };

    /// <summary>Every preset, in a stable order for galleries and tests.</summary>
    public static IReadOnlyList<SpinnerStyle> All { get; } =
    [
        Dots, Gap, Ring, Wave, Scanner, Bar, Typing, Arrows, Ball, Pulse, Star, Circle, Quarter, Arc, Triangle, Square,
        Column, Compass, Moon, Earth, Clock, Line, Ascii,
    ];
}
