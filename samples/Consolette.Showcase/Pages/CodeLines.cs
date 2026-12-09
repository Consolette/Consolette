using System.Text.RegularExpressions;

namespace Consolette.Showcase;

/// <summary>C# with colors.</summary>
internal static partial class CodeLines
{
    public static Stack Of(string code)
    {
        var lines = new Stack();
        foreach (string text in code.Split('\n'))
        {
            StyledLine line = UI.Line().NoWrap();
            foreach (Match part in Parts().Matches(text))
            {
                string word = part.Value;
                Tone tone = word.StartsWith("//", StringComparison.Ordinal) ? Tone.Muted
                    : word[0] is '"' or '$' ? Tone.Success
                    : Keywords.Contains(word) ? Tone.Accent
                    : Tone.Default;
                line.Styled(word, tone);
            }

            lines.Add(line);
        }

        return lines;
    }

    [GeneratedRegex("""//.*|\$?"(\\.|[^"\\])*"|\w+|\s+|.""")]
    private static partial Regex Parts();

    private static readonly HashSet<string> Keywords =
    [
        "var", "new", "return", "using", "if", "else", "for", "foreach", "in", "while", "null", "true", "false",
        "await", "string", "int", "bool", "double", "void",
    ];
}
