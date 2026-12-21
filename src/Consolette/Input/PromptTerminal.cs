using Consolette.Rendering;

namespace Consolette;

/// <summary>A reader that can say whether a key is waiting.</summary>
internal interface IKeySource : IInputReader
{
    /// <summary>
    /// True when <see cref="IInputReader.TryReadKey"/> comes back at once. It returns false then when the terminal was closed,
    /// so nobody waits for a key that can never come.
    /// </summary>
    bool PeekKey();
}

/// <summary>
/// The one place that decides where a question is drawn and where its keys come from. See <see cref="PromptInput"/>
/// for the rules.
/// </summary>
internal sealed class PromptTerminal : IDisposable
{
    private readonly TerminalDevice? _device;
    private static int _open;

    /// <summary>A question reads the keys now, so nobody else may read from the terminal.</summary>
    public static bool IsBusy => _open > 0;

    private PromptTerminal(UiOutput output, IInputReader reader, TerminalDevice? device)
    {
        Output = output;
        Reader = reader;
        _device = device;
        Interlocked.Increment(ref _open);
    }

    public UiOutput Output { get; }

    public IInputReader Reader { get; }

    /// <summary>
    /// The terminal for a question, or null when the answer has to come from a line of the input.
    /// <paramref name="pipeIsData"/>: nothing is asked, so the lines of a pipe are not answers and the keys come from the terminal.
    /// </summary>
    public static PromptTerminal? Open(IInputReader? own, bool pipeIsData = false)
    {
        UiOutput output = UI.Output;
        own ??= UI.TestKeys ?? (IInputReader?)RemoteTerminal.Of(output)?.Keys;
        if (own is not null) return new PromptTerminal(output, own, null);
        _ = ThemeManager.Current; // the theme asks the terminal for its background, and later the keys belong to the question
        TerminalQuestion.ReadLate();
        PromptInput input = UI.Plain ? PromptInput.Lines : UI.Prompts.Input;
        bool keyboard = TerminalDetection.IsInputInteractive();
        if (input == PromptInput.Lines || IsDumb() || (input == PromptInput.Auto && !keyboard && !pipeIsData)) return null;

        TerminalDevice? device = null;
        if (!output.IsInteractive)
        {
            output = UiOutput.Console.IsInteractive ? UiOutput.Console
                : UiOutput.Error.IsInteractive ? UiOutput.Error
                : (device = TerminalDevice.TryOpen())?.Output ?? output;
            if (UI.Output is GuideOutput guide) output = guide.On(output);
        }

        IInputReader? reader = keyboard ? new ConsoleInputReader() : (device ??= TerminalDevice.TryOpen())?.Keys;
        if (output.IsInteractive && reader is not null) return new PromptTerminal(output, reader, device);
        device?.Dispose();
        return null;
    }

    /// <summary>
    /// The terminal for a question that found no line in the pipe, for example in <c>tool &lt; /dev/null</c>. Null when nobody sits at one:
    /// in a scheduled job, on a build server and in the background.
    /// </summary>
    public static PromptTerminal? OpenAfterPipe()
    {
        if (UI.Plain || UI.Prompts.Input != PromptInput.Auto || TerminalDetection.IsInputInteractive() || Environment.GetEnvironmentVariable("CI") is { Length: > 0 }) return null;
        using (TerminalDevice? device = TerminalDevice.TryOpen())
        {
            if (device is not { IsInFront: true }) return null;
        }

        return Open(null, pipeIsData: true);
    }

    /// <summary>The place for the line with the answer when no question was drawn. Never a redirected output.</summary>
    public static UiOutput ForLines() => UI.Output switch
    {
        { IsInteractive: false } output when ReferenceEquals(output, UiOutput.Console) => UiOutput.Error,
        GuideOutput { IsInteractive: false } guide when ReferenceEquals(guide.Below, UiOutput.Console) => guide.On(UiOutput.Error),
        var output => output,
    };

    /// <summary>A terminal without control codes, for example the shell window of an editor.</summary>
    public static bool IsDumb() => Environment.GetEnvironmentVariable("TERM") == "dumb" && !OperatingSystem.IsWindows();

    /// <summary>Gives the terminal to another program, for example an editor, and takes it back afterwards.</summary>
    public void Lend(Action work)
    {
        if (_device is null) work();
        else _device.Lend(work);
    }

    public void Dispose()
    {
        Interlocked.Decrement(ref _open);
        _device?.Dispose();
    }
}
