// Written by tools/generate_commands.py. Change that file, not this one.
using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>A command without values yet. Every option and argument that you add becomes one more parameter of <c>Do</c>.</summary>
public sealed class UiCommand : UiCommandBase<UiCommand>
{
    internal UiCommand(CommandDefinition definition)
        : base(definition)
    { }

    private UiCommand<TNext> With<TNext>(Parameter<TNext> next)
    {
        Definition.Add(next);
        return new(Definition, next);
    }

    /// <summary>A word that must be given, by its position: <c>&lt;name&gt;</c>.</summary>
    public UiCommand<TNext> Argument<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain()));

    /// <summary>A word that may be left out.</summary>
    public UiCommand<TNext> Argument<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>All words that are left.</summary>
    public UiCommand<TNext[]> Arguments<TNext>(string name, StyledLine help, int atLeast = 0) =>
        With(new Parameter<TNext[]>(ParameterKind.Argument, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, AtLeast = atLeast, HasFallback = atLeast == 0 });

    /// <summary>
    /// An option with a value that must be given: <c>--name value</c>. A letter goes behind a line: <c>"name|n"</c>. One with a type like
    /// <c>int?</c> or <c>DateOnly?</c> may be left out, then the command gets null.
    /// </summary>
    public UiCommand<TNext> Option<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain()));

    /// <summary>An option with a value: <c>--count 3</c>, <c>--count=3</c>, <c>-n 3</c>. Without it the command gets the fallback.</summary>
    public UiCommand<TNext> Option<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>An option that may be given several times: <c>--tag a --tag b</c>.</summary>
    public UiCommand<TNext[]> Options<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext[]>(ParameterKind.Option, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Names with values: <c>--set color=red --set size=3</c>.</summary>
    public UiCommand<IReadOnlyDictionary<string, string>> Pairs(string name, StyledLine help) =>
        With(CommandLine.Pairs(name, help.Plain()));

    /// <summary>
    /// A switch: <c>--force</c>. <c>--no-force</c> switches it off. With the fallback <c>true</c> the help shows <c>--no-force</c>,
    /// so write there what happens without it.
    /// </summary>
    public UiCommand<bool> Flag(string name, StyledLine help, bool fallback = false) =>
        With(new Parameter<bool>(ParameterKind.Flag, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>Counts how often it was given: <c>-vvv</c> is 3.</summary>
    public UiCommand<int> Count(string name, StyledLine help) =>
        With(new Parameter<int>(ParameterKind.Count, name, help.Plain()) { HasFallback = true });

    /// <summary>Everything behind <c>--</c>, untouched. For the command line of another program.</summary>
    public UiCommand<string[]> Rest(string name, StyledLine help) =>
        With(new Parameter<string[]>(ParameterKind.Rest, name, help.Plain(), [], typeof(string), all => [.. all.Select(x => (string)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Several options that become one value. They get their own title in the help.</summary>
    public UiCommand<TNext> Group<TNext>(StyledLine title, Func<UiCommand, UiOptions<TNext>> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        string? before = Definition.NextParameterSection;
        Definition.NextParameterSection = title.Plain();
        UiOptions<TNext> options = build(new UiCommand(Definition));
        Definition.NextParameterSection = before;
        return new(Definition, new Parameter<TNext>(ParameterKind.Group, "", title.Plain()) { Compute = options.Make });
    }

    /// <summary>Runs before every command of this one, with the values of the options so far. The place for shared options.</summary>
    public UiCommand Before(Action work)
    {
        Definition.Before.Add(v => { work(); return default; });
        return this;
    }

    /// <summary>Runs before every command of this one, and is waited for.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws
    public UiCommand Before(Func<Task> work)
    {
        Definition.Before.Add(async v => await work().ConfigureAwait(false));
        return this;
    }

    /// <summary>What the command does. The exit code is 0.</summary>
    public UiCommand Do(Action work) => Runs((v, _) => { work(); return new(0); });

    /// <summary>What the command does. The result is the exit code.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws: .Do(() => throw …)
    public UiCommand Do(Func<int> work) => Runs((v, _) => new(work()));

    /// <summary>What the command does, with <c>await</c>. The exit code is 0.</summary>
    public UiCommand Do(Func<Task> work) => Runs(async (v, _) => { await work().ConfigureAwait(false); return 0; });

    /// <summary>What the command does, with <c>await</c>. The result is the exit code.</summary>
    public UiCommand Do(Func<Task<int>> work) => Runs((v, _) => new(work()));

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C.</summary>
    public UiCommand Do(Func<CancellationToken, Task> work) => Runs(async (v, stop) => { await work(stop).ConfigureAwait(false); return 0; }, handlesCancel: true);

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C, the result is the exit code.</summary>
    [OverloadResolutionPriority(1)]
    public UiCommand Do(Func<CancellationToken, Task<int>> work) => Runs((v, stop) => new(work(stop)), handlesCancel: true);

    private UiCommand Runs(Func<CommandValues, CancellationToken, ValueTask<int>> handler, bool handlesCancel = false)
    {
        Definition.Handler = handler;
        Definition.HandlesCancel = handlesCancel;
        return this;
    }
}

/// <summary>A command with one value. Every option and argument that you add becomes one more parameter of <c>Do</c>.</summary>
public sealed class UiCommand<T1> : UiCommandBase<UiCommand<T1>>
{
    private readonly Parameter<T1> _p1;

    internal UiCommand(CommandDefinition definition, Parameter<T1> p1)
        : base(definition)
    { _p1 = p1; }

    private UiCommand<T1, TNext> With<TNext>(Parameter<TNext> next)
    {
        Definition.Add(next);
        return new(Definition, _p1, next);
    }

    /// <summary>A word that must be given, by its position: <c>&lt;name&gt;</c>.</summary>
    public UiCommand<T1, TNext> Argument<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain()));

    /// <summary>A word that may be left out.</summary>
    public UiCommand<T1, TNext> Argument<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>All words that are left.</summary>
    public UiCommand<T1, TNext[]> Arguments<TNext>(string name, StyledLine help, int atLeast = 0) =>
        With(new Parameter<TNext[]>(ParameterKind.Argument, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, AtLeast = atLeast, HasFallback = atLeast == 0 });

    /// <summary>
    /// An option with a value that must be given: <c>--name value</c>. A letter goes behind a line: <c>"name|n"</c>. One with a type like
    /// <c>int?</c> or <c>DateOnly?</c> may be left out, then the command gets null.
    /// </summary>
    public UiCommand<T1, TNext> Option<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain()));

    /// <summary>An option with a value: <c>--count 3</c>, <c>--count=3</c>, <c>-n 3</c>. Without it the command gets the fallback.</summary>
    public UiCommand<T1, TNext> Option<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>An option that may be given several times: <c>--tag a --tag b</c>.</summary>
    public UiCommand<T1, TNext[]> Options<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext[]>(ParameterKind.Option, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Names with values: <c>--set color=red --set size=3</c>.</summary>
    public UiCommand<T1, IReadOnlyDictionary<string, string>> Pairs(string name, StyledLine help) =>
        With(CommandLine.Pairs(name, help.Plain()));

    /// <summary>
    /// A switch: <c>--force</c>. <c>--no-force</c> switches it off. With the fallback <c>true</c> the help shows <c>--no-force</c>,
    /// so write there what happens without it.
    /// </summary>
    public UiCommand<T1, bool> Flag(string name, StyledLine help, bool fallback = false) =>
        With(new Parameter<bool>(ParameterKind.Flag, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>Counts how often it was given: <c>-vvv</c> is 3.</summary>
    public UiCommand<T1, int> Count(string name, StyledLine help) =>
        With(new Parameter<int>(ParameterKind.Count, name, help.Plain()) { HasFallback = true });

    /// <summary>Everything behind <c>--</c>, untouched. For the command line of another program.</summary>
    public UiCommand<T1, string[]> Rest(string name, StyledLine help) =>
        With(new Parameter<string[]>(ParameterKind.Rest, name, help.Plain(), [], typeof(string), all => [.. all.Select(x => (string)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Several options that become one value. They get their own title in the help.</summary>
    public UiCommand<T1, TNext> Group<TNext>(StyledLine title, Func<UiCommand, UiOptions<TNext>> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        string? before = Definition.NextParameterSection;
        Definition.NextParameterSection = title.Plain();
        UiOptions<TNext> options = build(new UiCommand(Definition));
        Definition.NextParameterSection = before;
        return new(Definition, _p1, new Parameter<TNext>(ParameterKind.Group, "", title.Plain()) { Compute = options.Make });
    }

    /// <summary>The value before must fulfill this. The message continues its name: <c>.Check(n => n > 0, "must be more than 0")</c>.</summary>
    public UiCommand<T1> Check(Func<T1, bool> ok, StyledLine message)
    {
        if (_p1.Compute is null) _p1.Check(ok, message.Plain());
        else Definition.Need(v => ok(v.Get(_p1)), message.Plain());
        return this;
    }

    /// <summary>The value before must be from <paramref name="least"/> to <paramref name="most"/>.</summary>
    public UiCommand<T1> Range(T1 least, T1 most)
    {
        if (_p1.Compute is null) _p1.Range(least, most);
        else Definition.Need(v => ValueText.IsBetween(v.Get(_p1), least, most), () => _p1.NotInRange(least, most, null));
        return this;
    }

    /// <summary>Reads the word before with your own function. A <see cref="FormatException"/> becomes a message for the user.</summary>
    public UiCommand<T1> ParseWith(Func<string, T1> parse)
    {
        _p1.ParseWith(parse);
        return this;
    }

    /// <summary>The words that are allowed for the value before, and what each one means.</summary>
    public UiCommand<T1> OneOf(IEnumerable<KeyValuePair<string, T1>> values)
    {
        var all = new Dictionary<string, T1>(values, StringComparer.OrdinalIgnoreCase);
        return ParseWith(word => all[word]).OneOf(() => all.Keys);
    }

    /// <summary>The option before may stand alone, and then has this value: <c>--port</c> or <c>--port=8080</c>.</summary>
    public UiCommand<T1> Alone(T1 value)
    {
        _p1.Alone(value);
        return this;
    }

    /// <summary>Makes one value from these options, for <c>Group</c>.</summary>
    public UiOptions<TValue> As<TValue>(Func<T1, TValue> make) => new(v => make(v.Get(_p1)));

    /// <summary>Several values must fit together. Wrong ones end with the message and exit code 2.</summary>
    public UiCommand<T1> Need(Func<T1, bool> ok, StyledLine message)
    {
        Definition.Need(v => ok(v.Get(_p1)), message.Plain());
        return this;
    }

    /// <summary>Runs before every command of this one, with the values of the options so far. The place for shared options.</summary>
    public UiCommand<T1> Before(Action<T1> work)
    {
        Definition.Before.Add(v => { work(v.Get(_p1)); return default; });
        return this;
    }

    /// <summary>Runs before every command of this one, and is waited for.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws
    public UiCommand<T1> Before(Func<T1, Task> work)
    {
        Definition.Before.Add(async v => await work(v.Get(_p1)).ConfigureAwait(false));
        return this;
    }

    /// <summary>What the command does. The exit code is 0.</summary>
    public UiCommand<T1> Do(Action<T1> work) => Runs((v, _) => { work(v.Get(_p1)); return new(0); });

    /// <summary>What the command does. The result is the exit code.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws: .Do(() => throw …)
    public UiCommand<T1> Do(Func<T1, int> work) => Runs((v, _) => new(work(v.Get(_p1))));

    /// <summary>What the command does, with <c>await</c>. The exit code is 0.</summary>
    public UiCommand<T1> Do(Func<T1, Task> work) => Runs(async (v, _) => { await work(v.Get(_p1)).ConfigureAwait(false); return 0; });

    /// <summary>What the command does, with <c>await</c>. The result is the exit code.</summary>
    public UiCommand<T1> Do(Func<T1, Task<int>> work) => Runs((v, _) => new(work(v.Get(_p1))));

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C.</summary>
    public UiCommand<T1> Do(Func<T1, CancellationToken, Task> work) => Runs(async (v, stop) => { await work(v.Get(_p1), stop).ConfigureAwait(false); return 0; }, handlesCancel: true);

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C, the result is the exit code.</summary>
    [OverloadResolutionPriority(1)]
    public UiCommand<T1> Do(Func<T1, CancellationToken, Task<int>> work) => Runs((v, stop) => new(work(v.Get(_p1), stop)), handlesCancel: true);

    private UiCommand<T1> Runs(Func<CommandValues, CancellationToken, ValueTask<int>> handler, bool handlesCancel = false)
    {
        Definition.Handler = handler;
        Definition.HandlesCancel = handlesCancel;
        return this;
    }
}

/// <summary>A command with 2 values. Every option and argument that you add becomes one more parameter of <c>Do</c>.</summary>
public sealed class UiCommand<T1, T2> : UiCommandBase<UiCommand<T1, T2>>
{
    private readonly Parameter<T1> _p1;
    private readonly Parameter<T2> _p2;

    internal UiCommand(CommandDefinition definition, Parameter<T1> p1, Parameter<T2> p2)
        : base(definition)
    { _p1 = p1; _p2 = p2; }

    private UiCommand<T1, T2, TNext> With<TNext>(Parameter<TNext> next)
    {
        Definition.Add(next);
        return new(Definition, _p1, _p2, next);
    }

    /// <summary>A word that must be given, by its position: <c>&lt;name&gt;</c>.</summary>
    public UiCommand<T1, T2, TNext> Argument<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain()));

    /// <summary>A word that may be left out.</summary>
    public UiCommand<T1, T2, TNext> Argument<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>All words that are left.</summary>
    public UiCommand<T1, T2, TNext[]> Arguments<TNext>(string name, StyledLine help, int atLeast = 0) =>
        With(new Parameter<TNext[]>(ParameterKind.Argument, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, AtLeast = atLeast, HasFallback = atLeast == 0 });

    /// <summary>
    /// An option with a value that must be given: <c>--name value</c>. A letter goes behind a line: <c>"name|n"</c>. One with a type like
    /// <c>int?</c> or <c>DateOnly?</c> may be left out, then the command gets null.
    /// </summary>
    public UiCommand<T1, T2, TNext> Option<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain()));

    /// <summary>An option with a value: <c>--count 3</c>, <c>--count=3</c>, <c>-n 3</c>. Without it the command gets the fallback.</summary>
    public UiCommand<T1, T2, TNext> Option<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>An option that may be given several times: <c>--tag a --tag b</c>.</summary>
    public UiCommand<T1, T2, TNext[]> Options<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext[]>(ParameterKind.Option, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Names with values: <c>--set color=red --set size=3</c>.</summary>
    public UiCommand<T1, T2, IReadOnlyDictionary<string, string>> Pairs(string name, StyledLine help) =>
        With(CommandLine.Pairs(name, help.Plain()));

    /// <summary>
    /// A switch: <c>--force</c>. <c>--no-force</c> switches it off. With the fallback <c>true</c> the help shows <c>--no-force</c>,
    /// so write there what happens without it.
    /// </summary>
    public UiCommand<T1, T2, bool> Flag(string name, StyledLine help, bool fallback = false) =>
        With(new Parameter<bool>(ParameterKind.Flag, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>Counts how often it was given: <c>-vvv</c> is 3.</summary>
    public UiCommand<T1, T2, int> Count(string name, StyledLine help) =>
        With(new Parameter<int>(ParameterKind.Count, name, help.Plain()) { HasFallback = true });

    /// <summary>Everything behind <c>--</c>, untouched. For the command line of another program.</summary>
    public UiCommand<T1, T2, string[]> Rest(string name, StyledLine help) =>
        With(new Parameter<string[]>(ParameterKind.Rest, name, help.Plain(), [], typeof(string), all => [.. all.Select(x => (string)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Several options that become one value. They get their own title in the help.</summary>
    public UiCommand<T1, T2, TNext> Group<TNext>(StyledLine title, Func<UiCommand, UiOptions<TNext>> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        string? before = Definition.NextParameterSection;
        Definition.NextParameterSection = title.Plain();
        UiOptions<TNext> options = build(new UiCommand(Definition));
        Definition.NextParameterSection = before;
        return new(Definition, _p1, _p2, new Parameter<TNext>(ParameterKind.Group, "", title.Plain()) { Compute = options.Make });
    }

    /// <summary>The value before must fulfill this. The message continues its name: <c>.Check(n => n > 0, "must be more than 0")</c>.</summary>
    public UiCommand<T1, T2> Check(Func<T2, bool> ok, StyledLine message)
    {
        if (_p2.Compute is null) _p2.Check(ok, message.Plain());
        else Definition.Need(v => ok(v.Get(_p2)), message.Plain());
        return this;
    }

    /// <summary>The value before must be from <paramref name="least"/> to <paramref name="most"/>.</summary>
    public UiCommand<T1, T2> Range(T2 least, T2 most)
    {
        if (_p2.Compute is null) _p2.Range(least, most);
        else Definition.Need(v => ValueText.IsBetween(v.Get(_p2), least, most), () => _p2.NotInRange(least, most, null));
        return this;
    }

    /// <summary>Reads the word before with your own function. A <see cref="FormatException"/> becomes a message for the user.</summary>
    public UiCommand<T1, T2> ParseWith(Func<string, T2> parse)
    {
        _p2.ParseWith(parse);
        return this;
    }

    /// <summary>The words that are allowed for the value before, and what each one means.</summary>
    public UiCommand<T1, T2> OneOf(IEnumerable<KeyValuePair<string, T2>> values)
    {
        var all = new Dictionary<string, T2>(values, StringComparer.OrdinalIgnoreCase);
        return ParseWith(word => all[word]).OneOf(() => all.Keys);
    }

    /// <summary>The option before may stand alone, and then has this value: <c>--port</c> or <c>--port=8080</c>.</summary>
    public UiCommand<T1, T2> Alone(T2 value)
    {
        _p2.Alone(value);
        return this;
    }

    /// <summary>Makes one value from these options, for <c>Group</c>.</summary>
    public UiOptions<TValue> As<TValue>(Func<T1, T2, TValue> make) => new(v => make(v.Get(_p1), v.Get(_p2)));

    /// <summary>Several values must fit together. Wrong ones end with the message and exit code 2.</summary>
    public UiCommand<T1, T2> Need(Func<T1, T2, bool> ok, StyledLine message)
    {
        Definition.Need(v => ok(v.Get(_p1), v.Get(_p2)), message.Plain());
        return this;
    }

    /// <summary>Runs before every command of this one, with the values of the options so far. The place for shared options.</summary>
    public UiCommand<T1, T2> Before(Action<T1, T2> work)
    {
        Definition.Before.Add(v => { work(v.Get(_p1), v.Get(_p2)); return default; });
        return this;
    }

    /// <summary>Runs before every command of this one, and is waited for.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws
    public UiCommand<T1, T2> Before(Func<T1, T2, Task> work)
    {
        Definition.Before.Add(async v => await work(v.Get(_p1), v.Get(_p2)).ConfigureAwait(false));
        return this;
    }

    /// <summary>What the command does. The exit code is 0.</summary>
    public UiCommand<T1, T2> Do(Action<T1, T2> work) => Runs((v, _) => { work(v.Get(_p1), v.Get(_p2)); return new(0); });

    /// <summary>What the command does. The result is the exit code.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws: .Do(() => throw …)
    public UiCommand<T1, T2> Do(Func<T1, T2, int> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2))));

    /// <summary>What the command does, with <c>await</c>. The exit code is 0.</summary>
    public UiCommand<T1, T2> Do(Func<T1, T2, Task> work) => Runs(async (v, _) => { await work(v.Get(_p1), v.Get(_p2)).ConfigureAwait(false); return 0; });

    /// <summary>What the command does, with <c>await</c>. The result is the exit code.</summary>
    public UiCommand<T1, T2> Do(Func<T1, T2, Task<int>> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2))));

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C.</summary>
    public UiCommand<T1, T2> Do(Func<T1, T2, CancellationToken, Task> work) => Runs(async (v, stop) => { await work(v.Get(_p1), v.Get(_p2), stop).ConfigureAwait(false); return 0; }, handlesCancel: true);

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C, the result is the exit code.</summary>
    [OverloadResolutionPriority(1)]
    public UiCommand<T1, T2> Do(Func<T1, T2, CancellationToken, Task<int>> work) => Runs((v, stop) => new(work(v.Get(_p1), v.Get(_p2), stop)), handlesCancel: true);

    private UiCommand<T1, T2> Runs(Func<CommandValues, CancellationToken, ValueTask<int>> handler, bool handlesCancel = false)
    {
        Definition.Handler = handler;
        Definition.HandlesCancel = handlesCancel;
        return this;
    }
}

/// <summary>A command with 3 values. Every option and argument that you add becomes one more parameter of <c>Do</c>.</summary>
public sealed class UiCommand<T1, T2, T3> : UiCommandBase<UiCommand<T1, T2, T3>>
{
    private readonly Parameter<T1> _p1;
    private readonly Parameter<T2> _p2;
    private readonly Parameter<T3> _p3;

    internal UiCommand(CommandDefinition definition, Parameter<T1> p1, Parameter<T2> p2, Parameter<T3> p3)
        : base(definition)
    { _p1 = p1; _p2 = p2; _p3 = p3; }

    private UiCommand<T1, T2, T3, TNext> With<TNext>(Parameter<TNext> next)
    {
        Definition.Add(next);
        return new(Definition, _p1, _p2, _p3, next);
    }

    /// <summary>A word that must be given, by its position: <c>&lt;name&gt;</c>.</summary>
    public UiCommand<T1, T2, T3, TNext> Argument<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain()));

    /// <summary>A word that may be left out.</summary>
    public UiCommand<T1, T2, T3, TNext> Argument<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>All words that are left.</summary>
    public UiCommand<T1, T2, T3, TNext[]> Arguments<TNext>(string name, StyledLine help, int atLeast = 0) =>
        With(new Parameter<TNext[]>(ParameterKind.Argument, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, AtLeast = atLeast, HasFallback = atLeast == 0 });

    /// <summary>
    /// An option with a value that must be given: <c>--name value</c>. A letter goes behind a line: <c>"name|n"</c>. One with a type like
    /// <c>int?</c> or <c>DateOnly?</c> may be left out, then the command gets null.
    /// </summary>
    public UiCommand<T1, T2, T3, TNext> Option<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain()));

    /// <summary>An option with a value: <c>--count 3</c>, <c>--count=3</c>, <c>-n 3</c>. Without it the command gets the fallback.</summary>
    public UiCommand<T1, T2, T3, TNext> Option<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>An option that may be given several times: <c>--tag a --tag b</c>.</summary>
    public UiCommand<T1, T2, T3, TNext[]> Options<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext[]>(ParameterKind.Option, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Names with values: <c>--set color=red --set size=3</c>.</summary>
    public UiCommand<T1, T2, T3, IReadOnlyDictionary<string, string>> Pairs(string name, StyledLine help) =>
        With(CommandLine.Pairs(name, help.Plain()));

    /// <summary>
    /// A switch: <c>--force</c>. <c>--no-force</c> switches it off. With the fallback <c>true</c> the help shows <c>--no-force</c>,
    /// so write there what happens without it.
    /// </summary>
    public UiCommand<T1, T2, T3, bool> Flag(string name, StyledLine help, bool fallback = false) =>
        With(new Parameter<bool>(ParameterKind.Flag, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>Counts how often it was given: <c>-vvv</c> is 3.</summary>
    public UiCommand<T1, T2, T3, int> Count(string name, StyledLine help) =>
        With(new Parameter<int>(ParameterKind.Count, name, help.Plain()) { HasFallback = true });

    /// <summary>Everything behind <c>--</c>, untouched. For the command line of another program.</summary>
    public UiCommand<T1, T2, T3, string[]> Rest(string name, StyledLine help) =>
        With(new Parameter<string[]>(ParameterKind.Rest, name, help.Plain(), [], typeof(string), all => [.. all.Select(x => (string)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Several options that become one value. They get their own title in the help.</summary>
    public UiCommand<T1, T2, T3, TNext> Group<TNext>(StyledLine title, Func<UiCommand, UiOptions<TNext>> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        string? before = Definition.NextParameterSection;
        Definition.NextParameterSection = title.Plain();
        UiOptions<TNext> options = build(new UiCommand(Definition));
        Definition.NextParameterSection = before;
        return new(Definition, _p1, _p2, _p3, new Parameter<TNext>(ParameterKind.Group, "", title.Plain()) { Compute = options.Make });
    }

    /// <summary>The value before must fulfill this. The message continues its name: <c>.Check(n => n > 0, "must be more than 0")</c>.</summary>
    public UiCommand<T1, T2, T3> Check(Func<T3, bool> ok, StyledLine message)
    {
        if (_p3.Compute is null) _p3.Check(ok, message.Plain());
        else Definition.Need(v => ok(v.Get(_p3)), message.Plain());
        return this;
    }

    /// <summary>The value before must be from <paramref name="least"/> to <paramref name="most"/>.</summary>
    public UiCommand<T1, T2, T3> Range(T3 least, T3 most)
    {
        if (_p3.Compute is null) _p3.Range(least, most);
        else Definition.Need(v => ValueText.IsBetween(v.Get(_p3), least, most), () => _p3.NotInRange(least, most, null));
        return this;
    }

    /// <summary>Reads the word before with your own function. A <see cref="FormatException"/> becomes a message for the user.</summary>
    public UiCommand<T1, T2, T3> ParseWith(Func<string, T3> parse)
    {
        _p3.ParseWith(parse);
        return this;
    }

    /// <summary>The words that are allowed for the value before, and what each one means.</summary>
    public UiCommand<T1, T2, T3> OneOf(IEnumerable<KeyValuePair<string, T3>> values)
    {
        var all = new Dictionary<string, T3>(values, StringComparer.OrdinalIgnoreCase);
        return ParseWith(word => all[word]).OneOf(() => all.Keys);
    }

    /// <summary>The option before may stand alone, and then has this value: <c>--port</c> or <c>--port=8080</c>.</summary>
    public UiCommand<T1, T2, T3> Alone(T3 value)
    {
        _p3.Alone(value);
        return this;
    }

    /// <summary>Makes one value from these options, for <c>Group</c>.</summary>
    public UiOptions<TValue> As<TValue>(Func<T1, T2, T3, TValue> make) => new(v => make(v.Get(_p1), v.Get(_p2), v.Get(_p3)));

    /// <summary>Several values must fit together. Wrong ones end with the message and exit code 2.</summary>
    public UiCommand<T1, T2, T3> Need(Func<T1, T2, T3, bool> ok, StyledLine message)
    {
        Definition.Need(v => ok(v.Get(_p1), v.Get(_p2), v.Get(_p3)), message.Plain());
        return this;
    }

    /// <summary>Runs before every command of this one, with the values of the options so far. The place for shared options.</summary>
    public UiCommand<T1, T2, T3> Before(Action<T1, T2, T3> work)
    {
        Definition.Before.Add(v => { work(v.Get(_p1), v.Get(_p2), v.Get(_p3)); return default; });
        return this;
    }

    /// <summary>Runs before every command of this one, and is waited for.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws
    public UiCommand<T1, T2, T3> Before(Func<T1, T2, T3, Task> work)
    {
        Definition.Before.Add(async v => await work(v.Get(_p1), v.Get(_p2), v.Get(_p3)).ConfigureAwait(false));
        return this;
    }

    /// <summary>What the command does. The exit code is 0.</summary>
    public UiCommand<T1, T2, T3> Do(Action<T1, T2, T3> work) => Runs((v, _) => { work(v.Get(_p1), v.Get(_p2), v.Get(_p3)); return new(0); });

    /// <summary>What the command does. The result is the exit code.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws: .Do(() => throw …)
    public UiCommand<T1, T2, T3> Do(Func<T1, T2, T3, int> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3))));

    /// <summary>What the command does, with <c>await</c>. The exit code is 0.</summary>
    public UiCommand<T1, T2, T3> Do(Func<T1, T2, T3, Task> work) => Runs(async (v, _) => { await work(v.Get(_p1), v.Get(_p2), v.Get(_p3)).ConfigureAwait(false); return 0; });

    /// <summary>What the command does, with <c>await</c>. The result is the exit code.</summary>
    public UiCommand<T1, T2, T3> Do(Func<T1, T2, T3, Task<int>> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3))));

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C.</summary>
    public UiCommand<T1, T2, T3> Do(Func<T1, T2, T3, CancellationToken, Task> work) => Runs(async (v, stop) => { await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), stop).ConfigureAwait(false); return 0; }, handlesCancel: true);

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C, the result is the exit code.</summary>
    [OverloadResolutionPriority(1)]
    public UiCommand<T1, T2, T3> Do(Func<T1, T2, T3, CancellationToken, Task<int>> work) => Runs((v, stop) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), stop)), handlesCancel: true);

    private UiCommand<T1, T2, T3> Runs(Func<CommandValues, CancellationToken, ValueTask<int>> handler, bool handlesCancel = false)
    {
        Definition.Handler = handler;
        Definition.HandlesCancel = handlesCancel;
        return this;
    }
}

