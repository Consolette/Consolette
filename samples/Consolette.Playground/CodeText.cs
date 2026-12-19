using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Consolette.Playground;

/// <summary>
/// Turns the text of a lambda into the code that a user writes. The picture comes from the lambda itself and the code from its text,
/// so the two cannot say different things.
/// </summary>
internal static partial class CodeText
{
    /// <summary>What stands between the data, the code and the types.</summary>
    public const string Gap = "\n\n";

    /// <summary>A longer chain gets one row for every call.</summary>
    private const int Columns = 64;

    /// <summary>What a program here calls instead of the real thing, because it has no console and nobody waits.</summary>
    private static readonly (string Here, string Real)[] Real = [("time.Sleep(", "Thread.Sleep("), ("time.Delay(", "Task.Delay("), (".RunHere(", ".Run(")];

    [GeneratedRegex("""\bk\.(\w+)(?:<[^"]*?>)?\("([^"]*)"\)""")]
    private static partial Regex Reading();

    /// <summary>A switch as the last argument. When it is off nobody writes it.</summary>
    [GeneratedRegex("""\, k\.On\("([^"]*)"\)""")]
    private static partial Regex LastSwitch();

    /// <summary>A last argument that is left out as long as the knob is where it was at the start.</summary>
    [GeneratedRegex("""\, k\.Changed\("([^"]*)"\) \? (k\.\w+<[^()"]*>\("[^"]*"\)) : null""")]
    private static partial Regex LastValue();

    [GeneratedRegex("""^(\s*)if \(k\.(On|Changed)\("([^"]*)"\)\) (.*)$""")]
    private static partial Regex Condition();

    /// <summary>What stands behind the arrow, without the spaces that come from the place in the file.</summary>
    public static string Body(string lambda) => Flush(lambda[(lambda.IndexOf("=>", StringComparison.Ordinal) + 2)..].Trim());

    /// <summary>The name of the second parameter of a lambda like <c>(t, style) => t.Style(style)</c>.</summary>
    public static string SecondName(string lambda)
    {
        string head = lambda[..lambda.IndexOf("=>", StringComparison.Ordinal)];
        return head.Contains(',', StringComparison.Ordinal) ? head.Split(',')[1].Trim(' ', ')') : string.Empty;
    }

    /// <summary>The calls of a lambda like <c>t => t.Zebra()</c> without the name in front: <c>.Zebra()</c>.</summary>
    public static string Call(string lambda)
    {
        string body = Body(lambda);
        return body[body.IndexOf('.', StringComparison.Ordinal)..];
    }

    /// <summary>Puts a value in the place of a name.</summary>
    public static string Rename(string code, string name, string value) => Regex.Replace(code, $@"\b{name}\b", _ => value);

    /// <summary>
    /// The names of the data become real ones, and every <c>k.Text("Title")</c> becomes the value. The values come last: nothing may change
    /// a text that the user has typed.
    /// </summary>
    public static string Fill(string code, Knobs k)
    {
        code = LastSwitch().Replace(code, match => k.On(match.Groups[1].Value) ? ", true" : string.Empty);
        code = LastValue().Replace(code, match => k.Changed(match.Groups[1].Value) ? ", " + match.Groups[2].Value : string.Empty);
        foreach (Option option in k.Chosen)
        {
            foreach ((string from, string to) in option.Words) code = code.Replace(from, to, StringComparison.Ordinal);
        }

        return Reading().Replace(code, match => match.Groups[1].Value == nameof(Knobs.Words)
            ? $"[{string.Join(", ", k.Words(match.Groups[2].Value).Select(Quote))}]"
            : k.Literal(match.Groups[2].Value));
    }

    /// <summary>
    /// The statements of a lambda with a body. A line that begins with <c>if (k.On("Warning"))</c> is there or not, and
    /// <c>time.Sleep</c> becomes the real <c>Thread.Sleep</c>.
    /// </summary>
    public static string Statements(string lambda, Knobs k)
    {
        string body = Body(lambda);
        if (body.StartsWith('{')) body = Flush("\n" + body[1..^1].Trim('\n', '\r'));
        else body = (body.Contains("\n.", StringComparison.Ordinal) ? body.Replace("\n", "\n    ", StringComparison.Ordinal) : body) + ";";
        var kept = new List<string>();
        foreach (string line in body.Trim('\n').Split('\n'))
        {
            Match match = Condition().Match(line);
            if (!match.Success) kept.Add(line);
            else if (match.Groups[2].Value == "On" ? k.On(match.Groups[3].Value) : k.Changed(match.Groups[3].Value)) kept.Add(match.Groups[1].Value + match.Groups[4].Value);
        }

        string code = string.Join('\n', kept);
        foreach ((string here, string real) in Real) code = code.Replace(here, real, StringComparison.Ordinal);
        return Fill(code, k);
    }

