namespace Consolette.Cli;

/// <summary>
/// What all commands that ask have in common: the question is drawn on the terminal, also when the output goes into a variable
/// or a pipe. Only the answer goes to the output.
/// </summary>
internal static class Questions
{
    public const int CancelledCode = 130;
    public const string Cancelled = "cancelled with Esc or Ctrl+C";

    /// <summary>
    /// Asks on the terminal. Without one, for example in a scheduled job, the answer is a line of the input, the default or an error.
    /// </summary>
    /// <param name="prompt">The question.</param>
    /// <param name="prints">False: the answer is only the exit code.</param>
    public static TResult Answer<TPrompt, TResult>(this Prompt<TPrompt, TResult> prompt, bool prints = true) where TPrompt : Prompt<TPrompt, TResult>
    {
        // On a terminal the printed answer stands below the question anyway, so the question leaves nothing there.
        prompt.LeaveNothing(prints && UI.Output.IsInteractive);
        OwnLine.Use();
        try
        {
            return prompt.Ask();
        }
        catch (InvalidOperationException e)
        {
            throw new UiAppException($"Nobody can answer here: there is no terminal. {(e.Message.StartsWith("The answer", StringComparison.Ordinal) ? e.Message : "")}".TrimEnd(), 1);
        }
    }

    /// <summary>Does something with a value that was given: <c>box.If(title, (b, t) => b.Title(t))</c>.</summary>
    public static TThing If<TThing, TValue>(this TThing thing, TValue? value, Action<TThing, TValue> use) where TValue : class
    {
        if (value is not null) use(thing, value);
        return thing;
    }

    /// <summary>Does something with a value that was given.</summary>
    public static TThing If<TThing, TValue>(this TThing thing, TValue? value, Action<TThing, TValue> use) where TValue : struct
    {
        if (value is not null) use(thing, value.Value);
        return thing;
    }
}