/// <summary>A command with 4 values. Every option and argument that you add becomes one more parameter of <c>Do</c>.</summary>
public sealed class UiCommand<T1, T2, T3, T4> : UiCommandBase<UiCommand<T1, T2, T3, T4>>
{
    private readonly Parameter<T1> _p1;
    private readonly Parameter<T2> _p2;
    private readonly Parameter<T3> _p3;
    private readonly Parameter<T4> _p4;

    internal UiCommand(CommandDefinition definition, Parameter<T1> p1, Parameter<T2> p2, Parameter<T3> p3, Parameter<T4> p4)
        : base(definition)
    { _p1 = p1; _p2 = p2; _p3 = p3; _p4 = p4; }

    private UiCommand<T1, T2, T3, T4, TNext> With<TNext>(Parameter<TNext> next)
    {
        Definition.Add(next);
        return new(Definition, _p1, _p2, _p3, _p4, next);
    }

    /// <summary>A word that must be given, by its position: <c>&lt;name&gt;</c>.</summary>
    public UiCommand<T1, T2, T3, T4, TNext> Argument<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain()));

    /// <summary>A word that may be left out.</summary>
    public UiCommand<T1, T2, T3, T4, TNext> Argument<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>All words that are left.</summary>
    public UiCommand<T1, T2, T3, T4, TNext[]> Arguments<TNext>(string name, StyledLine help, int atLeast = 0) =>
        With(new Parameter<TNext[]>(ParameterKind.Argument, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, AtLeast = atLeast, HasFallback = atLeast == 0 });

    /// <summary>
    /// An option with a value that must be given: <c>--name value</c>. A letter goes behind a line: <c>"name|n"</c>. One with a type like
    /// <c>int?</c> or <c>DateOnly?</c> may be left out, then the command gets null.
    /// </summary>
    public UiCommand<T1, T2, T3, T4, TNext> Option<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain()));

    /// <summary>An option with a value: <c>--count 3</c>, <c>--count=3</c>, <c>-n 3</c>. Without it the command gets the fallback.</summary>
    public UiCommand<T1, T2, T3, T4, TNext> Option<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>An option that may be given several times: <c>--tag a --tag b</c>.</summary>
    public UiCommand<T1, T2, T3, T4, TNext[]> Options<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext[]>(ParameterKind.Option, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Names with values: <c>--set color=red --set size=3</c>.</summary>
    public UiCommand<T1, T2, T3, T4, IReadOnlyDictionary<string, string>> Pairs(string name, StyledLine help) =>
        With(CommandLine.Pairs(name, help.Plain()));

    /// <summary>
    /// A switch: <c>--force</c>. <c>--no-force</c> switches it off. With the fallback <c>true</c> the help shows <c>--no-force</c>,
    /// so write there what happens without it.
    /// </summary>
    public UiCommand<T1, T2, T3, T4, bool> Flag(string name, StyledLine help, bool fallback = false) =>
        With(new Parameter<bool>(ParameterKind.Flag, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>Counts how often it was given: <c>-vvv</c> is 3.</summary>
    public UiCommand<T1, T2, T3, T4, int> Count(string name, StyledLine help) =>
        With(new Parameter<int>(ParameterKind.Count, name, help.Plain()) { HasFallback = true });

    /// <summary>Everything behind <c>--</c>, untouched. For the command line of another program.</summary>
    public UiCommand<T1, T2, T3, T4, string[]> Rest(string name, StyledLine help) =>
        With(new Parameter<string[]>(ParameterKind.Rest, name, help.Plain(), [], typeof(string), all => [.. all.Select(x => (string)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Several options that become one value. They get their own title in the help.</summary>
    public UiCommand<T1, T2, T3, T4, TNext> Group<TNext>(StyledLine title, Func<UiCommand, UiOptions<TNext>> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        string? before = Definition.NextParameterSection;
        Definition.NextParameterSection = title.Plain();
        UiOptions<TNext> options = build(new UiCommand(Definition));
        Definition.NextParameterSection = before;
        return new(Definition, _p1, _p2, _p3, _p4, new Parameter<TNext>(ParameterKind.Group, "", title.Plain()) { Compute = options.Make });
    }

    /// <summary>The value before must fulfill this. The message continues its name: <c>.Check(n => n > 0, "must be more than 0")</c>.</summary>
    public UiCommand<T1, T2, T3, T4> Check(Func<T4, bool> ok, StyledLine message)
    {
        if (_p4.Compute is null) _p4.Check(ok, message.Plain());
        else Definition.Need(v => ok(v.Get(_p4)), message.Plain());
        return this;
    }

    /// <summary>The value before must be from <paramref name="least"/> to <paramref name="most"/>.</summary>
    public UiCommand<T1, T2, T3, T4> Range(T4 least, T4 most)
    {
        if (_p4.Compute is null) _p4.Range(least, most);
        else Definition.Need(v => ValueText.IsBetween(v.Get(_p4), least, most), () => _p4.NotInRange(least, most, null));
        return this;
    }

    /// <summary>Reads the word before with your own function. A <see cref="FormatException"/> becomes a message for the user.</summary>
    public UiCommand<T1, T2, T3, T4> ParseWith(Func<string, T4> parse)
    {
        _p4.ParseWith(parse);
        return this;
    }

    /// <summary>The words that are allowed for the value before, and what each one means.</summary>
    public UiCommand<T1, T2, T3, T4> OneOf(IEnumerable<KeyValuePair<string, T4>> values)
    {
        var all = new Dictionary<string, T4>(values, StringComparer.OrdinalIgnoreCase);
        return ParseWith(word => all[word]).OneOf(() => all.Keys);
    }

    /// <summary>The option before may stand alone, and then has this value: <c>--port</c> or <c>--port=8080</c>.</summary>
    public UiCommand<T1, T2, T3, T4> Alone(T4 value)
    {
        _p4.Alone(value);
        return this;
    }

    /// <summary>Makes one value from these options, for <c>Group</c>.</summary>
    public UiOptions<TValue> As<TValue>(Func<T1, T2, T3, T4, TValue> make) => new(v => make(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4)));

    /// <summary>Several values must fit together. Wrong ones end with the message and exit code 2.</summary>
    public UiCommand<T1, T2, T3, T4> Need(Func<T1, T2, T3, T4, bool> ok, StyledLine message)
    {
        Definition.Need(v => ok(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4)), message.Plain());
        return this;
    }

    /// <summary>Runs before every command of this one, with the values of the options so far. The place for shared options.</summary>
    public UiCommand<T1, T2, T3, T4> Before(Action<T1, T2, T3, T4> work)
    {
        Definition.Before.Add(v => { work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4)); return default; });
        return this;
    }

    /// <summary>Runs before every command of this one, and is waited for.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws
    public UiCommand<T1, T2, T3, T4> Before(Func<T1, T2, T3, T4, Task> work)
    {
        Definition.Before.Add(async v => await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4)).ConfigureAwait(false));
        return this;
    }

    /// <summary>What the command does. The exit code is 0.</summary>
    public UiCommand<T1, T2, T3, T4> Do(Action<T1, T2, T3, T4> work) => Runs((v, _) => { work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4)); return new(0); });

    /// <summary>What the command does. The result is the exit code.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws: .Do(() => throw …)
    public UiCommand<T1, T2, T3, T4> Do(Func<T1, T2, T3, T4, int> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4))));

    /// <summary>What the command does, with <c>await</c>. The exit code is 0.</summary>
    public UiCommand<T1, T2, T3, T4> Do(Func<T1, T2, T3, T4, Task> work) => Runs(async (v, _) => { await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4)).ConfigureAwait(false); return 0; });

    /// <summary>What the command does, with <c>await</c>. The result is the exit code.</summary>
    public UiCommand<T1, T2, T3, T4> Do(Func<T1, T2, T3, T4, Task<int>> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4))));

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C.</summary>
    public UiCommand<T1, T2, T3, T4> Do(Func<T1, T2, T3, T4, CancellationToken, Task> work) => Runs(async (v, stop) => { await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), stop).ConfigureAwait(false); return 0; }, handlesCancel: true);

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C, the result is the exit code.</summary>
    [OverloadResolutionPriority(1)]
    public UiCommand<T1, T2, T3, T4> Do(Func<T1, T2, T3, T4, CancellationToken, Task<int>> work) => Runs((v, stop) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), stop)), handlesCancel: true);

    private UiCommand<T1, T2, T3, T4> Runs(Func<CommandValues, CancellationToken, ValueTask<int>> handler, bool handlesCancel = false)
    {
        Definition.Handler = handler;
        Definition.HandlesCancel = handlesCancel;
        return this;
    }
}

