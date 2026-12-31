using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Consolette.Rendering;

/// <summary>What a terminal can know about the program that runs in it.</summary>
internal enum ProgramState : byte
{
    /// <summary>Nothing.</summary>
    None,

    /// <summary>It rests: its work was stopped, or it is ready for the next command.</summary>
    Idle,

    /// <summary>It works.</summary>
    Working,

    /// <summary>It goes on only when somebody answers.</summary>
    Blocked,

    /// <summary>It has finished its work.</summary>
    Done,

    /// <summary>Its work went wrong.</summary>
    Error,
}

/// <summary>One message about the program.</summary>
/// <param name="State">What it does.</param>
/// <param name="Percent">How much of the work is done, or null when nobody knows it.</param>
/// <param name="Text">The work or the question, in the words of the program.</param>
/// <param name="Kind">What it waits for: question, permission or auth.</param>
internal readonly record struct StateReport(ProgramState State, int? Percent = null, string? Text = null, string? Kind = null);

/// <summary>
/// Tells the terminal whether the program works, waits for an answer or is done, so a person with many tabs sees it without looking into each of them
/// (Program Status Protocol, OSC 7501). Whoever shows something says it here. The last one who has come is right, and only what is new goes out. When a
/// program is killed, the terminal forgets by itself what it has said.
/// </summary>
internal sealed class StateTeller(TimeProvider clock, bool isConsole = false)
{
    /// <summary>A terminal throws a message away whose text has more bytes.</summary>
    private const int MostBytes = 2048;

    private const int MostOfName = 32, Killed = 143;

    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

    private readonly Lock _gate = new();
    private readonly List<(object Who, StateReport What)> _all = []; // the last one is right
    private StateReport _said;
    private long _saidAt;
    private string? _work, _end, _why; // the text of the last work, of its good end, and of the last thing that went wrong
    private bool _hasSpoken, _hasWorked, _hasFailed; // worked and failed: since the last answer of the person
    private bool _isQuiet, _isAsleep, _isOver; // quiet: after Ctrl+C, until the program goes on. Asleep: after Ctrl+Z, until "fg"
    private long _hereAt = isConsole ? DesktopMessage.Began : clock.GetTimestamp(); // since then nobody has pressed a key

    // ------------------------------------------------------------------ the terminal of the program

    private static readonly bool IsKnown = TerminalDetection.WantsState();
    private static StateTeller? _console;
    private static string? _app;

    /// <summary>The one for the terminal of this program. Null: neither the terminal nor the person wants to know anything.</summary>
    public static StateTeller? OfConsole => Speaks || DesktopMessage.After is not null ? Volatile.Read(ref _console) ?? Make() : null;

    /// <summary>The terminal of this program wants to know it. Without that only a message can come, see <see cref="Call"/>.</summary>
    private static bool Speaks => UI.TellsState && TerminalDetection.CanMove && (TerminalQuestion.WantsState ?? IsKnown);

    /// <summary>The name of the program.</summary>
    public static string App
    {
        get => _app ??= NameOf(AppDomain.CurrentDomain.FriendlyName);
        set => _app = NameOf(value);
    }