    /// <summary>One line when it is short, else one row for every call.</summary>
    public static string Chain(string before, string start, IEnumerable<string> calls, string end)
    {
        List<string> parts = [.. Calls(start), .. calls.SelectMany(Calls), end];
        string line = before + string.Concat(parts);
        return line.Length <= Columns && parts.Count <= 4 && !line.Contains('\n', StringComparison.Ordinal)
            ? line
            : before + string.Join("\n    ", parts.Select((part, i) => Deeper(part, i == 0 ? 4 : 8)));
    }

    /// <summary>The rows inside the brackets of a call stand deeper than the call, and a chain inside of them deeper again.</summary>
    private static string Deeper(string call, int spaces)
    {
        if (!call.Contains('\n', StringComparison.Ordinal)) return call;
        string[] lines = Flush(call).Split('\n');
        if (lines[1].StartsWith('.')) spaces += 4;
        return lines[0] + string.Concat(lines.Skip(1).Select(line => "\n" + new string(' ', spaces) + line));
    }

    /// <summary>Everything that stands above, the code, and the types below it.</summary>
    public static string Whole(string code, Knobs k)
    {
        List<string> parts = [.. k.Chosen.Select(option => option.Above), code, .. k.Chosen.Select(option => option.Below)];
        return string.Join(Gap, parts.Where(part => part.Length > 0));
    }

    /// <summary>Cuts <c>a(1).B(2).C()</c> in front of every point that follows a closing bracket.</summary>
    private static List<string> Calls(string code)
    {
        var parts = new List<string>();
        int depth = 0, from = 0;
        bool text = false;
        for (int i = 0; i < code.Length; i++)
        {
            char c = code[i];
            if (text)
            {
                if (c == '\\') i++;
                else if (c == '"') text = false;
                continue;
            }

            if (c == '"') text = true;
            else if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}') depth--;
            else if (c == '.' && depth == 0 && i > 0 && LastBefore(code, i) == ')')
            {
                parts.Add(code[from..i].Trim());
                from = i;
            }
        }

        parts.Add(code[from..].Trim());
        return parts;
    }

    private static char LastBefore(string code, int index)
    {
        while (index > 0 && char.IsWhiteSpace(code[index - 1])) index--;
        return index > 0 ? code[index - 1] : ' ';
    }

    /// <summary>Takes away the spaces that all lines after the first one have in common.</summary>
    private static string Flush(string code)
    {
        string[] lines = code.ReplaceLineEndings("\n").Split('\n');
        if (lines.Length == 1) return code;
        int common = lines.Skip(1).Where(line => line.Trim().Length > 0).Min(line => line.Length - line.TrimStart().Length);
        return string.Join('\n', lines.Select((line, i) => i == 0 ? line : line.Length > common ? line[common..] : string.Empty));
    }

    // ------------------------------------------------------------------ values

    public static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);

    /// <summary>A text in quotes, the way it stands in C#.</summary>
    public static string Quote(string text)
    {
        var code = new StringBuilder("\"");
        foreach (char c in text)
        {
            _ = c switch
            {
                '"' => code.Append("\\\""),
                '\\' => code.Append("\\\\"),
                '\n' => code.Append("\\n"),
                '\r' => code.Append("\\r"),
                '\t' => code.Append("\\t"),
                < ' ' or '\x7f' => code.Append(CultureInfo.InvariantCulture, $"\\u{(int)c:x4}"),
                _ => code.Append(c),
            };
        }

        return code.Append('"').ToString();
    }

    /// <summary>A text with several lines between three quotes.</summary>
    public static string Raw(string text)
    {
        text = text.ReplaceLineEndings("\n");
        if (!text.Contains('\n', StringComparison.Ordinal) && !text.Contains('"', StringComparison.Ordinal)) return Quote(text);
        string quotes = text.Contains("\"\"\"", StringComparison.Ordinal) ? "\"\"\"\"" : "\"\"\"";
        return $"{quotes}\n    {text.Replace("\n", "\n    ", StringComparison.Ordinal).Replace("\n    \n", "\n\n", StringComparison.Ordinal)}\n    {quotes}";
    }

    /// <summary>An answer the way the program gets it.</summary>
    public static string Value(object? value) => value switch
    {
        null => "null",
        string text => Quote(text),
        bool yes => yes ? "true" : "false",
        DateOnly day => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        TimeOnly time => time.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
        DateSpan span => $"{Value(span.From)} to {Value(span.To)}",
        Item item => $"new({Quote(item.Name)}, {Quote(item.Group)}, {Number(item.Value)})",
        FormAnswers form => string.Join(", ", form.Select(answer => $"{answer.Key}: {Value(answer.Value)}")),
        IReadOnlyDictionary<string, bool> switches => string.Join(", ", switches.Select(one => $"{one.Key}: {Value(one.Value)}")),
        IEnumerable<string> texts => $"[{string.Join(", ", texts.Select(Quote))}]",
        IFormattable number => number.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };
}