/// <summary>A command with 5 values. Every option and argument that you add becomes one more parameter of <c>Do</c>.</summary>
public sealed class UiCommand<T1, T2, T3, T4, T5> : UiCommandBase<UiCommand<T1, T2, T3, T4, T5>>
{
    private readonly Parameter<T1> _p1;
    private readonly Parameter<T2> _p2;
    private readonly Parameter<T3> _p3;
    private readonly Parameter<T4> _p4;
    private readonly Parameter<T5> _p5;

    internal UiCommand(CommandDefinition definition, Parameter<T1> p1, Parameter<T2> p2, Parameter<T3> p3, Parameter<T4> p4, Parameter<T5> p5)
        : base(definition)
    { _p1 = p1; _p2 = p2; _p3 = p3; _p4 = p4; _p5 = p5; }

    private UiCommand<T1, T2, T3, T4, T5, TNext> With<TNext>(Parameter<TNext> next)
    {
        Definition.Add(next);
        return new(Definition, _p1, _p2, _p3, _p4, _p5, next);
    }

    /// <summary>A word that must be given, by its position: <c>&lt;name&gt;</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, TNext> Argument<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain()));

    /// <summary>A word that may be left out.</summary>
    public UiCommand<T1, T2, T3, T4, T5, TNext> Argument<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>All words that are left.</summary>
    public UiCommand<T1, T2, T3, T4, T5, TNext[]> Arguments<TNext>(string name, StyledLine help, int atLeast = 0) =>
        With(new Parameter<TNext[]>(ParameterKind.Argument, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, AtLeast = atLeast, HasFallback = atLeast == 0 });

