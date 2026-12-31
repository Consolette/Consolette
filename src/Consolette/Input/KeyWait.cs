using System.Globalization;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Waits for any key, or until the time is over. The bar in <see cref="UI.WaitForKey(StyledLine, TimeSpan, CancellationToken)"/>.</summary>
internal sealed class KeyWait : Prompt<KeyWait, bool>
{
    private const int BarColumns = 20;

    private readonly TimeSpan? _time;
    private bool _pressed;

    public KeyWait(StyledLine text, TimeSpan? time) : base(text, null)
    {
        _time = time == System.Threading.Timeout.InfiniteTimeSpan ? null : time;
        if (_time is { } limit) Timeout(limit);
        LeaveNothing();
    }

    /// <summary>Nobody presses a key in a pipe, in a scheduled job or on a build server. There the program goes on at once.</summary>
    public static bool IsPossible => UI.TestKeys is not null || (TerminalDetection.IsInputInteractive() && UI.Output.IsInteractive
        && (RemoteTerminal.Now is not null || Environment.GetEnvironmentVariable("CI") is not { Length: > 0 }));

    /// <summary>For a screen reader and for a terminal without codes: the text stands there once, and nothing moves.</summary>
    public static bool NeedsPlainLine => UI.TestKeys is null && (UI.Plain || PromptTerminal.IsDumb());

    public bool WaitInWords(CancellationToken cancellationToken)
    {
        StreamKeys? theirs = RemoteTerminal.Now?.Keys;
        using KeyTurn turn = KeyTurn.Take(theirs, isWindow: false, Name, cancellationToken);
        UiOutput output = UI.Output;
        TimeProvider clock = output.Clock;
        long started = clock.GetTimestamp();
        while (IsPressed())
        {
            // Pressed before the text was there.
        }

        output.WriteLine(Name + (_time is { } time ? " " + Said($"({(long)Math.Ceiling(time.TotalSeconds)} seconds)") : string.Empty));
        while (_time is null || clock.GetElapsedTime(started) < _time)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (IsPressed()) return true;
            Thread.Sleep(16);
        }

        return false;

        bool IsPressed()
        {
            if (theirs is null) return QuietKeys.TryRead(out _);
            while (theirs.PeekKey())
            {
                // There Ctrl+C is a key, and without a key the connection has ended.
                if (!theirs.TryReadKey(out ConsoleKeyInfo key, cancellationToken) || PromptLoop.IsCtrlC(key)) throw PromptLoop.Quietly(Name);
                if (key != default) return true;
            }

            return false;
        }
    }

    private string Name => ((IQuestion)this).Name;

    private protected override PromptStyle OwnLook => PromptStyles.Simple with { Mark = string.Empty, Ascii = UI.Prompts.Style.Ascii };

    private protected override bool IsCareful => true;

    private protected override bool ShowsSeconds => UI.Plain;

    private protected override bool Escaped()
    {
        Press();
        return true;
    }

    private protected override bool Ends(ConsoleKeyInfo key)
    {
        return _pressed = key != default; // every key is an answer
    }

    private protected override PasteUse Paste => PasteUse.Nothing;

    private protected override bool Use(ConsoleKeyInfo key) => _pressed = AnswersNow = true;

    private protected override bool Clicked(UiClick click) => _pressed = AnswersNow = true;

    private void Press()
    {
        _pressed = true;
        ((IQuestion)this).Accept(finish: true);
    }

    private protected override bool TryRead(out bool answer, out string problem)
    {
        (answer, problem) = (_pressed, string.Empty);
        return true;
    }

    private protected override string? ReadLine(string line) => null;

    private protected override void Clear() => _pressed = false;

    private protected override Row Describe(bool answer, UiTheme theme) => [];

    private protected override PromptParts Inside(UiTheme theme, bool active)
    {
        if (_time is not { } time || UI.Plain) return With(theme);
        double all = Math.Max(1, Math.Ceiling(time.TotalSeconds));
        int left = SecondsLeft < 0 ? (int)all : SecondsLeft;
        string number = left.ToString(CultureInfo.InvariantCulture) + " s";
        return With(theme, fieldRoom: number.Length, field: room =>
        {
            var (full, empty) = IsAscii || theme.Glyphs == ThemeGlyphs.Ascii ? ('#', '-') : ('━', '─');
            int columns = Math.Min(BarColumns, room - number.Length - 1), on = (int)Math.Round(columns * Math.Min(1, left / all));
            return columns < 4 ? RowKit.Of(number, theme.MutedStyle)
                : RowKit.Of(RowKit.Repeat(full, on), theme.AccentStyle.Bold(false)).Put(RowKit.Repeat(empty, columns - on), theme.BorderStyle).Put(" " + number, theme.MutedStyle);
        });
    }
}
