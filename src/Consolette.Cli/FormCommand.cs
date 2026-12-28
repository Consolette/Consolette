using System.Globalization;

namespace Consolette.Cli;

/// <summary>The command that asks many things on one screen.</summary>
internal static class FormCommand
{
    public static void Add(UiCommand cui) => cui.AddCommand("form", "Asks many things on one screen", c => c
        .Argument<string>("title", "The title")
        .Arguments<string>("fields", "Fields like name, port:number=8080, env=dev,staging or docker=on", 1).Suggest(() => FormField.Kinds.Select(kind => "name:" + kind))
        .Pairs("label", "Another text for a field").Called("name=text")
        .Pairs("match", "A field has to fit this regular expression").Called("name=pattern")
        .Pairs("hint", "With --match: what to say when it does not fit").Called("name=text")
        .Option<string?>("required", "These fields must not stay empty", null).Called("a,b")
        .Flag("json", "Print JSON")
        .Flag("fish", "Print lines for the shell fish")
        .Do(Ask)
        .Example("answers=$(cui form \"New project\" name port:number=8080 env=dev,staging docker=on) || exit", "Esc ends the script")
        .Example("eval \"$answers\"; echo \"$name listens on $port\"", "Then every field is a variable")
        .Example("cui form Release version --match version='^[0-9]+\\.[0-9]+$' --hint version=\"Write it like 1.2\"", "Only a good answer")
        .Example("cui form \"New user\" name age:number role=guest,admin --label age=\"How old?\" --required name --json", "For another program")
        .About($"A field is a name, a kind and a value: name:kind=value. Kinds: {string.Join(", ", FormField.Kinds)}. "
            + "Without a kind it is a text, with several values a list, and with on or off a switch. The lines are safe for eval. A switch gives true or false.")
        .ExitCode(Questions.CancelledCode, Questions.Cancelled));

    private static void Ask(string title, string[] words, IReadOnlyDictionary<string, string> labels, IReadOnlyDictionary<string, string> matches, IReadOnlyDictionary<string, string> hints, string? required, bool json, bool fish)
    {
        FormField[] fields = [.. words.Select(FormField.Read)];
        string[] names = [.. fields.Select(f => f.Name)], needed = Source.Parts(required);
        if (names.GroupBy(name => name, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1) is { } twice)
        {
            string other = twice.FirstOrDefault(name => name != twice.Key, twice.Key);
            throw new UiAppException(other == twice.Key ? $"There are two fields \"{twice.Key}\"."
                : $"The fields \"{twice.Key}\" and \"{other}\" are the same for a form: capital letters make no difference in a name.", 2);
        }

        foreach (string name in labels.Keys.Concat(matches.Keys).Concat(hints.Keys).Concat(needed)) if (!names.Contains(name)) throw UiAppException.Unknown("field", name, names);
        if (!json && names.FirstOrDefault(name => !ShellText.IsName(name)) is { } wrong)
            throw new UiAppException($"\"{wrong}\" cannot be the name of a variable. Use letters, digits and _, or --json.", 2);

        var form = new Form(title);
        foreach (FormField field in fields) field.AddTo(form, labels.GetValueOrDefault(field.Name), needed.Contains(field.Name), new AnswerCheck(false, matches.GetValueOrDefault(field.Name), hints.GetValueOrDefault(field.Name)).Fits());
        FormAnswers answers = form.Answer();
        if (json) Program.Raw(JsonText.Of(answers.Select(answer => KeyValuePair.Create(answer.Key, Plain(answer.Value)))));
        else foreach (var (name, value) in answers) Program.Raw(fish ? $"set {name} {ShellText.QuoteFish(Text(value))}" : $"{name}={ShellText.Quote(Text(value))}");
    }

    /// <summary>The values that JSON knows. A day or a color is a text.</summary>
    private static object? Plain(object? value) => value is null or bool or int or long or decimal or IEnumerable<string> ? value : Text(value);

    private static string Text(object? value) => value switch
    {
        null => "",
        string text => text,
        bool yes => yes ? "true" : "false",
        DateOnly day => Days.Write(day, Days.Format),
        TimeOnly time => time.ToString("HH:mm", CultureInfo.InvariantCulture),
        IEnumerable<string> items => string.Join('\n', items),
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? "",
    };
}