    /// <summary>
    /// An option with a value that must be given: <c>--name value</c>. A letter goes behind a line: <c>"name|n"</c>. One with a type like
    /// <c>int?</c> or <c>DateOnly?</c> may be left out, then the command gets null.
    /// </summary>
    public UiCommand<T1, T2, T3, T4, T5, TNext> Option<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain()));

    /// <summary>An option with a value: <c>--count 3</c>, <c>--count=3</c>, <c>-n 3</c>. Without it the command gets the fallback.</summary>
    public UiCommand<T1, T2, T3, T4, T5, TNext> Option<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>An option that may be given several times: <c>--tag a --tag b</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, TNext[]> Options<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext[]>(ParameterKind.Option, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Names with values: <c>--set color=red --set size=3</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, IReadOnlyDictionary<string, string>> Pairs(string name, StyledLine help) =>
        With(CommandLine.Pairs(name, help.Plain()));

    /// <summary>
    /// A switch: <c>--force</c>. <c>--no-force</c> switches it off. With the fallback <c>true</c> the help shows <c>--no-force</c>,
    /// so write there what happens without it.
    /// </summary>
    public UiCommand<T1, T2, T3, T4, T5, bool> Flag(string name, StyledLine help, bool fallback = false) =>
        With(new Parameter<bool>(ParameterKind.Flag, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>Counts how often it was given: <c>-vvv</c> is 3.</summary>
    public UiCommand<T1, T2, T3, T4, T5, int> Count(string name, StyledLine help) =>
        With(new Parameter<int>(ParameterKind.Count, name, help.Plain()) { HasFallback = true });

    /// <summary>Everything behind <c>--</c>, untouched. For the command line of another program.</summary>
    public UiCommand<T1, T2, T3, T4, T5, string[]> Rest(string name, StyledLine help) =>
        With(new Parameter<string[]>(ParameterKind.Rest, name, help.Plain(), [], typeof(string), all => [.. all.Select(x => (string)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Several options that become one value. They get their own title in the help.</summary>
    public UiCommand<T1, T2, T3, T4, T5, TNext> Group<TNext>(StyledLine title, Func<UiCommand, UiOptions<TNext>> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        string? before = Definition.NextParameterSection;
        Definition.NextParameterSection = title.Plain();
        UiOptions<TNext> options = build(new UiCommand(Definition));
        Definition.NextParameterSection = before;
        return new(Definition, _p1, _p2, _p3, _p4, _p5, new Parameter<TNext>(ParameterKind.Group, "", title.Plain()) { Compute = options.Make });
    }

    /// <summary>The value before must fulfill this. The message continues its name: <c>.Check(n => n > 0, "must be more than 0")</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5> Check(Func<T5, bool> ok, StyledLine message)
    {
        if (_p5.Compute is null) _p5.Check(ok, message.Plain());
        else Definition.Need(v => ok(v.Get(_p5)), message.Plain());
        return this;
    }

    /// <summary>The value before must be from <paramref name="least"/> to <paramref name="most"/>.</summary>
    public UiCommand<T1, T2, T3, T4, T5> Range(T5 least, T5 most)
    {
        if (_p5.Compute is null) _p5.Range(least, most);
        else Definition.Need(v => ValueText.IsBetween(v.Get(_p5), least, most), () => _p5.NotInRange(least, most, null));
        return this;
    }

    /// <summary>Reads the word before with your own function. A <see cref="FormatException"/> becomes a message for the user.</summary>
    public UiCommand<T1, T2, T3, T4, T5> ParseWith(Func<string, T5> parse)
    {
        _p5.ParseWith(parse);
        return this;
    }

    /// <summary>The words that are allowed for the value before, and what each one means.</summary>
    public UiCommand<T1, T2, T3, T4, T5> OneOf(IEnumerable<KeyValuePair<string, T5>> values)
    {
        var all = new Dictionary<string, T5>(values, StringComparer.OrdinalIgnoreCase);
        return ParseWith(word => all[word]).OneOf(() => all.Keys);
    }

    /// <summary>The option before may stand alone, and then has this value: <c>--port</c> or <c>--port=8080</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5> Alone(T5 value)
    {
        _p5.Alone(value);
        return this;
    }

    /// <summary>Makes one value from these options, for <c>Group</c>.</summary>
    public UiOptions<TValue> As<TValue>(Func<T1, T2, T3, T4, T5, TValue> make) => new(v => make(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5)));

    /// <summary>Several values must fit together. Wrong ones end with the message and exit code 2.</summary>
    public UiCommand<T1, T2, T3, T4, T5> Need(Func<T1, T2, T3, T4, T5, bool> ok, StyledLine message)
    {
        Definition.Need(v => ok(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5)), message.Plain());
        return this;
    }

    /// <summary>Runs before every command of this one, with the values of the options so far. The place for shared options.</summary>
    public UiCommand<T1, T2, T3, T4, T5> Before(Action<T1, T2, T3, T4, T5> work)
    {
        Definition.Before.Add(v => { work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5)); return default; });
        return this;
    }

    /// <summary>Runs before every command of this one, and is waited for.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws
    public UiCommand<T1, T2, T3, T4, T5> Before(Func<T1, T2, T3, T4, T5, Task> work)
    {
        Definition.Before.Add(async v => await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5)).ConfigureAwait(false));
        return this;
    }

    /// <summary>What the command does. The exit code is 0.</summary>
    public UiCommand<T1, T2, T3, T4, T5> Do(Action<T1, T2, T3, T4, T5> work) => Runs((v, _) => { work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5)); return new(0); });

    /// <summary>What the command does. The result is the exit code.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws: .Do(() => throw …)
    public UiCommand<T1, T2, T3, T4, T5> Do(Func<T1, T2, T3, T4, T5, int> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5))));

    /// <summary>What the command does, with <c>await</c>. The exit code is 0.</summary>
    public UiCommand<T1, T2, T3, T4, T5> Do(Func<T1, T2, T3, T4, T5, Task> work) => Runs(async (v, _) => { await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5)).ConfigureAwait(false); return 0; });

    /// <summary>What the command does, with <c>await</c>. The result is the exit code.</summary>
    public UiCommand<T1, T2, T3, T4, T5> Do(Func<T1, T2, T3, T4, T5, Task<int>> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5))));

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C.</summary>
    public UiCommand<T1, T2, T3, T4, T5> Do(Func<T1, T2, T3, T4, T5, CancellationToken, Task> work) => Runs(async (v, stop) => { await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), stop).ConfigureAwait(false); return 0; }, handlesCancel: true);

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C, the result is the exit code.</summary>
    [OverloadResolutionPriority(1)]
    public UiCommand<T1, T2, T3, T4, T5> Do(Func<T1, T2, T3, T4, T5, CancellationToken, Task<int>> work) => Runs((v, stop) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), stop)), handlesCancel: true);

    private UiCommand<T1, T2, T3, T4, T5> Runs(Func<CommandValues, CancellationToken, ValueTask<int>> handler, bool handlesCancel = false)
    {
        Definition.Handler = handler;
        Definition.HandlesCancel = handlesCancel;
        return this;
    }
}

