using System.Text;

namespace Consolette;

/// <summary>
/// Tab completion for four shells. The script in the shell is small: it asks the program what is possible,
/// so commands inside commands and values that are looked up work the same everywhere.
/// </summary>
internal static class CommandCompletion
{
    /// <summary>The first word when a shell asks: <c>shop "[complete]" zsh shop add --co</c>.</summary>
    public const string Question = "[complete]";

    // Not a word, but a request to the shell: it completes paths itself.
    private const string Files = ":files", Folders = ":folders";

    private static bool IsPath(string word) => word is Files or Folders;

    private static readonly string[] Shells = ["zsh", "bash", "fish", "powershell"];

    /// <summary>The name of a shell, or an error with the possible ones.</summary>
    public static string Shell(string? name)
    {
        string shell = (name ?? string.Empty).Trim().ToLowerInvariant();
        if (shell == "pwsh") shell = "powershell";
        if (Shells.Contains(shell)) return shell;
        throw new UsageError(shell.Length == 0 ? "--completion needs the name of a shell." : $"There is no completion for \"{shell}\".{Nearest.Hint(shell, Shells)}", $"Possible: {string.Join(", ", Shells)}");
    }

    // ------------------------------------------------------------------ the answer

    /// <summary>One line for every possible word: the word, a tab and what it means.</summary>
    public static string Answer(CommandDefinition root, string[] args, Func<string, string?> environment)
    {
        string shell = args.ElementAtOrDefault(1) ?? "zsh";
        // zsh and fish give the words. bash and PowerShell split words in their own way, so they give the line.
        string[] words = shell is "bash" or "powershell"
            ? CommandLine.Split(environment("UI_COMPLETE") ?? string.Empty, keepLast: true)
            : [.. args.Skip(2)];
        if (words.Length < 2) return string.Empty;
        string current = words[^1];
        List<(string Word, string Help)> found = For(root, words[1..^1], current, out string prefix);

        // What stands before the "=" of "--style=Ro": zsh takes it off itself, bash only when "=" ends a word there.
        if (shell == "zsh") prefix = string.Empty;
        if (shell == "bash")
        {
            string breaks = environment("UI_BREAKS") ?? "=:";
            int cut = current.LastIndexOfAny([.. breaks.Where(c => c is '=' or ':')]) + 1;
            var left = new List<(string, string)>();
            foreach (var (word, help) in found)
            {
                if (IsPath(word)) left.Add((word, help));
                else if (prefix.Length + word.Length > cut) left.Add(((prefix + word)[cut..], help)); // else the whole word is there already
            }

            (found, prefix) = (left, string.Empty);
        }

        var answer = new StringBuilder();
        foreach (var (word, help) in found) answer.Append(IsPath(word) ? word : prefix + word).Append('\t').Append(help.ReplaceLineEndings(" ").Replace('\t', ' ')).Append('\n');
        return answer.ToString();
    }

    /// <summary>What can stand at the place of the current word.</summary>
    /// <param name="root">The program.</param>
    /// <param name="before">The words before it.</param>
    /// <param name="current">What is typed so far.</param>
    /// <param name="prefix">What belongs before every answer: "--style=".</param>
    public static List<(string Word, string Help)> For(CommandDefinition root, IReadOnlyList<string> before, string current, out string prefix)
    {
        prefix = string.Empty;
        var line = new CommandLine(root);
        Parameter? waiting = null; // the option whose value comes now
        bool rest = false;
        for (int i = 0; i < before.Count && !rest; i++)
        {
            string word = before[i];
            rest = word == "--";
            Parameter? option = word.StartsWith("--", StringComparison.Ordinal) ? line.Scope.FirstOrDefault(p => p.Names.Contains(word[2..]))
                : word.Length > 1 && word[0] == '-' ? line.Scope.FirstOrDefault(p => p.Letters.Contains(word[^1]))
                : null;
            if (option is { TakesValue: true, MayBeAlone: false })
            {
                if (i + 1 < before.Count) i++;
                else waiting = option;
                continue;
            }

            if (word == "--completion" && i + 1 == before.Count) return Matching(Shells.Select(s => (s, "")), current);
            try
            {
                line.Read([word]);
            }
            catch (UsageError)
            {
                // Something wrong before the cursor does not stop the help for what comes now.
            }
        }

        if (rest) return line.Command.Rest is null ? [] : [(Files, "")];
        if (waiting is not null) return Values(waiting, current);

        if (current.StartsWith("--", StringComparison.Ordinal) && current.IndexOf('=') is > 0 and int at)
        {
            if (line.Scope.FirstOrDefault(p => p.Names.Contains(current[2..at])) is not { } option) return [];
            prefix = current[..(at + 1)];
            return Values(option, current[(at + 1)..]);
        }

        if (current.StartsWith('-')) return Matching(OptionNames(line), current);
        var found = new List<(string, string)>();
        if (line.Words.Count == 0) found.AddRange(line.Command.Commands.Where(c => !c.IsHidden).Select(c => (c.Name, c.Help)));
        Parameter[] arguments = [.. line.Command.Arguments];
        Parameter? argument = arguments.ElementAtOrDefault(line.Words.Count) ?? arguments.LastOrDefault(a => a.IsMany);
        List<(string, string)> result = Matching(found, current);
        if (argument is not null) result.AddRange(Values(argument, current));
        // Nothing else is possible here: show the options.
        return result.Count == 0 && current.Length == 0 ? Matching(OptionNames(line), current) : result;
    }

