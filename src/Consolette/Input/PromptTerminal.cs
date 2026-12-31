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

    /// <summary>Takes back keys that belong to the next question. They come before all others.</summary>
    void GiveBack(IReadOnlyList<ConsoleKeyInfo> early);
}

/// <summary>
/// The one place that decides where a question is drawn and where its keys come from. See <see cref="PromptInput"/>
/// for the rules.
/// </summary>
internal sealed class PromptTerminal : IDisposable
{
    private readonly TerminalDevice? _device;
    private static int _open;
    private static volatile UiOutput? _onDevice;
    private readonly UiOutput? _before;

    /// <summary>A question or another program reads the keys now, so nobody else may read from the terminal.</summary>
    public static bool IsBusy => _open > 0 || KeyTurn.IsAway;

    private PromptTerminal(UiOutput output, IInputReader reader, TerminalDevice? device, KeyTurn turn)
    {
        Output = UiScreen.Front(output);
        Reader = reader;
        Turn = turn;
        _device = device;
        _before = _onDevice;
        if (device is not null) _onDevice = device.Output;
        Interlocked.Increment(ref _open);
    }

    /// <summary>The terminal that a question had to open by itself, because the program has none in its streams. Null: there is no such question.</summary>
    public static UiOutput? OnDevice => _onDevice;

    public UiOutput Output { get; }

    public IInputReader Reader { get; }

    /// <summary>The right to read these keys, until the terminal is given back.</summary>
    public KeyTurn Turn { get; }

    /// <summary>
    /// The terminal for a question, or null when the answer has to come from a line of the input. When another question has the keys, this one
    /// waits until that has its answer.
    /// </summary>
    /// <param name="own">The reader of the question, when it has one.</param>
    /// <param name="pipeIsData">Nothing is asked, so the lines of a pipe are not answers and the keys come from the terminal.</param>
    /// <param name="name">The name of the question.</param>
    /// <param name="cancellationToken">Ends the wait for another question.</param>
    public static PromptTerminal? Open(IInputReader? own, bool pipeIsData = false, string name = "", CancellationToken cancellationToken = default)
    {
        own ??= UI.TestKeys ?? (IInputReader?)RemoteTerminal.Of(UI.Output)?.Keys;
        KeyTurn turn = KeyTurn.Take(own, isWindow: false, name, cancellationToken);
        PromptTerminal? terminal = null;
        try
        {
            return terminal = Find(own, pipeIsData, turn);
        }
        finally
        {
            if (terminal is null) turn.Dispose();
        }
    }

    private static PromptTerminal? Find(IInputReader? own, bool pipeIsData, KeyTurn turn)
    {
        UiOutput output = UI.Output.ForPeople;
        if (own is not null) return new PromptTerminal(output, own, null, turn);
        _ = ThemeManager.Current; // the theme asks the terminal for its background, and later the keys belong to the question
        TerminalQuestion.AskState();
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
        if (output.IsInteractive && reader is not null) return new PromptTerminal(output, reader, device, turn);
        device?.Dispose();
        return null;
    }

    /// <summary>
    /// The terminal for a question that found no line in the pipe, for example in <c>tool &lt; /dev/null</c>. Null when nobody sits at one:
    /// in a scheduled job, on a build server and in the background.
    /// </summary>
    public static PromptTerminal? OpenAfterPipe(string name, CancellationToken cancellationToken)
    {
        if (UI.Plain || UI.Prompts.Input != PromptInput.Auto || TerminalDetection.IsInputInteractive() || Environment.GetEnvironmentVariable("CI") is { Length: > 0 }) return null;
        using (TerminalDevice? device = TerminalDevice.TryOpen())
        {
            if (device is not { IsInFront: true }) return null;
        }

        return Open(null, pipeIsData: true, name, cancellationToken);
    }

    /// <summary>The place for the line with the answer when no question was drawn. Never a redirected output.</summary>
    public static UiOutput ForLines() => UI.Output.ForPeople switch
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
        if (_device is not null) _onDevice = _before;
        _device?.Dispose();
        Turn.Dispose();
    }
}