/// <summary>A command with 6 values. Every option and argument that you add becomes one more parameter of <c>Do</c>.</summary>
public sealed class UiCommand<T1, T2, T3, T4, T5, T6> : UiCommandBase<UiCommand<T1, T2, T3, T4, T5, T6>>
{
    private readonly Parameter<T1> _p1;
    private readonly Parameter<T2> _p2;
    private readonly Parameter<T3> _p3;
    private readonly Parameter<T4> _p4;
    private readonly Parameter<T5> _p5;
    private readonly Parameter<T6> _p6;

    internal UiCommand(CommandDefinition definition, Parameter<T1> p1, Parameter<T2> p2, Parameter<T3> p3, Parameter<T4> p4, Parameter<T5> p5, Parameter<T6> p6)
        : base(definition)
    { _p1 = p1; _p2 = p2; _p3 = p3; _p4 = p4; _p5 = p5; _p6 = p6; }

    private UiCommand<T1, T2, T3, T4, T5, T6, TNext> With<TNext>(Parameter<TNext> next)
    {
        Definition.Add(next);
        return new(Definition, _p1, _p2, _p3, _p4, _p5, _p6, next);
    }

    /// <summary>A word that must be given, by its position: <c>&lt;name&gt;</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, TNext> Argument<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain()));

