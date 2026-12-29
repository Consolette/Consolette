using System.Text;
using System.Text.RegularExpressions;

namespace Consolette.Tests;

/// <summary>
/// Every text that the source of the library says: <c>Said("…")</c>, the labels of keys such as <c>("Enter", "choose")</c>
/// and the texts that a question has until the program gives it another one. So nobody has to keep a list of them.
/// </summary>
internal static partial class SaidTexts
{
    /// <summary>All texts of the library, each with the file it stands in.</summary>
    public static SortedDictionary<string, string> All => Library.Value;

    private static readonly Lazy<SortedDictionary<string, string>> Library = new(() => Read(Folder));

    /// <summary>The source of the library.</summary>
    public static string Folder => Path.Combine(Root, "src", "Consolette");

    /// <summary>The folder of the repository.</summary>
    public static string Root
    {
        get
        {
            string folder = AppContext.BaseDirectory;
            while (!File.Exists(Path.Combine(folder, "Consolette.slnx"))) folder = Path.GetDirectoryName(folder)!;
            return folder;
        }
    }

    /// <summary>The names of keys. A pair that begins with one of them is a key and what it does.</summary>
    [GeneratedRegex(@"^(Enter|Esc|Tab|Space( b)?|Home|End|Home End|type|arrows|letter|[←→↑↓]+|PgUp.*|PgDn|(Shift|Ctrl)\+.*|F1|0-9|1-.*|n N|d u|\] \[|[a-zA-Z/?+*-])$")]
    private static partial Regex KeyName();

    /// <summary>A text that waits in a default value or in a page and is translated when it is shown.</summary>
    [GeneratedRegex("""string (?:message|question|text|label|yes|no|others) = "([^"]*[a-z]{2}[^"]*)"|new Page\("(\w+)["]""")]
    private static partial Regex Waiting();

    [GeneratedRegex("""\s// [^"]*$""")]
    private static partial Regex Comment();

    [GeneratedRegex("""\bSaid\((?=\$?")""")]
    private static partial Regex SaidCall();

    [GeneratedRegex("""\((?=[^()"\n]{0,60}")""")]
    private static partial Regex Pair();

    /// <summary>The text as the key of a translation, and the file it stands in.</summary>
    private static SortedDictionary<string, string> Read(string folder)
    {
        var found = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach ((string place, string code) in Sources(folder))
        {
            foreach (Match call in SaidCall().Matches(code)) found.TryAdd(Key(code, call.Index + call.Length), place);
            foreach (Match text in Waiting().Matches(code)) found.TryAdd(text.Groups[1].Value + text.Groups[2].Value, place);
            foreach (Match pair in Pair().Matches(code)) Labels(code, pair.Index, label => found.TryAdd(label, place));
        }

        return found;
    }

    private static IEnumerable<(string Place, string Code)> Sources(string folder)
    {
        foreach (string file in Directory.EnumerateFiles(folder, "*.cs", SearchOption.AllDirectories))
        {
            string place = Path.GetRelativePath(folder, file).Replace('\\', '/');
            if (place.StartsWith("obj/", StringComparison.Ordinal) || place.StartsWith("bin/", StringComparison.Ordinal)) continue;
            yield return (place, string.Join('\n', File.ReadLines(file).Select(line => line.TrimStart().StartsWith("//", StringComparison.Ordinal) ? "" : Comment().Replace(line, ""))));
        }
    }

    /// <summary>
    /// The English sentences that a person gets without <c>Said</c>: a text in a message, such as <c>Check(ok, "must be …")</c>. The names of the
    /// methods say that somebody reads it. The other exceptions are for the programmer and stay English.
    /// </summary>
    public static IEnumerable<string> Unsaid(string folder)
    {
        foreach ((string place, string code) in Sources(folder))
        {
            foreach (Match call in Message().Matches(code))
            {
                foreach (string text in TextsOf(code, call.Index + call.Length).Where(text => Sentence().IsMatch(text))) yield return $"{place}: {text}";
            }
        }
    }

    [GeneratedRegex("""\b(?:new UsageError|new UiAppException|WrongAnswer|Check|Need|Needs|UI\.(?:Error|Warn|Ok|Info|Muted|Say))\(|\bMore = """)]
    private static partial Regex Message();