    private static StateTeller Make()
    {
        var made = new StateTeller(TimeProvider.System, isConsole: true);
        if (Interlocked.CompareExchange(ref _console, made, null) is { } there) return there;
        AppDomain.CurrentDomain.ProcessExit += (_, _) => made.EndHere(Environment.ExitCode);
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            bool isCancelled = UI.IsCancelled(e.ExceptionObject);
            if (!isCancelled) made.Failed((e.ExceptionObject as Exception)?.Message);
            made.EndHere(isCancelled ? CommandRunner.Cancelled : 1); // .NET knows no code of its own yet
        };
        return made;
    }

    private void EndHere(int code)
    {
        UiOutput output = UiOutput.Console.IsInteractive ? UiOutput.Console : UiOutput.Error;
        if (!output.IsInteractive) return;
        bool isTyped = ProgramGroup.IsTyped();
        output.WriteCodes(End(code, isTyped), unseen: true);
        if (isTyped && code is not (CommandRunner.Cancelled or Killed) && Call(Result(code != 0 || _hasFailed)) is { } call) DesktopMessage.Send(output, App, call);
    }

    /// <summary>A terminal takes only these signs in a name, and not more than 32 of them.</summary>
    private static string NameOf(string name)
    {
        char[] signs = name.Trim().ToCharArray();
        for (int i = 0; i < signs.Length; i++)
        {
            if (!char.IsAsciiLetterOrDigit(signs[i]) && signs[i] is not ('_' or '.' or '+' or '-')) signs[i] = '-';
        }

        return signs.Length == 0 ? "program" : new string(signs, 0, Math.Min(signs.Length, MostOfName));
    }

    // ------------------------------------------------------------------ who says something

    /// <summary>What a program that waits for its next command says about the last one.</summary>
    public StateReport Rest
    {
        get
        {
            lock (_gate) return _hasWorked ? Result(_hasFailed) : new StateReport(ProgramState.Idle);
        }
    }

    /// <summary>Says what <paramref name="who"/> does now. Returns the codes for the terminal, or nothing when it knows that already.</summary>
    public string Say(object who, StateReport what)
    {
        lock (_gate)
        {
            int at = PlaceOf(who);
            if (at < 0) _all.Add((who, what));
            else _all[at] = (who, what);
            if (what.State == ProgramState.Working && !IsMuted) (_hasWorked, _work, _end) = (true, what.Text, null);
            return Now();
        }
    }

    /// <summary><paramref name="who"/> has nothing more to say. The one before is right again.</summary>
    public string Leave(object who)
    {
        lock (_gate)
        {
            int at = PlaceOf(who);
            if (at < 0) return string.Empty;
            _all.RemoveAt(at);
            return Now();
        }
    }

    // Not with FindIndex: a delegate that takes a pair brings the type loader of .NET into a native program.
    private int PlaceOf(object who)
    {
        for (int i = 0; i < _all.Count; i++)
        {
            if (ReferenceEquals(_all[i].Who, who)) return i;
        }

        return -1;
    }

    /// <summary>A question is over. <paramref name="isHere"/>: a person has answered it, so they know how the work before it went.</summary>
    public string Answered(object question, bool isHere)
    {
        lock (_gate)
        {
            if (isHere) (_hasWorked, _hasFailed, _why) = (false, false, null);
            return Leave(question);
        }
    }

    /// <summary>A part of the work is over, or a command with it. The last word is the one that counts. <paramref name="text"/>: how it went or why it failed.</summary>
    public void Ended(bool failed, string? text = null)
    {
        lock (_gate)
        {
            _hasFailed = failed;
            if (failed) Failed(text);
            else _end = text ?? _end;
        }
    }

    /// <summary>The program says that something went wrong. That is the reason when it ends with an error.</summary>
    public void Failed(string? why)
    {
        lock (_gate)
        {
            // The work has often said more about the same error: "Load: no answer".
            if (!string.IsNullOrWhiteSpace(why) && _why?.EndsWith(why, StringComparison.Ordinal) != true) _why = why;
        }
    }

    /// <summary>How the work went. Without one that somebody has seen only the reason of an error is known.</summary>
    private StateReport Result(bool failed) => failed
        ? new StateReport(ProgramState.Error, Text: _why ?? (_hasWorked ? _work : null))
        : new StateReport(ProgramState.Done, Text: _hasWorked ? _end ?? _work : null);

    /// <summary>Ctrl+C has stopped the work. Most programs end now, so nothing else is said until <see cref="GoOn"/>.</summary>
    public string Interrupt()
    {
        lock (_gate)
        {
            string codes = _said.State == ProgramState.None ? string.Empty : Put(new StateReport(ProgramState.Idle));
            (_isQuiet, _hasWorked, _hasFailed, _why) = (true, false, false, null);
            IsHere();
            return codes;
        }
    }

    /// <summary>The program goes on after Ctrl+C, or something new begins. Whoever shows something says it again.</summary>
    public void GoOn()
    {
        lock (_gate) _isQuiet = false;
    }

    /// <summary>Ctrl+Z: the shell has the terminal until <see cref="Wake"/>.</summary>
    public string Sleep()
    {
        lock (_gate)
        {
            string codes = Put(default);
            _isAsleep = true;
            return codes;
        }
    }

    /// <summary>The terminal belongs to the program again.</summary>
    public void Wake()
    {
        lock (_gate) _isAsleep = _isQuiet = false;
        IsHere();
    }

    /// <summary>Somebody has pressed a key, so they are at the window.</summary>
    public void IsHere() => Volatile.Write(ref _hereAt, clock.GetTimestamp());

    /// <summary>
    /// The program needs the person again: it is done, or it asks something. When they have waited longer than <see cref="UI.NotifyAfter"/>, this returns the
    /// text of a message that calls them.
    /// </summary>
    public string? Call(StateReport report)
    {
        TimeSpan waited = clock.GetElapsedTime(Volatile.Read(ref _hereAt));
        if (DesktopMessage.After is not { } after || waited < after || report.State is ProgramState.None or ProgramState.Working) return null;
        IsHere(); // from now on they know it
        if (report.State == ProgramState.Idle) // ready for the next command, and the last one has shown nothing
        {
            lock (_gate) report = Result(_hasFailed);
        }

        if (report.State == ProgramState.Blocked) return report.Text;
        string sign = (report.State == ProgramState.Done ? WorkState.Done : WorkState.Failed).Sign();
        return $"{sign} {(string.IsNullOrWhiteSpace(report.Text) ? string.Empty : $"{report.Text} · ")}{WorkText.Took(waited)}";
    }

    private bool IsMuted => _isQuiet || _isAsleep;

    /// <summary>
    /// The program ends with this exit code. That it is done interests only somebody who has waited for its work. <paramref name="isTyped"/>: nothing comes
    /// after it, because it is not a part of a script.
    /// </summary>
    public string End(int code, bool isTyped)
    {
        lock (_gate)
        {
            StateReport last = code is CommandRunner.Cancelled or Killed ? new StateReport(_hasSpoken ? ProgramState.Idle : ProgramState.None)
                : _hasWorked && isTyped ? Result(code != 0 || _hasFailed)
                : _said.State == ProgramState.Idle ? _said
                : default;
            string codes = Put(last);
            _isOver = true; // the others who give the terminal back can come after this
            return codes;
        }
    }

    private string Now()
    {
        if (IsMuted) return string.Empty;
        StateReport now = _all.Count > 0 ? _all[^1].What : default;
        // The text of the work can change with every picture. Nobody can read that, and it would only keep the terminal busy.
        bool isOnlyText = now with { Text = null } == _said with { Text = null };
        return isOnlyText && clock.GetElapsedTime(_saidAt) < Pause ? string.Empty : Put(now);
    }

    private string Put(StateReport report)
    {
        if (isConsole && !Speaks) report = default;
        if (_isOver || report == _said) return string.Empty;
        (_said, _saidAt, _hasSpoken) = (report, clock.GetTimestamp(), true);
        return CodesOf(report);
    }

    // ------------------------------------------------------------------ the message

    private static string CodesOf(StateReport report)
    {
        if (report.State == ProgramState.None) return "\e]7501;state=clear\e\\";
        string state = report.State switch
        {
            ProgramState.Idle => "idle",
            ProgramState.Working => "working",
            ProgramState.Blocked => "blocked",
            ProgramState.Done => "done",
            _ => "error",
        };
        var code = new StringBuilder("\e]7501;state=").Append(state).Append(":app=").Append(App);
        if (report.Kind is { } kind) code.Append(":kind=").Append(kind);
        if (report.Percent is { } percent) code.Append(":progress=").Append(Math.Clamp(percent, 0, 100).ToString(CultureInfo.InvariantCulture));
        if (ScreenText.OneLine(report.Text, MostBytes) is { Length: > 0 } text) code.Append(":msg=").Append(Convert.ToBase64String(Encoding.UTF8.GetBytes(text)));
        return code.Append("\e\\").ToString();
    }
}

/// <summary>Whether somebody has typed the name of this program, or a script has started it.</summary>
internal static partial class ProgramGroup
{
    /// <summary>
    /// A shell gives a group of its own to every line that somebody types, and the programs of a script are all in the group of the script. "dotnet run" starts
    /// the program like a script does, but nothing comes after it.
    /// </summary>
    public static bool IsTyped()
    {
        if (OperatingSystem.IsWindows()) return true;
        try
        {
            int parent = getppid(), group = getpgrp();
            // In a container the program can be the first one, without a parent.
            return parent == 0 || getpgid(parent) != group || (parent == group && TerminalDetection.Env("MSBUILDFAILONDRIVEENUMERATINGWILDCARD") is not null);
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
            return true;
        }
    }

    [LibraryImport("libc")]
    private static partial int getppid();

    [LibraryImport("libc")]
    private static partial int getpgrp();

    [LibraryImport("libc")]
    private static partial int getpgid(int process);
}