    /// <summary>A word that may be left out.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, TNext> Argument<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>All words that are left.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, TNext[]> Arguments<TNext>(string name, StyledLine help, int atLeast = 0) =>
        With(new Parameter<TNext[]>(ParameterKind.Argument, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, AtLeast = atLeast, HasFallback = atLeast == 0 });

    /// <summary>
    /// An option with a value that must be given: <c>--name value</c>. A letter goes behind a line: <c>"name|n"</c>. One with a type like
    /// <c>int?</c> or <c>DateOnly?</c> may be left out, then the command gets null.
    /// </summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, TNext> Option<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain()));

    /// <summary>An option with a value: <c>--count 3</c>, <c>--count=3</c>, <c>-n 3</c>. Without it the command gets the fallback.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, TNext> Option<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>An option that may be given several times: <c>--tag a --tag b</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, TNext[]> Options<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext[]>(ParameterKind.Option, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Names with values: <c>--set color=red --set size=3</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, IReadOnlyDictionary<string, string>> Pairs(string name, StyledLine help) =>
        With(CommandLine.Pairs(name, help.Plain()));

    /// <summary>
    /// A switch: <c>--force</c>. <c>--no-force</c> switches it off. With the fallback <c>true</c> the help shows <c>--no-force</c>,
    /// so write there what happens without it.
    /// </summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, bool> Flag(string name, StyledLine help, bool fallback = false) =>
        With(new Parameter<bool>(ParameterKind.Flag, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>Counts how often it was given: <c>-vvv</c> is 3.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, int> Count(string name, StyledLine help) =>
        With(new Parameter<int>(ParameterKind.Count, name, help.Plain()) { HasFallback = true });

    /// <summary>Everything behind <c>--</c>, untouched. For the command line of another program.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, string[]> Rest(string name, StyledLine help) =>
        With(new Parameter<string[]>(ParameterKind.Rest, name, help.Plain(), [], typeof(string), all => [.. all.Select(x => (string)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Several options that become one value. They get their own title in the help.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, TNext> Group<TNext>(StyledLine title, Func<UiCommand, UiOptions<TNext>> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        string? before = Definition.NextParameterSection;
        Definition.NextParameterSection = title.Plain();
        UiOptions<TNext> options = build(new UiCommand(Definition));
        Definition.NextParameterSection = before;
        return new(Definition, _p1, _p2, _p3, _p4, _p5, _p6, new Parameter<TNext>(ParameterKind.Group, "", title.Plain()) { Compute = options.Make });
    }

    /// <summary>The value before must fulfill this. The message continues its name: <c>.Check(n => n > 0, "must be more than 0")</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6> Check(Func<T6, bool> ok, StyledLine message)
    {
        if (_p6.Compute is null) _p6.Check(ok, message.Plain());
        else Definition.Need(v => ok(v.Get(_p6)), message.Plain());
        return this;
    }

    /// <summary>The value before must be from <paramref name="least"/> to <paramref name="most"/>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6> Range(T6 least, T6 most)
    {
        if (_p6.Compute is null) _p6.Range(least, most);
        else Definition.Need(v => ValueText.IsBetween(v.Get(_p6), least, most), () => _p6.NotInRange(least, most, null));
        return this;
    }

    /// <summary>Reads the word before with your own function. A <see cref="FormatException"/> becomes a message for the user.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6> ParseWith(Func<string, T6> parse)
    {
        _p6.ParseWith(parse);
        return this;
    }

    /// <summary>The words that are allowed for the value before, and what each one means.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6> OneOf(IEnumerable<KeyValuePair<string, T6>> values)
    {
        var all = new Dictionary<string, T6>(values, StringComparer.OrdinalIgnoreCase);
        return ParseWith(word => all[word]).OneOf(() => all.Keys);
    }

    /// <summary>The option before may stand alone, and then has this value: <c>--port</c> or <c>--port=8080</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6> Alone(T6 value)
    {
        _p6.Alone(value);
        return this;
    }

    /// <summary>Makes one value from these options, for <c>Group</c>.</summary>
    public UiOptions<TValue> As<TValue>(Func<T1, T2, T3, T4, T5, T6, TValue> make) => new(v => make(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6)));

    /// <summary>Several values must fit together. Wrong ones end with the message and exit code 2.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6> Need(Func<T1, T2, T3, T4, T5, T6, bool> ok, StyledLine message)
    {
        Definition.Need(v => ok(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6)), message.Plain());
        return this;
    }

    /// <summary>Runs before every command of this one, with the values of the options so far. The place for shared options.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6> Before(Action<T1, T2, T3, T4, T5, T6> work)
    {
        Definition.Before.Add(v => { work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6)); return default; });
        return this;
    }

    /// <summary>Runs before every command of this one, and is waited for.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws
    public UiCommand<T1, T2, T3, T4, T5, T6> Before(Func<T1, T2, T3, T4, T5, T6, Task> work)
    {
        Definition.Before.Add(async v => await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6)).ConfigureAwait(false));
        return this;
    }

