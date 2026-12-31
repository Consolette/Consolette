using Consolette.Playground.Dashboards;

namespace Consolette.Playground;

/// <summary>A component while somebody plays with it: it takes keys, moves and gives an answer.</summary>
internal abstract class Stage
{
    /// <summary>The picture of now in a window of this size.</summary>
    public abstract UiComponent Picture(int width, int height);

    public virtual bool TakesKeys => false;

    public virtual bool Moves => false;

    /// <summary>True when nothing more happens until it starts again.</summary>
    public virtual bool IsDone => false;

    /// <summary>The answer the way it stands in C#, or null.</summary>
    public virtual string? Answer => null;

    /// <summary>True when the question was left without an answer.</summary>
    public virtual bool IsCancelled => false;

    public virtual void Press(ConsoleKeyInfo key)
    {
    }

    /// <summary>The text that the user has marked, or null.</summary>
    public virtual string? Marked() => null;

    /// <summary>True when it knows what a click means.</summary>
    public virtual bool TakesClicks => false;

    /// <summary>True while it shows a text that is longer than the window: then the arrows scroll, and so can a wheel.</summary>
    public virtual bool Scrolls => false;

    /// <summary>A click in the picture for a window of this size. The first column and the first row are 0.</summary>
    public virtual void Click(int column, int row, int width, int height)
    {
    }

    /// <summary>Lets time pass. Returns true when there is another picture now.</summary>
    public virtual bool Pass(double seconds) => false;

    /// <summary>Goes from the beginning to a picture of the film that the website has of it.</summary>
    public virtual void GoTo(int picture, int width, int height)
    {
    }
}

/// <summary>A picture that stays as it is.</summary>
internal sealed class StillStage(UiComponent shown) : Stage
{
    public override UiComponent Picture(int width, int height) => shown;
}

/// <summary>A component that keeps what the keys do to it.</summary>
internal sealed class KeyStage<T>(T shown, Func<T, ConsoleKeyInfo, bool> press) : Stage where T : UiComponent
{
    public override UiComponent Picture(int width, int height) => shown;

    public override bool TakesKeys => true;

    public override void Press(ConsoleKeyInfo key) => press(shown, key);
}

/// <summary>A dashboard. It moves and takes keys and clicks at the same time.</summary>
internal sealed class DashboardStage(DashboardInfo info) : Stage
{
    private readonly LiveDashboard _live = info.Start();
    private double _time;

    public override UiComponent Picture(int width, int height) => new Place(_live.DrawWithKeys(width, height)).Height(height);

    public override bool TakesKeys => true;

    public override bool Moves => true;

    public override void Press(ConsoleKeyInfo key) => _live.Press(key);

    public override bool TakesClicks => true;

    public override bool Scrolls => _live.IsOpen;

    public override void Click(int column, int row, int width, int height) => _live.Click(column, row, width, height);

    /// <summary>Every second is a moment. After a break, for example in another tab of the browser, it goes on where it was.</summary>
    public override bool Pass(double seconds)
    {
        _time += Math.Clamp(seconds, 0, 1);
        if (_time < 1) return false;
        _time -= 1;
        _live.Next();
        return true;
    }

    public override void GoTo(int picture, int width, int height)
    {
        for (int i = 0; i < picture; i++)
        {
            info.Next(_live, i);
            // A list that was drawn knows how far down it was, and a diff how far it goes.
            if (i == DashboardInfo.Walk.IndexOf('o') || i == DashboardInfo.Walk.LastIndexOf('d')) Picture(width, height).ToText(width);
        }
    }
}

/// <summary>
/// A program with keys. It runs in memory from its beginning after every key, so it needs no thread that waits: the picture is the
/// window at the moment when the program wants the next key.
/// </summary>
/// <param name="program">The program. It returns its answer the way it stands in C#, or null.</param>
/// <param name="takesKeys">False for a program that only writes.</param>
internal sealed class ProgramStage(Func<string?> program, bool takesKeys) : Stage
{
    private readonly List<ConsoleKeyInfo> _keys = [];
    private (int Width, int Height, UiTheme? Theme, string Language, int Keys) _drawn = (80, 24, null, "", 0); // the usual size, until it is drawn
    private UiComponent _picture = UI.Line();
    private bool _hasEnded, _wasLeft;
    private string? _answer;

    public override bool TakesKeys => takesKeys;

    public override bool IsDone => takesKeys && _hasEnded;

    public override bool IsCancelled => _wasLeft;

    public override string? Answer => _answer;

    public override void Press(ConsoleKeyInfo key)
    {
        if (IsDone) return;
        _keys.Add(key);
        Picture(_drawn.Width, _drawn.Height); // now it is known if the program has ended
    }

    /// <summary>
    /// The program copies the marked text with Ctrl+C and ends with the next one. A field that is asked after it gets the text with Ctrl+V, because
    /// both are in one window. When nothing is marked, the first Ctrl+C ends the program and the second one the field.
    /// </summary>
    public override string? Marked()
    {
        if (!takesKeys || _hasEnded) return null;
        const ConsoleModifiers Control = ConsoleModifiers.Control;
        string? text = null;
        try
        {
            Test(() =>
            {
                try
                {
                    program();
                }
                catch (OperationCanceledException)
                {
                    text = new TextArea("Copied").Ask();
                }
            }, keys => Type(keys).Press(ConsoleKey.C, with: Control).Press(ConsoleKey.C, with: Control).Press(ConsoleKey.V, with: Control).Press(ConsoleKey.D, with: Control),
                _drawn.Width, _drawn.Height);
        }
        catch (Exception e) when (e is OperationCanceledException or InvalidOperationException)
        {
            return null;
        }

        return string.IsNullOrEmpty(text) ? null : text;
    }

