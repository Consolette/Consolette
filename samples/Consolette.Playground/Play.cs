using System.Runtime.CompilerServices;

namespace Consolette.Playground;

/// <summary>
/// One component to try out: its knobs, and one function that makes the picture and the code from their values. A play is written in a
/// few lines, because the code is read from the lambdas:
/// <code>
/// Play.Of("Rule", k => new Rule(k.Text("Title")))
///     .Text("Title", "Release 2.0")
///     .Choice("Style", Options.Looks&lt;RuleStyle&gt;(typeof(RuleStyles)), (r, style) => r.Style(style))
///     .Number("Width", 10, 80, (r, columns) => r.Width(columns))
/// </code>
/// A value that is the same as at the start is neither set nor written.
/// </summary>
internal abstract class Play(string component)
{
    private readonly List<Knob> _knobs = [];

    /// <summary>The name of the component, the same as in the catalog.</summary>
    public string Component => component;

    public IReadOnlyList<Knob> Knobs => _knobs;

    /// <summary>The code for the values of now.</summary>
    public abstract string Code(Knobs k);

    /// <summary>The living component for the values of now.</summary>
    public abstract Stage Start(Knobs k);

    /// <summary>
    /// The component, or null for some lines of a program. With <paramref name="all"/> also with the calls that set what is there anyway:
    /// a test uses it to see that the start of every knob is the look of the component without a call.
    /// </summary>
    internal virtual UiComponent? Build(Knobs k, bool all) => null;

    protected void Add(Knob knob) => _knobs.Add(knob);

    /// <summary>A component that is printed.</summary>
    public static ComponentPlay<T> Of<T>(string component, Func<Knobs, T> start, [CallerArgumentExpression(nameof(start))] string code = "")
        where T : UiComponent => new(component, start, code, string.Empty, ".Print();", make => new StillStage(make()));

    /// <summary>A component that takes keys on a screen of the program, for example a <see cref="TabBar"/>.</summary>
    public static ComponentPlay<T> Keys<T>(string component, Func<Knobs, T> start, Func<T, ConsoleKeyInfo, bool> press,
        [CallerArgumentExpression(nameof(start))] string code = "") where T : UiComponent =>
        new(component, start, code, string.Empty, ".Print();", make => new KeyStage<T>(make(), press));

    /// <summary>A component that is shown in the window of the program until the user leaves it, for example a <see cref="Pager"/>.</summary>
    public static ComponentPlay<T> Window<T>(string component, Func<Knobs, T> start, Action<T> show, [CallerArgumentExpression(nameof(start))] string code = "",
        [CallerArgumentExpression(nameof(show))] string end = "") where T : UiComponent =>
        new(component, start, code, string.Empty, CodeText.Call(end) + ";", make => new ProgramStage(() =>
        {
            show(make());
            return null;
        }, takesKeys: true));

    /// <summary>A question. <paramref name="answer"/> is the variable that gets the answer, for example "string name".</summary>
    public static ComponentPlay<TSelf> Ask<TSelf, TResult>(string component, string answer, Func<Knobs, Prompt<TSelf, TResult>> start,
        [CallerArgumentExpression(nameof(start))] string code = "") where TSelf : Prompt<TSelf, TResult> =>
        new(component, k => (TSelf)start(k), code, answer + " = ", ".Ask();", make => new ProgramStage(() => CodeText.Value(make().Ask()), takesKeys: true));

    /// <summary>A program that writes something and ends. With <paramref name="takesKeys"/> it also gets keys.</summary>
    public static ScriptPlay Program(string component, Action<Knobs> run, bool takesKeys = false, [CallerArgumentExpression(nameof(run))] string code = "") =>
        new(component, code, k => new ProgramStage(() =>
        {
            run(k);
            return null;
        }, takesKeys));

    /// <summary>A program that moves. It runs at once with a clock of its own, and its pictures are shown at the right time.</summary>
    public static ScriptPlay Film(string component, Action<Knobs, FilmClock> run, [CallerArgumentExpression(nameof(run))] string code = "") =>
        new(component, code, k => new FilmStage(clock => run(k, clock)));

    /// <summary>A page without anything to change, and why.</summary>
    public static Play Nothing(string component, string why) => new EmptyPlay(component, why);

    private sealed class EmptyPlay(string component, string why) : Play(component)
    {
        public override string Code(Knobs k) => string.Empty;

        public override Stage Start(Knobs k) => new StillStage(UI.Line().Muted(why));
    }
}

/// <summary>The knobs that every kind of play can have. The lambdas read their values.</summary>
internal abstract class Play<TSelf>(string component) : Play(component) where TSelf : Play<TSelf>
{
    /// <summary>One of several ready-made values.</summary>
    public TSelf Choice<T>(string name, IReadOnlyList<Option<T>> options, string? start = null) => With(new ChoiceKnob<T>(KnobKind.Choice, name, options, start) { Choices = Names(options) });

    /// <summary>One of some small sets of data. They stand above the code.</summary>
    public TSelf Data<T>(IReadOnlyList<Option<T>> sets, string? start = null) => With(new ChoiceKnob<T>(KnobKind.Data, DataSets.Knob, sets, start) { Choices = Names(sets) });