    /// <summary>What the command does. The exit code is 0.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6> Do(Action<T1, T2, T3, T4, T5, T6> work) => Runs((v, _) => { work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6)); return new(0); });

    /// <summary>What the command does. The result is the exit code.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws: .Do(() => throw …)
    public UiCommand<T1, T2, T3, T4, T5, T6> Do(Func<T1, T2, T3, T4, T5, T6, int> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6))));

    /// <summary>What the command does, with <c>await</c>. The exit code is 0.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6> Do(Func<T1, T2, T3, T4, T5, T6, Task> work) => Runs(async (v, _) => { await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6)).ConfigureAwait(false); return 0; });

    /// <summary>What the command does, with <c>await</c>. The result is the exit code.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6> Do(Func<T1, T2, T3, T4, T5, T6, Task<int>> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6))));

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6> Do(Func<T1, T2, T3, T4, T5, T6, CancellationToken, Task> work) => Runs(async (v, stop) => { await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), stop).ConfigureAwait(false); return 0; }, handlesCancel: true);

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C, the result is the exit code.</summary>
    [OverloadResolutionPriority(1)]
    public UiCommand<T1, T2, T3, T4, T5, T6> Do(Func<T1, T2, T3, T4, T5, T6, CancellationToken, Task<int>> work) => Runs((v, stop) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), stop)), handlesCancel: true);

    private UiCommand<T1, T2, T3, T4, T5, T6> Runs(Func<CommandValues, CancellationToken, ValueTask<int>> handler, bool handlesCancel = false)
    {
        Definition.Handler = handler;
        Definition.HandlesCancel = handlesCancel;
        return this;
    }
}

/// <summary>A command with 7 values. Every option and argument that you add becomes one more parameter of <c>Do</c>.</summary>
public sealed class UiCommand<T1, T2, T3, T4, T5, T6, T7> : UiCommandBase<UiCommand<T1, T2, T3, T4, T5, T6, T7>>
{
    private readonly Parameter<T1> _p1;
    private readonly Parameter<T2> _p2;
    private readonly Parameter<T3> _p3;
    private readonly Parameter<T4> _p4;
    private readonly Parameter<T5> _p5;
    private readonly Parameter<T6> _p6;
    private readonly Parameter<T7> _p7;

    internal UiCommand(CommandDefinition definition, Parameter<T1> p1, Parameter<T2> p2, Parameter<T3> p3, Parameter<T4> p4, Parameter<T5> p5, Parameter<T6> p6, Parameter<T7> p7)
        : base(definition)
    { _p1 = p1; _p2 = p2; _p3 = p3; _p4 = p4; _p5 = p5; _p6 = p6; _p7 = p7; }

    private UiCommand<T1, T2, T3, T4, T5, T6, T7, TNext> With<TNext>(Parameter<TNext> next)
    {
        Definition.Add(next);
        return new(Definition, _p1, _p2, _p3, _p4, _p5, _p6, _p7, next);
    }

    /// <summary>A word that must be given, by its position: <c>&lt;name&gt;</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, TNext> Argument<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain()));

    /// <summary>A word that may be left out.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, TNext> Argument<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>All words that are left.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, TNext[]> Arguments<TNext>(string name, StyledLine help, int atLeast = 0) =>
        With(new Parameter<TNext[]>(ParameterKind.Argument, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, AtLeast = atLeast, HasFallback = atLeast == 0 });

    /// <summary>
    /// An option with a value that must be given: <c>--name value</c>. A letter goes behind a line: <c>"name|n"</c>. One with a type like
    /// <c>int?</c> or <c>DateOnly?</c> may be left out, then the command gets null.
    /// </summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, TNext> Option<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain()));

    /// <summary>An option with a value: <c>--count 3</c>, <c>--count=3</c>, <c>-n 3</c>. Without it the command gets the fallback.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, TNext> Option<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>An option that may be given several times: <c>--tag a --tag b</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, TNext[]> Options<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext[]>(ParameterKind.Option, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Names with values: <c>--set color=red --set size=3</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, IReadOnlyDictionary<string, string>> Pairs(string name, StyledLine help) =>
        With(CommandLine.Pairs(name, help.Plain()));

    /// <summary>
    /// A switch: <c>--force</c>. <c>--no-force</c> switches it off. With the fallback <c>true</c> the help shows <c>--no-force</c>,
    /// so write there what happens without it.
    /// </summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, bool> Flag(string name, StyledLine help, bool fallback = false) =>
        With(new Parameter<bool>(ParameterKind.Flag, name, help.Plain(), fallback) { HasFallback = true });

    /// <summary>Counts how often it was given: <c>-vvv</c> is 3.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, int> Count(string name, StyledLine help) =>
        With(new Parameter<int>(ParameterKind.Count, name, help.Plain()) { HasFallback = true });

    /// <summary>Everything behind <c>--</c>, untouched. For the command line of another program.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, string[]> Rest(string name, StyledLine help) =>
        With(new Parameter<string[]>(ParameterKind.Rest, name, help.Plain(), [], typeof(string), all => [.. all.Select(x => (string)x!)]) { IsMany = true, HasFallback = true });

    /// <summary>Several options that become one value. They get their own title in the help.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, TNext> Group<TNext>(StyledLine title, Func<UiCommand, UiOptions<TNext>> build)
    {
        ArgumentNullException.ThrowIfNull(build);
        string? before = Definition.NextParameterSection;
        Definition.NextParameterSection = title.Plain();
        UiOptions<TNext> options = build(new UiCommand(Definition));
        Definition.NextParameterSection = before;
        return new(Definition, _p1, _p2, _p3, _p4, _p5, _p6, _p7, new Parameter<TNext>(ParameterKind.Group, "", title.Plain()) { Compute = options.Make });
    }

    /// <summary>The value before must fulfill this. The message continues its name: <c>.Check(n => n > 0, "must be more than 0")</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> Check(Func<T7, bool> ok, StyledLine message)
    {
        if (_p7.Compute is null) _p7.Check(ok, message.Plain());
        else Definition.Need(v => ok(v.Get(_p7)), message.Plain());
        return this;
    }

    /// <summary>The value before must be from <paramref name="least"/> to <paramref name="most"/>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> Range(T7 least, T7 most)
    {
        if (_p7.Compute is null) _p7.Range(least, most);
        else Definition.Need(v => ValueText.IsBetween(v.Get(_p7), least, most), () => _p7.NotInRange(least, most, null));
        return this;
    }

    /// <summary>Reads the word before with your own function. A <see cref="FormatException"/> becomes a message for the user.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> ParseWith(Func<string, T7> parse)
    {
        _p7.ParseWith(parse);
        return this;
    }