    public override UiComponent Picture(int width, int height)
    {
        (int, int, UiTheme?, string, int) wanted = (width, height, ThemeManager.Current, UI.Language, _keys.Count);
        if (wanted != _drawn) (_picture, _drawn) = (Run(width, height), wanted);
        return _picture;
    }

    private UiComponent Run(int width, int height)
    {
        Recording? window = null;
        (_hasEnded, _wasLeft, _answer) = (false, false, null);
        try
        {
            Recording all = Test(Whole, keys => Type(keys).Look(now => window = now), width, height);
            return _hasEnded && all.Height > 0 ? all : window ?? all;
        }
        catch (InvalidOperationException) when (window is not null && !_hasEnded)
        {
            return window; // the program waits for the next key
        }

        void Whole()
        {
            try
            {
                _answer = program();
            }
            catch (OperationCanceledException)
            {
                _wasLeft = true;
            }

            _hasEnded = true;
        }
    }

    private static Recording Test(Action program, Action<UiKeys> keys, int width, int height)
    {
        string language = UI.Language; // the program can choose another one for itself
        try
        {
            return UI.Test(program, keys, width, height);
        }
        finally
        {
            UI.Language = language;
        }
    }

    private UiKeys Type(UiKeys keys)
    {
        foreach (ConsoleKeyInfo key in _keys)
        {
            if (key.KeyChar >= ' ' && (key.Modifiers & (ConsoleModifiers.Control | ConsoleModifiers.Alt)) == 0) keys.Type(key.KeyChar.ToString());
            else keys.Press(key.Key, with: key.Modifiers);
        }

        return keys;
    }
}

/// <summary>The clock of a program that moves. In the code that is shown it is <c>Thread.Sleep</c> and <c>Task.Delay</c>.</summary>
internal sealed class FilmClock(Action<int> wait)
{
    public void Sleep(int milliseconds) => wait(milliseconds);

    public Task Delay(int milliseconds)
    {
        wait(milliseconds);
        return Task.CompletedTask;
    }
}

/// <summary>
/// A program that moves. The whole run is recorded in a terminal in memory, which takes some milliseconds, and then shown in real time.
/// </summary>
internal sealed class FilmStage(Action<FilmClock> program) : Stage
{
    private const int StepMs = 100, Rows = 14;

    private List<UiComponent> _film = [];
    private (int Width, UiTheme Theme, string Language)? _recorded;
    private int _highest;
    private double _time;

    public override bool Moves => true;

    public override bool IsDone => _recorded is not null && At == _film.Count - 1;

    private int At => Math.Min((int)(_time * 1000 / StepMs), _film.Count - 1);

    public override bool Pass(double seconds)
    {
        int before = At;
        _time += Math.Max(0, seconds);
        return At != before;
    }

    public override UiComponent Picture(int width, int height)
    {
        if (_recorded != (width, ThemeManager.Current, UI.Language))
        {
            _film = Record(width);
            _highest = _film.Max(picture => picture.Measure(width).Height);
            _recorded = (width, ThemeManager.Current, UI.Language);
        }

        return new Place(_film[At]).Height(_highest); // what stands below it does not jump
    }

    private List<UiComponent> Record(int width)
    {
        var screen = new MemoryScreen(width, Rows);
        var pictures = new List<UiComponent>();
        int early = 0; // the time that is not enough for a picture yet
        var clock = new FilmClock(milliseconds =>
        {
            for (int left = milliseconds; left > 0;)
            {
                int part = Math.Min(left, StepMs - early);
                screen.Wait(part / 1000.0);
                left -= part;
                early = (early + part) % StepMs;
                if (early == 0) pictures.Add(screen.Picture());
            }
        });
        screen.Run(() => program(clock));
        pictures.Add(screen.Picture());
        return pictures;
    }
}

/// <summary>Something that is shown for some time and goes by itself, such as a short message. When it is gone, it comes again.</summary>
internal sealed class AgainStage(Action show) : Stage
{
    private const int StepMs = 100, Rows = 14, MostPictures = 1000;

    /// <summary>After such a break, for example in another tab of the browser, it begins again.</summary>
    private const double LongBreak = 60;

    private List<UiComponent> _film = [];
    private (int Width, UiTheme Theme, string Language)? _recorded;
    private double _time;

    public override bool Moves => true;

    private int At => (int)(_time * 1000 / StepMs) % Math.Max(1, _film.Count);

    public override bool Pass(double seconds)
    {
        int before = At;
        _time = seconds >= LongBreak ? 0 : _time + Math.Max(0, seconds);
        return At != before;
    }

    public override UiComponent Picture(int width, int height)
    {
        if (_recorded != (width, ThemeManager.Current, UI.Language)) (_film, _recorded) = (Record(width), (width, ThemeManager.Current, UI.Language));
        return _film[At];
    }

    private List<UiComponent> Record(int width)
    {
        var screen = new MemoryScreen(width, Rows);
        var pictures = new List<UiComponent>();
        screen.Run(() => UI.Live(_ =>
        {
            show();
            screen.Wait(0.001); // draws how it begins
            do
            {
                pictures.Add(screen.Picture());
                screen.Wait(StepMs / 1000.0);
            }
            while (screen.Text.Length > 0 && pictures.Count < MostPictures);
        }));
        return pictures;
    }
}
