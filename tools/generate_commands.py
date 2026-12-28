#!/usr/bin/env python3
"""Writes src/Consolette/App/UiCommand.cs: the same command with zero to eight typed values.

    python3 tools/generate_commands.py

C# has no lists of types, so every number of values needs its own class. Change this file, not the result.
"""
import pathlib

MOST = 8
out = ["""// Written by tools/generate_commands.py. Change that file, not this one.
using System.Runtime.CompilerServices;

namespace Consolette;
"""]


def generic(n):
    return "<" + ", ".join(f"T{i}" for i in range(1, n + 1)) + ">" if n else ""


for n in range(MOST + 1):
    this = "UiCommand" + generic(n)
    types = ", ".join(f"T{i}" for i in range(1, n + 1))
    names = [f"p{i}" for i in range(1, n + 1)]
    fields = "".join(f"    private readonly Parameter<T{i}> _p{i};\n" for i in range(1, n + 1))
    parameters = "".join(f", Parameter<T{i}> p{i}" for i in range(1, n + 1))
    sets = " ".join(f"_p{i} = p{i};" for i in range(1, n + 1))
    values = ", ".join(f"v.Get(_p{i})" for i in range(1, n + 1))
    f_int = f"Func<{types}, int>" if n else "Func<int>"
    f_task = f"Func<{types}, Task>" if n else "Func<Task>"
    f_taskint = f"Func<{types}, Task<int>>" if n else "Func<Task<int>>"
    f_stop = f"Func<{types}, CancellationToken, Task>" if n else "Func<CancellationToken, Task>"
    f_stopint = f"Func<{types}, CancellationToken, Task<int>>" if n else "Func<CancellationToken, Task<int>>"
    f_bool = f"Func<{types}, bool>" if n else "Func<bool>"
    action = f"Action<{types}>" if n else "Action"
    stop = f"{values}, stop" if n else "stop"
    what = {0: "A command without values yet", 1: "A command with one value"}.get(n, f"A command with {n} values")

    out.append(f"""
/// <summary>{what}. Every option and argument that you add becomes one more parameter of <c>Do</c>.</summary>
public sealed class {this} : UiCommandBase<{this}>
{{
{fields}{chr(10) if n else ''}    internal UiCommand(CommandDefinition definition{parameters})
        : base(definition)
    {{{(' ' + sets + ' ') if n else ' '}}}
""")

    if n < MOST:
        next_ = "UiCommand" + ("<" + (types + ", " if n else "") + "TNext>")
        fixed = lambda t: "UiCommand<" + (types + ", " if n else "") + t + ">"
        have = "".join(f"_p{i}, " for i in range(1, n + 1))
        out.append(f"""
    private {next_} With<TNext>(Parameter<TNext> next)
    {{
        Definition.Add(next);
        return new(Definition, {have}next);
    }}

    /// <summary>A word that must be given, by its position: <c>&lt;name&gt;</c>.</summary>
    public {next_} Argument<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain()));

    /// <summary>A word that may be left out.</summary>
    public {next_} Argument<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Argument, name, help.Plain(), fallback) {{ HasFallback = true }});

    /// <summary>All words that are left.</summary>
    public {fixed('TNext[]')} Arguments<TNext>(string name, StyledLine help, int atLeast = 0) =>
        With(new Parameter<TNext[]>(ParameterKind.Argument, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) {{ IsMany = true, AtLeast = atLeast, HasFallback = atLeast == 0 }});

    /// <summary>
    /// An option with a value that must be given: <c>--name value</c>. A letter goes behind a line: <c>"name|n"</c>. One with a type like
    /// <c>int?</c> or <c>DateOnly?</c> may be left out, then the command gets null.
    /// </summary>
    public {next_} Option<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain()));

    /// <summary>An option with a value: <c>--count 3</c>, <c>--count=3</c>, <c>-n 3</c>. Without it the command gets the fallback.</summary>
    public {next_} Option<TNext>(string name, StyledLine help, TNext fallback) =>
        With(new Parameter<TNext>(ParameterKind.Option, name, help.Plain(), fallback) {{ HasFallback = true }});

    /// <summary>An option that may be given several times: <c>--tag a --tag b</c>.</summary>
    public {fixed('TNext[]')} Options<TNext>(string name, StyledLine help) =>
        With(new Parameter<TNext[]>(ParameterKind.Option, name, help.Plain(), [], typeof(TNext), all => [.. all.Select(x => (TNext)x!)]) {{ IsMany = true, HasFallback = true }});

    /// <summary>Names with values: <c>--set color=red --set size=3</c>.</summary>
    public {fixed('IReadOnlyDictionary<string, string>')} Pairs(string name, StyledLine help) =>
        With(CommandLine.Pairs(name, help.Plain()));

    /// <summary>
    /// A switch: <c>--force</c>. <c>--no-force</c> switches it off. With the fallback <c>true</c> the help shows <c>--no-force</c>,
    /// so write there what happens without it.
    /// </summary>
    public {fixed('bool')} Flag(string name, StyledLine help, bool fallback = false) =>
        With(new Parameter<bool>(ParameterKind.Flag, name, help.Plain(), fallback) {{ HasFallback = true }});

    /// <summary>Counts how often it was given: <c>-vvv</c> is 3.</summary>
    public {fixed('int')} Count(string name, StyledLine help) =>
        With(new Parameter<int>(ParameterKind.Count, name, help.Plain()) {{ HasFallback = true }});

    /// <summary>Everything behind <c>--</c>, untouched. For the command line of another program.</summary>
    public {fixed('string[]')} Rest(string name, StyledLine help) =>
        With(new Parameter<string[]>(ParameterKind.Rest, name, help.Plain(), [], typeof(string), all => [.. all.Select(x => (string)x!)]) {{ IsMany = true, HasFallback = true }});

    /// <summary>Several options that become one value. They get their own title in the help.</summary>
    public {next_} Group<TNext>(StyledLine title, Func<UiCommand, UiOptions<TNext>> build)
    {{
        ArgumentNullException.ThrowIfNull(build);
        string? before = Definition.NextParameterSection;
        Definition.NextParameterSection = title.Plain();
        UiOptions<TNext> options = build(new UiCommand(Definition));
        Definition.NextParameterSection = before;
        return new(Definition, {have}new Parameter<TNext>(ParameterKind.Group, "", title.Plain()) {{ Compute = options.Make }});
    }}
""")

    if n:
        out.append(f"""
    /// <summary>The value before must fulfill this. The message continues its name: <c>.Check(n => n > 0, "must be more than 0")</c>.</summary>
    public {this} Check(Func<T{n}, bool> ok, StyledLine message)
    {{
        if (_p{n}.Compute is null) _p{n}.Check(ok, message.Plain());
        else Definition.Need(v => ok(v.Get(_p{n})), message.Plain());
        return this;
    }}

    /// <summary>The value before must be from <paramref name="least"/> to <paramref name="most"/>.</summary>
    public {this} Range(T{n} least, T{n} most)
    {{
        if (_p{n}.Compute is null) _p{n}.Range(least, most);
        else Definition.Need(v => ValueText.IsBetween(v.Get(_p{n}), least, most), () => _p{n}.NotInRange(least, most, null));
        return this;
    }}

    /// <summary>Reads the word before with your own function. A <see cref="FormatException"/> becomes a message for the user.</summary>
    public {this} ParseWith(Func<string, T{n}> parse)
    {{
        _p{n}.ParseWith(parse);
        return this;
    }}

    /// <summary>The words that are allowed for the value before, and what each one means.</summary>
    public {this} OneOf(IEnumerable<KeyValuePair<string, T{n}>> values)
    {{
        var all = new Dictionary<string, T{n}>(values, StringComparer.OrdinalIgnoreCase);
        return ParseWith(word => all[word]).OneOf(() => all.Keys);
    }}

    /// <summary>The option before may stand alone, and then has this value: <c>--port</c> or <c>--port=8080</c>.</summary>
    public {this} Alone(T{n} value)
    {{
        _p{n}.Alone(value);
        return this;
    }}

    /// <summary>Makes one value from these options, for <c>Group</c>.</summary>
    public UiOptions<TValue> As<TValue>(Func<{types}, TValue> make) => new(v => make({values}));

    /// <summary>Several values must fit together. Wrong ones end with the message and exit code 2.</summary>
    public {this} Need({f_bool} ok, StyledLine message)
    {{
        Definition.Need(v => ok({values}), message.Plain());
        return this;
    }}
""")

    out.append(f"""
    /// <summary>Runs before every command of this one, with the values of the options so far. The place for shared options.</summary>
    public {this} Before({action} work)
    {{
        Definition.Before.Add(v => {{ work({values}); return default; }});
        return this;
    }}

    /// <summary>Runs before every command of this one, and is waited for.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws
    public {this} Before({f_task} work)
    {{
        Definition.Before.Add(async v => await work({values}).ConfigureAwait(false));
        return this;
    }}

    /// <summary>What the command does. The exit code is 0.</summary>
    public {this} Do({action} work) => Runs((v, _) => {{ work({values}); return new(0); }});

    /// <summary>What the command does. The result is the exit code.</summary>
    [OverloadResolutionPriority(1)] // for a function that only throws: .Do(() => throw …)
    public {this} Do({f_int} work) => Runs((v, _) => new(work({values})));

    /// <summary>What the command does, with <c>await</c>. The exit code is 0.</summary>
    public {this} Do({f_task} work) => Runs(async (v, _) => {{ await work({values}).ConfigureAwait(false); return 0; }});

    /// <summary>What the command does, with <c>await</c>. The result is the exit code.</summary>
    public {this} Do({f_taskint} work) => Runs((v, _) => new(work({values})));

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C.</summary>
    public {this} Do({f_stop} work) => Runs(async (v, stop) => {{ await work({stop}).ConfigureAwait(false); return 0; }}, handlesCancel: true);

    /// <summary>What the command does. The last parameter tells when somebody pressed Ctrl+C, the result is the exit code.</summary>
    [OverloadResolutionPriority(1)]
    public {this} Do({f_stopint} work) => Runs((v, stop) => new(work({stop})), handlesCancel: true);

    private {this} Runs(Func<CommandValues, CancellationToken, ValueTask<int>> handler, bool handlesCancel = false)
    {{
        Definition.Handler = handler;
        Definition.HandlesCancel = handlesCancel;
        return this;
    }}
}}
""")

target = pathlib.Path(__file__).resolve().parent.parent / "src/Consolette/App/UiCommand.cs"
target.write_text("".join(out))
print(f"{target.name}: {len(''.join(out).splitlines())} lines")