    [GeneratedRegex("[A-Za-z]{2,}:? ([a-z]{2,}|\\{)")]
    private static partial Regex Sentence();

    /// <summary>The texts up to the end of the call or of the statement, without those in <c>Said(…)</c>.</summary>
    private static IEnumerable<string> TextsOf(string code, int from)
    {
        int depth = 0;
        for (int i = from; i < code.Length; i++)
        {
            if (code[i] == '\'') i = EndOfLetter(code, i) - 1;
            else if (IsText(code, i))
            {
                yield return Key(code, i);
                i = End(code, i) - 1;
            }
            else if (code.AsSpan(i).StartsWith("Said(") && IsText(code, i + 5)) i = End(code, i + 5); // the bracket behind it
            else if (code[i] is '(' or '[' or '{') depth++;
            else if (code[i] is ')' or ']' or '}' && --depth < 0) break;
            else if (code[i] == ';' && depth == 0) break;
        }
    }

    /// <summary>In <c>(many ? "Tab" : "Space", "choose")</c> every text before the comma is a key, and the ones behind it are labels.</summary>
    private static void Labels(string code, int open, Action<string> add)
    {
        List<string> keys = [], labels = [];
        int depth = 0, parts = 1;
        bool isTuple = open > 0 && !char.IsLetterOrDigit(code[open - 1]) && code[open - 1] != '>', isMade = false; // ($"{first}/{last}", "answer")
        for (int i = open; i < code.Length; i++)
        {
            char c = code[i];
            if (c == '\'') i = EndOfLetter(code, i) - 1;
            else if (IsText(code, i))
            {
                if (code[i] == '$') isMade |= parts == 1 && isTuple;
                else (parts == 1 ? keys : labels).Add(Key(code, i));
                i = End(code, i) - 1;
            }
            else if (c is '(' or '[' or '{') depth++;
            else if (c is ')' or ']' or '}' && --depth == 0) break;
            else if (c == ',' && depth == 1) parts++;
            else if (c == ';' || parts > 2) return;
        }

        if (parts != 2 || (keys.Count == 0 && !isMade) || !keys.TrueForAll(KeyName().IsMatch)) return;
        foreach (string label in labels.Where(label => label.Count(char.IsLower) > 1)) add(label);
    }

    private static bool IsText(string code, int at) => code[at] == '"' || (code[at] == '$' && at + 1 < code.Length && code[at + 1] == '"');

    private static int EndOfLetter(string code, int at) => code.IndexOf('\'', at + (code[at + 1] == '\\' ? 3 : 2)) + 1;

    /// <summary>The place behind the text that begins here. The values in it can have texts of their own.</summary>
    private static int End(string code, int at)
    {
        bool hasValues = code[at] == '$';
        for (int i = at + (hasValues ? 2 : 1); i < code.Length; i++)
        {
            if (code[i] == '"') return i + 1;
            if (code[i] == '\\') i++;
            else if (hasValues && code[i] == '{') i = EndOfValue(code, i) - 1;
        }

        return code.Length;
    }

    private static int EndOfValue(string code, int at)
    {
        int depth = 0;
        for (int i = at; i < code.Length; i++)
        {
            if (IsText(code, i)) i = End(code, i) - 1;
            else if (code[i] == '{') depth++;
            else if (code[i] == '}' && --depth == 0) return i + 1;
        }

        return code.Length;
    }

    /// <summary><c>$"Type {count} or more"</c> has the key "Type {0} or more".</summary>
    private static string Key(string code, int at)
    {
        bool hasValues = code[at] == '$';
        int end = End(code, at) - 1, values = 0;
        var key = new StringBuilder();
        for (int i = at + (hasValues ? 2 : 1); i < end; i++)
        {
            if (code[i] == '\\')
            {
                key.Append(code[++i] is '"' or '\\' ? code[i] : '\n'); // the others are never in a text for people
            }
            else if (hasValues && code[i] == '{')
            {
                key.Append('{').Append(values++).Append('}');
                i = EndOfValue(code, i) - 1;
            }
            else
            {
                key.Append(code[i]);
            }
        }

        return key.ToString();
    }
}
