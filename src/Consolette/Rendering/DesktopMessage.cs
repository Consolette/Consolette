using System.Globalization;

namespace Consolette.Rendering;

/// <summary>A message on the desktop, for a person who looks at another window.</summary>
internal static class DesktopMessage
{
    private const int MostBytes = 2048; // kitty throws a longer one away

    /// <summary>What the person at the console wants, for every program. Zero is never.</summary>
    private static readonly TimeSpan? Wanted =
        int.TryParse(TerminalDetection.Env("CONSOLETTE_NOTIFY"), NumberStyles.None, CultureInfo.InvariantCulture, out int seconds) ? TimeSpan.FromSeconds(seconds) : null;

    private static TimeSpan? _after;
    private static int _number;

    /// <summary>About the moment in which the program began.</summary>
    public static long Began { get; } = TimeProvider.System.GetTimestamp();

    /// <summary>Who has waited longer gets a message when the program needs them again. Null: nobody does.</summary>
    public static TimeSpan? After
    {
        get
        {
            if (Visitor.Now is { } person) return person.NotifyAfter is not { } own ? _after : own >= TimeSpan.Zero ? own : null;
            return Wanted is { } wanted ? wanted > TimeSpan.Zero ? wanted : null : _after;
        }
        set
        {
            if (Visitor.Now is { } person) person.NotifyAfter = value ?? Timeout.InfiniteTimeSpan;
            else _after = value;
        }
    }

    /// <summary>
    /// Shows it. A person who looks at the window sees everything there and gets none. False: this terminal has no messages, or nobody can know
    /// whether it shows them.
    /// </summary>
    /// <param name="output">The terminal of the person.</param>
    /// <param name="title">The program or the work.</param>
    /// <param name="text">What it has to say.</param>
    /// <param name="hasKeys">The one who sends it reads the keys now, so the terminal can be asked although a question is open.</param>
    public static bool Send(UiOutput output, string title, string text, bool hasKeys = false)
    {
        MessageCode code = TerminalDetection.Messages();
        if (code == MessageCode.None) return false;
        bool moves = output.OwnStage?.Here is { KeepsText: true }; // the answer would get lost there
        if (!moves && TerminalDetection.ShowsEveryMessage() && TerminalQuestion.AskFocus(hasKeys) == true) return true;
        output.WriteCodes(CodesOf(code, ScreenText.OneLine(title, MostBytes), ScreenText.OneLine(text, MostBytes)), unseen: true);
        return code != MessageCode.Allowed;
    }

    private static string CodesOf(MessageCode code, string title, string text)
    {
        if (code == MessageCode.Kitty)
        {
            // Two messages with the same name would be one, and the second takes the place of the first.
            string about = string.Create(CultureInfo.InvariantCulture, $"i=c{Environment.ProcessId}-{Interlocked.Increment(ref _number)}:o=unfocused");
            return $"\e]99;{about}:d=0;{title}\e\\\e]99;{about}:p=body;{text}\e\\";
        }

        title = title.Replace(';', ',');
        return code == MessageCode.Text ? $"\e]9;{title}: {text}\a" : $"\e]777;notify;{title};{text}\e\\";
    }
}
