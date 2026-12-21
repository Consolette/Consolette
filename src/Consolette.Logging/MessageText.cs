using System.Text;

namespace Consolette;

/// <summary>A message of a logger with its values in a color: "Order {Id} is paid" says where they stand in the text.</summary>
internal static class MessageText
{
    /// <summary>The message in colors. When the text is another one than its template says, it stays in one color.</summary>
    public static StyledLine Of(string text, IReadOnlyList<KeyValuePair<string, object?>>? values)
    {
        if (values is not { Count: > 1 } || values[^1] is not { Key: ScopeValues.Template, Value: string template }) return text;
        var line = UI.Line(string.Empty);
        int at = 0, read = 0;
        while (true)
        {
            string fixedText = Fixed(template, ref read, out bool more);
            if (string.CompareOrdinal(text, at, fixedText, 0, fixedText.Length) != 0) return text;
            line.Text(fixedText);
            at += fixedText.Length;
            if (!more) return at == text.Length ? line : text;

            // The value goes to where the next fixed part begins.
            int next = read;
            string behind = Fixed(template, ref next, out bool again);
            int end = behind.Length > 0 ? text.IndexOf(behind, at, StringComparison.Ordinal) : again ? -1 : text.Length;
            if (end < 0) return text;
            line.Info(text[at..end]);
            at = end;
        }
    }

    /// <summary>Reads up to the next hole and over it. "{{" and "}}" are braces in the text.</summary>
    private static string Fixed(string template, ref int at, out bool hole)
    {
        var text = new StringBuilder();
        while (at < template.Length)
        {
            char c = template[at++];
            if (c is '{' or '}' && at < template.Length && template[at] == c) at++;
            else if (c == '{')
            {
                int end = template.IndexOf('}', at);
                at = end < 0 ? template.Length : end + 1;
                hole = true;
                return text.ToString();
            }

            text.Append(c);
        }

        hole = false;
        return text.ToString();
    }
}
