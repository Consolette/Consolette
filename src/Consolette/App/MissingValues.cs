using Consolette.Rendering;

namespace Consolette;

/// <summary>Asks for the values that are not on the command line, for the options with <c>.Ask()</c>.</summary>
internal static class MissingValues
{
    /// <summary>
    /// True when somebody sits at the keyboard. In a pipe, in a scheduled job or on a build server nobody does, and a
    /// question would wait for ever.
    /// </summary>
    public static bool CanAsk()
    {
        if (UI.TestKeys is null && RemoteTerminal.Now is null && Environment.GetEnvironmentVariable("CI") is { Length: > 0 }) return false;
        using PromptTerminal? terminal = PromptTerminal.Open(null);
        return terminal is not null;
    }

    /// <summary>One question that fits the option: a list for fixed words, yes or no for a switch, else a line of text.</summary>
    public static object? Ask(Parameter parameter)
    {
        StyledLine text = parameter.Question!;
        if (parameter.Kind == ParameterKind.Flag) return new Confirm(text).Default(parameter.Fallback is true).Ask();
        if (parameter is { OnlyChoices: true, IsSecret: false, Choices: { } choices }) return parameter.Read(FromList(parameter, text, [.. choices()]));
        if (parameter.IsSecret)
        {
            PasswordBox secret = new PasswordBox(text).Validate(typed => Problem(parameter, typed));
            return Value(parameter, secret.Ask());
        }

        TextBox box = new TextBox(text).Validate(typed => Problem(parameter, typed));
        if (parameter.HasFallback && parameter.FallbackText.Length > 0) box.Default(parameter.FallbackText);
        if (parameter.Choices is not null) box.Suggest(parameter.Offered());
        return Value(parameter, box.Ask());
    }

    private static object? Value(Parameter parameter, string answer) =>
        answer.Trim().Length == 0 && parameter.HasFallback ? parameter.Fallback : parameter.Read(Words(parameter, answer));

    private static string[] FromList(Parameter parameter, StyledLine text, string[] choices)
    {
        if (parameter.IsMany) return [.. new MultiSelect<string>(text).Items(choices).Min(parameter.HasFallback ? 0 : Math.Max(1, parameter.AtLeast)).Ask()];
        var list = new Select<string>(text).Items(choices);
        int usual = Array.FindIndex(choices, c => c.Equals(parameter.FallbackText, StringComparison.OrdinalIgnoreCase));
        if (usual > 0) list.Selected(usual);
        return [list.Ask()];
    }

    // Several values are typed like on the command line: a "b c" d
    private static string[] Words(Parameter parameter, string typed) => parameter.IsMany ? CommandLine.Split(typed) : [typed];

    // The same rules and texts as on the command line, without the name of the option: the question stands above it.
    private static string? Problem(Parameter parameter, string typed)
    {
        if (typed.Trim().Length == 0) return parameter.HasFallback ? null : Said("Please type something");
        try
        {
            string[] words = Words(parameter, typed);
            if (words.Length < parameter.AtLeast) return Said($"At least {parameter.AtLeast}, please");
            parameter.Read(words);
            return null;
        }
        catch (UsageError e)
        {
            string text = e.Message.StartsWith(parameter.Label, StringComparison.Ordinal) ? e.Message[parameter.Label.Length..].TrimStart(':', ' ') : e.Message;
            return char.ToUpperInvariant(text[0]) + text[1..];
        }
    }
}