    private static IEnumerable<(string, string)> OptionNames(CommandLine line)
    {
        foreach (Parameter option in line.Scope)
        {
            if (option.IsHidden || (line.Given.ContainsKey(option) && !option.IsMany && option.Kind != ParameterKind.Count)) continue;
            bool off = option.Kind == ParameterKind.Flag && option.Fallback is true;
            yield return (option.Names.Count == 0 ? $"-{option.Letters[0]}" : (off ? "--no-" : "--") + option.Names[0], option.Help);
        }

        yield return ("--help", "Show the help");
    }

    private static List<(string, string)> Values(Parameter parameter, string current)
    {
        if (parameter.Choices is { } choices) return Matching(choices().Select(c => (c, "")), current);
        if (parameter.Path != PathKind.None) return [(parameter.Path == PathKind.File ? Files : Folders, "")];
        return parameter.Kind == ParameterKind.Flag ? Matching([("yes", ""), ("no", "")], current) : [];
    }

    private static List<(string, string)> Matching(IEnumerable<(string Word, string Help)> words, string current) =>
        [.. words.Where(w => w.Word.Length > 0 && w.Word.StartsWith(current, StringComparison.OrdinalIgnoreCase))];

    // ------------------------------------------------------------------ the scripts

    /// <summary>The script for a shell. It asks the program that stands on the command line, so another folder or name works too.</summary>
    public static string Script(string program, string shell)
    {
        string function = "_" + new string([.. program.Select(c => char.IsAsciiLetterOrDigit(c) ? c : '_')]) + "_complete";
        string script = Shell(shell) switch
        {
            "zsh" => """
                # PROGRAM: Tab completion for zsh
                FUNCTION() {
                  local -a found
                  local line kind
                  while IFS= read -r line; do
                    case $line in
                      :files*) kind=files ;;
                      :folders*) kind=folders ;;
                      *) line=${line//:/\\:}; line=${line/$'\t'/:}; found+=("${line%:}") ;;
                    esac
                  done < <("${(Q)words[1]}" '[complete]' zsh "${(@Q)words[1,CURRENT]}" 2>/dev/null)
                  [[ $PREFIX == --*=* ]] && compset -P '*='
                  (( $#found )) && _describe -V 'PROGRAM' found -U
                  case $kind in files) _files ;; folders) _files -/ ;; esac
                }
                (( $+functions[compdef] )) || { autoload -Uz compinit && compinit -i }
                compdef FUNCTION PROGRAM

                """,
            "bash" => """
                # PROGRAM: Tab completion for bash, also for the old 3.2 of macOS
                FUNCTION() {
                  local line cur=${COMP_WORDS[COMP_CWORD]}
                  COMPREPLY=()
                  while IFS= read -r line; do
                    case $line in
                      :files*) ;; # nothing: bash completes files itself
                      :folders*) while IFS= read -r line; do COMPREPLY+=("$(printf %q "$line")/"); done < <(compgen -d -- "$cur") ;;
                      *) COMPREPLY+=("$(printf %q "${line%%$'\t'*}")") ;;
                    esac
                  done < <(UI_COMPLETE="${COMP_LINE:0:COMP_POINT}" UI_BREAKS="$COMP_WORDBREAKS" "${COMP_WORDS[0]}" '[complete]' bash 2>/dev/null)
                }
                complete -o default -F FUNCTION PROGRAM

                """,
            "fish" => """
                # PROGRAM: Tab completion for fish
                function FUNCTION
                    set -l words (commandline -opc) (commandline -ct)
                    for line in ($words[1] '[complete]' fish $words 2>/dev/null)
                        switch $line
                            case ':files*'
                                __fish_complete_path (commandline -ct)
                            case ':folders*'
                                __fish_complete_directories (commandline -ct)
                            case '*'
                                echo $line
                        end
                    end
                end
                complete -c PROGRAM -e
                complete -c PROGRAM -f -a '(FUNCTION)'

                """,
            _ => """
                # PROGRAM: Tab completion for PowerShell
                Register-ArgumentCompleter -Native -CommandName 'PROGRAM', 'PROGRAM.exe' -ScriptBlock {
                  param($word, $ast, $cursor)
                  $line = $ast.Extent.Text
                  $end = $cursor - $ast.Extent.StartOffset
                  $env:UI_COMPLETE = if ($end -gt $line.Length) { $line + ' ' } else { $line.Substring(0, [Math]::Max(0, $end)) }
                  # The program writes UTF-8, whatever the console uses.
                  $before = [Console]::OutputEncoding
                  try {
                    [Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
                    $answer = & $ast.CommandElements[0].Extent.Text.Trim('"', "'") '[complete]' powershell 2>$null
                  } finally {
                    [Console]::OutputEncoding = $before
                    $env:UI_COMPLETE = $null
                  }
                  foreach ($found in $answer) {
                    $text, $help = $found -split "`t", 2
                    if ($text.StartsWith(':')) { continue } # no answer: PowerShell completes files itself
                    if (-not $help) { $help = $text }
                    $insert = if ($text -match '[\s''"`$(){};,|&<>@#]') { "'" + $text.Replace("'", "''") + "'" } else { $text }
                    [System.Management.Automation.CompletionResult]::new($insert, $text, 'ParameterValue', $help)
                  }
                }

                """,
        };
        return script.ReplaceLineEndings("\n").Replace("FUNCTION", function, StringComparison.Ordinal).Replace("PROGRAM", program, StringComparison.Ordinal);
    }
}
