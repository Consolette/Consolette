namespace Consolette;

/// <summary>
/// Holds the currently active theme. Controls read <see cref="Current"/> when
/// they render, so changing it takes effect immediately everywhere.
/// </summary>
public static class ThemeManager
{
    // The theme is read for every part of every picture. As long as nobody uses a theme of its own, only two fields are read.
    // The count needs no "volatile": a flow always sees the scopes that it opened itself, and the others do not matter to it.
    private static readonly AsyncLocal<Scope?> Own = new();
    private static int _scopes;
    private static State _state = new(UiThemes.Auto);

    /// <summary>
    /// The theme used by all controls. Set once at startup, or anytime: it is for the whole program. A theme that fits itself to
    /// the terminal, such as <see cref="UiThemes.Auto"/>, comes back as the one that it has become.
    /// </summary>
    public static UiTheme Current
    {
        get => _scopes == 0 ? _state.Theme : OfThisFlow();
        set
        {
            _state = new State(value ?? throw new ArgumentNullException(nameof(value)));
            if (Innermost() is { } scope) scope.State = _state; // who sets it also sees it
        }
    }

    /// <summary>
    /// Another theme until the result is disposed: <c>using (ThemeManager.Use(UiThemes.Ember)) …</c> It is only for the code in it
    /// and for the work that starts there. Other threads, for example other requests of a web server, keep theirs.
    /// </summary>
    public static IDisposable Use(UiTheme theme)
    {
        ArgumentNullException.ThrowIfNull(theme);
        return new Scope(theme);
    }

    /// <summary>Chooses between light and dark again.</summary>
    internal static void Refresh() => _state = new State(_state.Wanted);

    private static UiTheme OfThisFlow() => (Innermost()?.State ?? _state).Theme;

    /// <summary>
    /// The scope around the code that runs now. Work that began in a scope and goes on after its end still knows it, so the ended
    /// ones are left out.
    /// </summary>
    private static Scope? Innermost()
    {
        Scope? scope = Own.Value;
        while (scope is { HasEnded: true }) scope = scope.Outer;
        return scope;
    }

    private sealed class Scope : IDisposable
    {
        private int _ended;

        public Scope(UiTheme theme)
        {
            State = new State(theme);
            Outer = Innermost();
            Own.Value = this;
            Interlocked.Increment(ref _scopes);
        }

        public State State { get; set; }

        public Scope? Outer { get; }

        public bool HasEnded => Volatile.Read(ref _ended) != 0;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _ended, 1) != 0) return;
            Own.Value = Innermost();
            Interlocked.Decrement(ref _scopes);
        }
    }

    /// <summary>The theme that was set and the one that it is in this terminal.</summary>
    private sealed class State(UiTheme wanted)
    {
        private UiTheme? _theme = wanted.IsAuto ? null : wanted;

        public UiTheme Wanted => wanted;

        public UiTheme Theme => UI.Plain ? _plain ??= Real.WithAsciiGlyphs() : Real;

        private UiTheme? _plain;

        private UiTheme Real
        {
            get
            {
                if (_theme is { } known) return known;
                bool sure = AutoTheme.TryFind(out bool light);
                UiTheme theme = wanted.For(light);
                if (sure) _theme = theme;
                return theme;
            }
        }
    }
}