    /// <summary>On or off.</summary>
    public TSelf Toggle(string name, bool on = false) => With(new Knob(KnobKind.Toggle, name, on ? Knob.On : Knob.Off));

    /// <summary>A whole number. Without a start the component chooses it.</summary>
    public TSelf Number(string name, int smallest, int largest, int? start = null, int step = 1) =>
        With(new Knob(KnobKind.Number, name, start is { } number ? CodeText.Number(number) : Knob.Auto) { Smallest = smallest, Largest = largest, Step = step });

    /// <summary>Any text.</summary>
    public TSelf Text(string name, string start = "") => With(new Knob(KnobKind.Text, name, start));

    private static string[] Names<T>(IReadOnlyList<Option<T>> options) => [.. options.Select(option => option.Name)];

    private TSelf With(Knob knob)
    {
        Add(knob);
        return (TSelf)this;
    }
}

/// <summary>A component that is built in one chain. Every knob can add one call to it.</summary>
internal sealed class ComponentPlay<T>(string component, Func<Knobs, T> start, string startCode, string before, string end, Func<Func<T>, Stage> stage)
    : Play<ComponentPlay<T>>(component) where T : UiComponent
{
    private readonly List<(string Knob, Func<T, Knobs, T> Use, string Code)> _calls = [];
    private Func<T, T>? _onlyHere;
    private (Func<Knobs, bool> When, Action<T> Show)? _lives;

    /// <summary>One of several ready-made values, and the call that sets it.</summary>
    public ComponentPlay<T> Choice<TValue>(string name, IReadOnlyList<Option<TValue>> options, Func<T, TValue, T> use, string? start = null,
        [CallerArgumentExpression(nameof(use))] string code = "") => Choice(name, options, start).Calls(name, (t, k) => use(t, k.Pick<TValue>(name)), code);

    /// <summary>On or off, and the call that turns it to the other side.</summary>
    public ComponentPlay<T> Toggle(string name, Func<T, T> use, bool on = false, [CallerArgumentExpression(nameof(use))] string code = "") =>
        Toggle(name, on).Calls(name, (t, _) => use(t), code);

    /// <summary>A whole number, and the call that sets it.</summary>
    public ComponentPlay<T> Number(string name, int smallest, int largest, Func<T, int, T> use, int? start = null, int step = 1,
        [CallerArgumentExpression(nameof(use))] string code = "") => Number(name, smallest, largest, start, step).Calls(name, (t, k) => use(t, k.Number(name)), code);

    /// <summary>Any text, and the call that sets it.</summary>
    public ComponentPlay<T> Text(string name, string start, Func<T, string, T> use, [CallerArgumentExpression(nameof(use))] string code = "") =>
        Text(name, start).Calls(name, (t, k) => use(t, k.Text(name)), code);

    /// <summary>
    /// A call that is not in the code, for what must not happen in a picture: a key that starts another program would start it again
    /// with every key that follows.
    /// </summary>
    public ComponentPlay<T> OnlyHere(Func<T, T> use)
    {
        _onlyHere = use;
        return this;
    }

    /// <summary>
    /// With these values its time can be seen. So it moves here as in a program: it is shown, goes by itself and comes again.
    /// The code still prints it.
    /// </summary>
    public ComponentPlay<T> Lives(Func<Knobs, bool> when, Action<T> show)
    {
        _lives = (when, show);
        return this;
    }

    private ComponentPlay<T> Calls(string knob, Func<T, Knobs, T> use, string code)
    {
        _calls.Add((knob, use, code));
        return this;
    }

    public override string Code(Knobs k)
    {
        IEnumerable<string> calls = _calls.Where(call => k.Changed(call.Knob)).Select(call =>
        {
            string text = CodeText.Fill(CodeText.Call(call.Code), k), value = CodeText.SecondName(call.Code);
            return value.Length > 0 ? CodeText.Rename(text, value, k.Literal(call.Knob)) : text;
        });
        return CodeText.Whole(CodeText.Chain(CodeText.Fill(before, k), CodeText.Fill(CodeText.Body(startCode), k), calls, end), k);
    }

    public override Stage Start(Knobs k) => _lives is var (when, show) && when(k)
        ? new AgainStage(() => show(Build(k, all: false)))
        : stage(() => Build(k, all: false) is var built && _onlyHere is not null ? _onlyHere(built) : built);

    internal override T Build(Knobs k, bool all) =>
        _calls.Where(call => k.Changed(call.Knob) || all && k.Find(call.Knob).Kind != KnobKind.Toggle && k[call.Knob] is not (Knob.Auto or ""))
            .Aggregate(start(k), (built, call) => call.Use(built, k));
}

/// <summary>Some lines of a program.</summary>
internal sealed class ScriptPlay(string component, string code, Func<Knobs, Stage> stage) : Play<ScriptPlay>(component)
{
    public override string Code(Knobs k) => CodeText.Whole(CodeText.Statements(code, k), k);

    public override Stage Start(Knobs k) => stage(k);
}
