using Consolette.Rendering;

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
    /// the terminal, such as <see cref="UiThemes.Auto"/>, comes back as the one that it has become. A component that is drawn for a terminal with only
    /// 16 colors sees the theme in these colors.
    /// </summary>
    public static UiTheme Current
    {
        get => Now.Theme;
        set
        {
            var state = new State(value ?? throw new ArgumentNullException(nameof(value)));
            Visitor? person = Visitor.Now;
            if (person is not null) person.Theme = state;
            else _state = state;
            if (Innermost() is { } scope && scope.Person == person) scope.State = state; // who sets it also sees it
            person?.Terminal.ShowTheme(state.Theme);
        }
    }

    /// <summary>The same with all its colors, also when the terminal has only a few. Somebody who chooses a color of the theme wants the real one.</summary>
    internal static UiTheme Whole => Now.Whole;

    private static State Now => _scopes == 0 && !RemoteTerminal.IsUsed ? _state : OfThisFlow();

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

    /// <summary>A theme that somebody at the other end of a connection has chosen is nearer than one that was in use before they came.</summary>
    private static State OfThisFlow()
    {
        (Scope? scope, Visitor? person) = (Innermost(), Visitor.Now);
        return scope?.Person == person ? scope?.State ?? person?.Theme ?? _state : person?.Theme ?? scope?.State ?? _state;
    }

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

        /// <summary>Whose program has opened it.</summary>
        public Visitor? Person { get; } = Visitor.Now;

        public bool HasEnded => Volatile.Read(ref _ended) != 0;

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _ended, 1) != 0) return;
            Own.Value = Innermost();
            Interlocked.Decrement(ref _scopes);
        }
    }

    /// <summary>The theme that was set and the one that it is in this terminal.</summary>
    internal sealed class State(UiTheme wanted)
    {
        private UiTheme? _theme = wanted.IsAuto ? null : wanted;
        private UiTheme? _dark, _light; // for people at the other end of a connection: each of them has a terminal of their own
        private Tuple<UiTheme, UiTheme>? _plain, _few; // a real one and the same without signs, and one and the same in 16 colors

        public UiTheme Wanted => wanted;

        public UiTheme Theme => PlainText.Colors == ColorMode.Ansi16 ? FewOf(Whole) : Whole;

        public UiTheme Whole => UI.Plain ? PlainOf(Real) : Real;

        private UiTheme PlainOf(UiTheme real)
        {
            Tuple<UiTheme, UiTheme>? plain = _plain;
            if (plain is null || !ReferenceEquals(plain.Item1, real)) _plain = plain = Tuple.Create(real, real.WithAsciiGlyphs());
            return plain.Item2;
        }

        private UiTheme FewOf(UiTheme whole)
        {
            Tuple<UiTheme, UiTheme>? few = _few;
            if (few is null || !ReferenceEquals(few.Item1, whole)) _few = few = Tuple.Create(whole, SixteenColors.Of(whole));
            return few.Item2;
        }

        private UiTheme Real
        {
            get
            {
                if (wanted.IsAuto && RemoteTerminal.Now is { } remote) return remote.Info?.IsLight == true ? _light ??= wanted.For(light: true) : _dark ??= wanted.For(light: false);
                if (_theme is { } known) return known;
                bool sure = AutoTheme.TryFind(out bool light);
                UiTheme theme = wanted.For(light);
                if (sure) _theme = theme;
                return theme;
            }
        }
    }
}
