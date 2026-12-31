using System.Text;

namespace Consolette.Cli;

/// <summary>
/// The list of <c>cui init zsh --show df,ps,"docker ps"</c>: commands whose output is shown with <c>cui show</c> by itself. Every program gets
/// a function with its name. The function leaves the words, the exit code, a pipe and a file as they are.
/// </summary>
internal static class ShownCommands
{
    // "cui" shows its own output, and the functions themselves need the next four. All others do something with the shell itself. macOS has a
    // program with the same name for most of them, but that one changes only the folder of its own process.
    private static readonly string[] Never =
        ["cui", "command", "type", "whence", "isatty", "alias", "bg", "cd", "fc", "fg", "getopts", "hash", "jobs", "kill", "read", "ulimit", "umask", "unalias", "wait"];

    /// <summary>True when the text can stand in a script: words of letters, digits, "_", ".", "+" and "-", and nothing that a shell would run.</summary>
    public static bool IsList(string? list) => Read(list) is { Count: > 0 } commands
        && commands.TrueForAll(words => words[0][0] != '-' && !Never.Contains(words[0]) && Array.TrueForAll(words, word => word.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '.' or '+' or '-')));

    private static List<string[]> Read(string? list) =>
        [.. (list ?? "").Split(',').Select(command => Bare(command).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Where(words => words.Length > 0)];

    // "df,'docker ps'": who puts quotes around the whole list can leave the ones around a command.
    private static string Bare(string command) => command.Trim() is ['\'' or '"', .., '\'' or '"'] quoted && quoted.Length > 1 && quoted[0] == quoted[^1] ? quoted[1..^1] : command;

    /// <summary>The functions for zsh, bash or fish. They exist only for programs that are there when the shell starts.</summary>
    public static string Functions(string shell, string list)
    {
        var text = new StringBuilder();
        foreach (IGrouping<string, string[]> program in Read(list).GroupBy(words => words[0], StringComparer.Ordinal))
        {
            // One entry without other words is for everything that the program prints: "docker" and "docker ps" are the same as "docker".
            string[][] parts = program.Any(words => words.Length == 1) ? [] : [.. program.Select(words => words[1..])];
            if (shell == "fish") Fish(text, program.Key, parts);
            else Posix(text, program.Key, parts, shell == "zsh" ? "whence -p" : "type -P");
        }

        return text.ToString();
    }

    /// <summary>The list for PowerShell: 'docker ps', 'Get-Service'.</summary>
    public static string Quoted(string list) => string.Join(", ", Read(list).Select(words => $"'{string.Join(' ', words)}'"));

    // "function df {" and not "df() {": else an alias with the same name would be put in here.
    private static void Posix(StringBuilder text, string program, string[][] parts, string find)
    {
        text.Append($"if {find} {program} >/dev/null; then\n");
        if (parts.Length == 0) text.Append($"  function {program} {{ _cui_show {program} \"$@\"; }}\n");
        else
        {
            string words = string.Concat(Enumerable.Range(1, parts.Max(part => part.Length)).Select(i => $"${{{i}-}} "));
            string cases = string.Join('|', parts.Select(part => $"\"{string.Join(' ', part)} \"*"));
            text.Append($$"""
                  function {{program}} {
                    case "{{words}}" in
                      {{cases}}) _cui_show {{program}} "$@" ;;
                      *) command {{program}} "$@" ;;
                    esac
                  }

                """);
        }

        text.Append("fi\n");
    }

    private static void Fish(StringBuilder text, string program, string[][] parts)
    {
        const string Show = """
            if isatty stdout
                command {0} $argv | command cui show
                return $pipestatus[1]
            end
            """;
        string body = Show.ReplaceLineEndings("\n").Replace("{0}", program);
        if (parts.Length > 0)
        {
            string cases = string.Join(' ', parts.Select(part => $"'{string.Join(' ', part)} *'"));
            body = $"switch \"$argv[1..{parts.Max(part => part.Length)}] \"\n    case {cases}\n{Deeper(Deeper(body))}\nend";
        }

        text.Append($"if command -sq {program}\n    function {program}\n{Deeper(Deeper(body))}\n        command {program} $argv\n    end\nend\n");

        static string Deeper(string lines) => "    " + lines.Replace("\n", "\n    ");
    }
}