    /// <summary>The words that are allowed for the value before, and what each one means.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> OneOf(IEnumerable<KeyValuePair<string, T7>> values)
    {
        var all = new Dictionary<string, T7>(values, StringComparer.OrdinalIgnoreCase);
        return ParseWith(word => all[word]).OneOf(() => all.Keys);
    }

    /// <summary>The option before may stand alone, and then has this value: <c>--port</c> or <c>--port=8080</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> Alone(T7 value)
    {
        _p7.Alone(value);
        return this;
    }

    /// <summary>Makes one value from these options, for <c>Group</c>.</summary>
    public UiOptions<TValue> As<TValue>(Func<T1, T2, T3, T4, T5, T6, T7, TValue> make) => new(v => make(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7)));

    /// <summary>Several values must fit together. Wrong ones end with the message and exit code 2.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> Need(Func<T1, T2, T3, T4, T5, T6, T7, bool> ok, StyledLine message)
    {
        Definition.Need(v => ok(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7)), message.Plain());
        return this;
    }

    /// <summary>Runs before every command of this one, with the values of the options so far. The place for shared options.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> Before(Action<T1, T2, T3, T4, T5, T6, T7> work)
    {
        Definition.Before.Add(v => { work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7)); return default; });
        return this;
    }

    /// <summary>Runs before every command of this one, and is waited for.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> Before(Func<T1, T2, T3, T4, T5, T6, T7, Task> work)
    {
        Definition.Before.Add(async v => await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7)).ConfigureAwait(false));
        return this;
    }

    /// <summary>What the command does. The exit code is 0.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> Do(Action<T1, T2, T3, T4, T5, T6, T7> work) => Runs((v, _) => { work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7)); return new(0); });

    /// <summary>What the command does. The result is the exit code.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws: .Do(() => throw …)
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> Do(Func<T1, T2, T3, T4, T5, T6, T7, int> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7))));

    /// <summary>What the command does, with <c>await</c>. The exit code is 0.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> Do(Func<T1, T2, T3, T4, T5, T6, T7, Task> work) => Runs(async (v, _) => { await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7)).ConfigureAwait(false); return 0; });

    /// <summary>What the command does, with <c>await</c>. The result is the exit code.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> Do(Func<T1, T2, T3, T4, T5, T6, T7, Task<int>> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7))));

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> Do(Func<T1, T2, T3, T4, T5, T6, T7, CancellationToken, Task> work) => Runs(async (v, stop) => { await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7), stop).ConfigureAwait(false); return 0; }, handlesCancel: true);

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C, the result is the exit code.</summary>
    [OverloadResolutionPriority(1)]
    public UiCommand<T1, T2, T3, T4, T5, T6, T7> Do(Func<T1, T2, T3, T4, T5, T6, T7, CancellationToken, Task<int>> work) => Runs((v, stop) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7), stop)), handlesCancel: true);

    private UiCommand<T1, T2, T3, T4, T5, T6, T7> Runs(Func<CommandValues, CancellationToken, ValueTask<int>> handler, bool handlesCancel = false)
    {
        Definition.Handler = handler;
        Definition.HandlesCancel = handlesCancel;
        return this;
    }
}

/// <summary>A command with 8 values. Every option and argument that you add becomes one more parameter of <c>Do</c>.</summary>
public sealed class UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> : UiCommandBase<UiCommand<T1, T2, T3, T4, T5, T6, T7, T8>>
{
    private readonly Parameter<T1> _p1;
    private readonly Parameter<T2> _p2;
    private readonly Parameter<T3> _p3;
    private readonly Parameter<T4> _p4;
    private readonly Parameter<T5> _p5;
    private readonly Parameter<T6> _p6;
    private readonly Parameter<T7> _p7;
    private readonly Parameter<T8> _p8;

    internal UiCommand(CommandDefinition definition, Parameter<T1> p1, Parameter<T2> p2, Parameter<T3> p3, Parameter<T4> p4, Parameter<T5> p5, Parameter<T6> p6, Parameter<T7> p7, Parameter<T8> p8)
        : base(definition)
    { _p1 = p1; _p2 = p2; _p3 = p3; _p4 = p4; _p5 = p5; _p6 = p6; _p7 = p7; _p8 = p8; }

    /// <summary>The value before must fulfill this. The message continues its name: <c>.Check(n => n > 0, "must be more than 0")</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> Check(Func<T8, bool> ok, StyledLine message)
    {
        if (_p8.Compute is null) _p8.Check(ok, message.Plain());
        else Definition.Need(v => ok(v.Get(_p8)), message.Plain());
        return this;
    }

    /// <summary>The value before must be from <paramref name="least"/> to <paramref name="most"/>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> Range(T8 least, T8 most)
    {
        if (_p8.Compute is null) _p8.Range(least, most);
        else Definition.Need(v => ValueText.IsBetween(v.Get(_p8), least, most), () => _p8.NotInRange(least, most, null));
        return this;
    }

    /// <summary>Reads the word before with your own function. A <see cref="FormatException"/> becomes a message for the user.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> ParseWith(Func<string, T8> parse)
    {
        _p8.ParseWith(parse);
        return this;
    }

    /// <summary>The words that are allowed for the value before, and what each one means.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> OneOf(IEnumerable<KeyValuePair<string, T8>> values)
    {
        var all = new Dictionary<string, T8>(values, StringComparer.OrdinalIgnoreCase);
        return ParseWith(word => all[word]).OneOf(() => all.Keys);
    }

    /// <summary>The option before may stand alone, and then has this value: <c>--port</c> or <c>--port=8080</c>.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> Alone(T8 value)
    {
        _p8.Alone(value);
        return this;
    }

    /// <summary>Makes one value from these options, for <c>Group</c>.</summary>
    public UiOptions<TValue> As<TValue>(Func<T1, T2, T3, T4, T5, T6, T7, T8, TValue> make) => new(v => make(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7), v.Get(_p8)));

    /// <summary>Several values must fit together. Wrong ones end with the message and exit code 2.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> Need(Func<T1, T2, T3, T4, T5, T6, T7, T8, bool> ok, StyledLine message)
    {
        Definition.Need(v => ok(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7), v.Get(_p8)), message.Plain());
        return this;
    }

    /// <summary>Runs before every command of this one, with the values of the options so far. The place for shared options.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> Before(Action<T1, T2, T3, T4, T5, T6, T7, T8> work)
    {
        Definition.Before.Add(v => { work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7), v.Get(_p8)); return default; });
        return this;
    }

    /// <summary>Runs before every command of this one, and is waited for.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> Before(Func<T1, T2, T3, T4, T5, T6, T7, T8, Task> work)
    {
        Definition.Before.Add(async v => await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7), v.Get(_p8)).ConfigureAwait(false));
        return this;
    }

    /// <summary>What the command does. The exit code is 0.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> Do(Action<T1, T2, T3, T4, T5, T6, T7, T8> work) => Runs((v, _) => { work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7), v.Get(_p8)); return new(0); });

    /// <summary>What the command does. The result is the exit code.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws: .Do(() => throw …)
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> Do(Func<T1, T2, T3, T4, T5, T6, T7, T8, int> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7), v.Get(_p8))));

    /// <summary>What the command does, with <c>await</c>. The exit code is 0.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> Do(Func<T1, T2, T3, T4, T5, T6, T7, T8, Task> work) => Runs(async (v, _) => { await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7), v.Get(_p8)).ConfigureAwait(false); return 0; });

    /// <summary>What the command does, with <c>await</c>. The result is the exit code.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> Do(Func<T1, T2, T3, T4, T5, T6, T7, T8, Task<int>> work) => Runs((v, _) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7), v.Get(_p8))));

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C.</summary>
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> Do(Func<T1, T2, T3, T4, T5, T6, T7, T8, CancellationToken, Task> work) => Runs(async (v, stop) => { await work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7), v.Get(_p8), stop).ConfigureAwait(false); return 0; }, handlesCancel: true);

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C, the result is the exit code.</summary>
    [OverloadResolutionPriority(1)]
    public UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> Do(Func<T1, T2, T3, T4, T5, T6, T7, T8, CancellationToken, Task<int>> work) => Runs((v, stop) => new(work(v.Get(_p1), v.Get(_p2), v.Get(_p3), v.Get(_p4), v.Get(_p5), v.Get(_p6), v.Get(_p7), v.Get(_p8), stop)), handlesCancel: true);

    private UiCommand<T1, T2, T3, T4, T5, T6, T7, T8> Runs(Func<CommandValues, CancellationToken, ValueTask<int>> handler, bool handlesCancel = false)
    {
        Definition.Handler = handler;
        Definition.HandlesCancel = handlesCancel;
        return this;
    }
}
