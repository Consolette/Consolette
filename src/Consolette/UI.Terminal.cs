using Consolette.Rendering;

namespace Consolette;

// What the library notices about the terminal, and what the terminal can do for the program.
public static partial class UI
{
    /// <summary>
    /// Everything without frames, signs and movement, for screen readers and very simple terminals: words instead of signs,
    /// a list instead of a drawing, one line for every change, and questions that are answered with a line of text.
    /// It is on when the variable CONSOLETTE_PLAIN or ACCESSIBLE is set, so a user can choose it for every program, and for an AI
    /// agent that runs the program in a terminal. CONSOLETTE_PLAIN=0 switches it off.
    /// </summary>
    public static bool Plain
    {
        // An agent reads only the console. A test, a file and a person at a remote terminal see the same as without it.
        get => Visitor.Now?.Plain ?? _plain ?? (IsReadByAgent && TestKeys is null && Output.IsConsole);
        set
        {
            if (Visitor.Now is { } person) person.Plain = value;
            else _plain = value;
        }
    }

    private static bool? _plain = (TerminalDetection.Env("CONSOLETTE_PLAIN") ?? TerminalDetection.Env("ACCESSIBLE")) is { } said ? TerminalDetection.IsOn(said) : null;

    private static readonly bool IsReadByAgent = _plain is null && TerminalDetection.IsReadByAgent();

    /// <summary>
    /// What the terminal can do: colors, a light or a dark background, pictures, links and more. <c>UI.Terminal.Print()</c>
    /// shows it.
    /// </summary>
    public static TerminalInfo Terminal => TerminalInfo.Here();

    /// <summary>
    /// How pictures are drawn. Normally the library asks the terminal once and uses real pixels where it can.
    /// <see cref="PictureMode.Blocks"/> switches that off. The variable CONSOLETTE_PICTURES does the same from outside.
    /// </summary>
    public static PictureMode Pictures
    {
        get => Visitor.Now?.Pictures ?? _pictures;
        set
        {
            if (Visitor.Now is { } person)
            {
                person.Pictures = value;
                return;
            }

            _pictures = value;
            PictureSheet.Forget();
        }
    }

    private static PictureMode _pictures;

    /// <summary>
    /// Writes a line with its values in color, for example every line of a log that comes through a pipe:
    /// <c>while (Console.ReadLine() is { } line) UI.Highlight(line);</c>. The text itself stays as it is, and a line that already
    /// has colors keeps them.
    /// </summary>
    public static void Highlight(string text)
    {
        text ??= string.Empty;
        Output.Print(text.Contains('\e') ? new AnsiText(text) : new StyledLine(text).Highlight(), wide: true);
    }

    /// <summary>
    /// Puts a text into the clipboard of the user, also through SSH. The terminal does it, so this can fail without a word:
    /// some terminals ask the user first, some have it switched off, and tmux needs <c>set -g set-clipboard on</c>. Returns
    /// false when it is known that it does not work, for example in a pipe. So show the text too.
    /// </summary>
    public static bool Copy(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        const int Most = 100_000; // many terminals ignore longer codes
        if (Person() is not { CanCopy: true } output) return false;
        string code = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(text));
        if (code.Length > Most) return false;
        output.WriteCodes($"\e]52;c;{code}\e\\", unseen: true);
        return true;
    }

    /// <summary>
    /// The title of the window and of its tab: <c>UI.WindowTitle = $"Backup {percent}%";</c>. The old one comes back when the program ends, also
    /// after Ctrl+C and after an error, and with null at once. Without a window it stays null.
    /// </summary>
    public static StyledLine? WindowTitle
    {
        get => Person()?.Title?.Text is { } text ? new StyledLine(text) : null;
        set
        {
            if (Person()?.Title is { } title) title.Text = value?.PlainText;
        }
    }

    /// <summary>
    /// Shows a message on the desktop when the user looks at another window: <c>UI.Notify("The backup is done")</c>. Only known terminals get it:
    /// kitty, Ghostty, WezTerm, iTerm2, foot, Rex, Warp and urxvt, and Windows Terminal when it is allowed there. The result is false when nobody can
    /// see it.
    /// </summary>
    public static bool Notify(StyledLine text) => Notify(AppDomain.CurrentDomain.FriendlyName, text);

    /// <summary>Shows a message with a title on the desktop: <c>UI.Notify("Backup", $"{size:bytes} are safe")</c>.</summary>
    public static bool Notify(StyledLine title, StyledLine text)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(text);
        return Person() is { } output && DesktopMessage.Send(output, title.Plain(), text.Plain());
    }

    /// <summary>
    /// Calls the user with a message on the desktop when they have waited longer than this, and the program is done, went wrong or asks something:
    /// <c>UI.NotifyAfter = TimeSpan.FromSeconds(30);</c>. Null never does it. The variable CONSOLETTE_NOTIFY has the last word, with seconds or 0.
    /// </summary>
    public static TimeSpan? NotifyAfter
    {
        get => DesktopMessage.After;
        set
        {
            if (value is { } time) ArgumentOutOfRangeException.ThrowIfLessThan(time, TimeSpan.Zero, nameof(value));
            DesktopMessage.After = value;
            _ = Person()?.Teller; // it has to know when the program ends
        }
    }

    /// <summary>The first output with a person in front of it. The result of a program often goes into a pipe.</summary>
    internal static UiOutput? Person() => Output.ForPeople is { IsInteractive: true } output ? output
        : Output.ForPeople is MemoryOutput or UiRecorder or WriterOutput ? null : RemoteTerminal.Now is { } remote ? remote
        : UiOutput.Console.IsInteractive ? UiOutput.Console : UiOutput.Error.IsInteractive ? UiOutput.Error : PromptTerminal.OnDevice;
}
