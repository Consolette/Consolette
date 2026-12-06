using System.Text;

namespace Consolette.Cli;

/// <summary>Writes the Tab completion for every shell from the list of commands, so it is always complete.</summary>
internal static class Completion
{
    public static string For(string shell) => shell switch
    {
        "zsh" => Zsh(),
        "bash" => Bash(),
        "fish" => Fish(),
        _ => PowerShell(),
    };

    private static string Quote(string text) => "'" + text.Replace("'", "'\\''") + "'";

    private static string Zsh()
    {
        var script = new StringBuilder("# cui: Tab completion for zsh\n_cui() {\n  local -a commands\n  commands=(\n");
        foreach (Command command in Program.Commands) script.Append($"    {Quote($"{command.Name}:{command.Summary}")}\n");
        script.Append("  )\n  if (( CURRENT == 2 )); then\n    _describe 'command' commands\n    return\n  fi\n");
        script.Append("  local command=${words[2]}\n  shift words\n  (( CURRENT-- ))\n  case $command in\n");
        foreach (Command command in Program.Commands)
        {
            script.Append($"    {command.Name}) _arguments -S");
            foreach (Option option in command.AllOptions)
            {
                string help = option.Help.Replace("\\", "\\\\").Replace("[", "\\[").Replace("]", "\\]").Replace(":", "\\:");
                string value = option.Value is null ? "" : $":{option.Value.ToLowerInvariant()}:{Zvalue(option)}";
                string mark = option.Value is null ? "" : "=";
                string both = option.Short == '\0' ? $"--{option.Name}" : $"-{option.Short} --{option.Name}";
                script.Append($" \\\n      {Quote($"({both})--{option.Name}{mark}[{help}]{value}")}");
                if (option.Short != '\0') script.Append($" \\\n      {Quote($"({both})-{option.Short}[{help}]{value}")}");
            }

            string rest = command.Takes switch
            {
                Takes.File => "*:file:_files",
                Takes.Folder => "*:folder:_files -/",
                Takes.Command => "*::command:_normal",
                Takes.Shell => "1:shell:(zsh bash fish powershell)",
                Takes.CommandName => "1:command:(" + string.Join(' ', WithLooks()) + ")",
                _ => "*:text:",
            };
            script.Append($" \\\n      {Quote(rest)} ;;\n");
        }

        script.Append("  esac\n}\n");
        script.Append("(( $+functions[compdef] )) || { autoload -Uz compinit && compinit -i }\ncompdef _cui cui\n\n");
        return script.ToString();
    }

    private static string Zvalue(Option option) =>
        option.Choices is not null ? $"({string.Join(' ', option.Choices())})" : option.Value == "FILE" ? "_files" : "";

    private static IEnumerable<string> WithLooks() => Program.Commands.Where(c => c.Options.Any(o => o.Name == "style")).Select(c => c.Name);

    // Works with the old bash 3.2 of macOS too.
    private static string Bash()
    {
        var script = new StringBuilder("# cui: Tab completion for bash\n_cui() {\n");
        script.Append("""
              local cur=${COMP_WORDS[COMP_CWORD]} prev=${COMP_WORDS[COMP_CWORD-1]} command=${COMP_WORDS[1]} words=""
              if [ "$cur" = "=" ]; then cur=""; elif [ "$prev" = "=" ]; then prev=${COMP_WORDS[COMP_CWORD-2]}; fi
              COMPREPLY=()
              if [ "$COMP_CWORD" -eq 1 ]; then

            """.ReplaceLineEndings("\n"));
        script.Append($"    COMPREPLY=($(compgen -W {Quote(string.Join(' ', Program.Commands.Select(c => c.Name)))} -- \"$cur\"))\n    return\n  fi\n");
        script.Append("  case \"$command $prev\" in\n");
        foreach (Command command in Program.Commands)
        {
            foreach (Option option in command.AllOptions.Where(o => o.Value is not null))
            {
                string names = $"\"{command.Name} --{option.Name}\"" + (option.Short == '\0' ? "" : $"|\"{command.Name} -{option.Short}\"");
                if (option.Choices is not null) script.Append($"    {names}) words={Quote(string.Join(' ', option.Choices()))} ;;\n");
                else if (option.Value == "FILE") script.Append($"    {names}) COMPREPLY=($(compgen -f -- \"$cur\")); return ;;\n");
                else script.Append($"    {names}) return ;;\n");
            }
        }

        script.Append("  esac\n  if [ -z \"$words\" ]; then\n    case \"$command\" in\n");
        foreach (Command command in Program.Commands)
        {
            string more = command.Takes switch
            {
                Takes.Shell => " zsh bash fish powershell",
                Takes.CommandName => " " + string.Join(' ', WithLooks()),
                _ => "",
            };
            script.Append($"      {command.Name}) words={Quote(string.Join(' ', command.AllOptions.Select(o => "--" + o.Name)) + more)} ;;\n");
        }

        script.Append("    esac\n  fi\n  COMPREPLY=($(compgen -W \"$words\" -- \"$cur\"))\n}\ncomplete -o default -F _cui cui\n\n");
        return script.ToString();
    }

    private static string Fish()
    {
        static string Quoted(string text) => "'" + text.Replace("\\", "\\\\").Replace("'", "\\'") + "'";
        var script = new StringBuilder("# cui: Tab completion for fish\ncomplete -c cui -e\ncomplete -c cui -n __fish_use_subcommand -f\n");
        foreach (Command command in Program.Commands)
        {
            string when = $"-n '__fish_seen_subcommand_from {command.Name}'";
            script.Append($"complete -c cui -n __fish_use_subcommand -a {command.Name} -d {Quoted(command.Summary)}\n");
            foreach (Option option in command.AllOptions)
            {
                script.Append($"complete -c cui {when} -l {option.Name}");
                if (option.Short != '\0') script.Append($" -s {option.Short}");
                if (option.Choices is not null) script.Append($" -x -a {Quoted(string.Join(' ', option.Choices()))}");
                else if (option.Value == "FILE") script.Append(" -r -F");
                else if (option.Value is not null) script.Append(" -x");
                script.Append($" -d {Quoted(option.Help)}\n");
            }

            script.Append(command.Takes switch
            {
                Takes.File => "",
                Takes.Folder => $"complete -c cui {when} -x -a '(__fish_complete_directories)'\n",
                Takes.Command => $"complete -c cui {when} -x -a '(__fish_complete_subcommand)'\n",
                Takes.Shell => $"complete -c cui {when} -x -a 'zsh bash fish powershell'\n",
                Takes.CommandName => $"complete -c cui {when} -x -a {Quoted(string.Join(' ', WithLooks()))}\n",
                _ => $"complete -c cui {when} -f\n",
            });
        }

        return script.Append('\n').ToString();
    }

    private static string PowerShell()
    {
        static string Quoted(string text) => "'" + text.Replace("'", "''") + "'";
        var script = new StringBuilder("# cui: Tab completion for PowerShell\n$global:CuiCommands = [ordered]@{\n");
        foreach (Command command in Program.Commands) script.Append($"  {Quoted(command.Name)} = {Quoted(command.Summary)}\n");
        script.Append("}\n$global:CuiOptions = @{\n");
        foreach (Command command in Program.Commands)
            script.Append($"  {Quoted(command.Name)} = @({string.Join(", ", command.AllOptions.Select(o => $"@({Quoted("--" + o.Name)}, {Quoted(o.Help)})"))})\n");
        script.Append("}\n$global:CuiValues = @{\n");
        foreach (Command command in Program.Commands)
        {
            foreach (Option option in command.AllOptions.Where(o => o.Choices is not null))
            {
                string values = string.Join(' ', option.Choices!());
                script.Append($"  {Quoted($"{command.Name} --{option.Name}")} = {Quoted(values)}\n");
                if (option.Short != '\0') script.Append($"  {Quoted($"{command.Name} -{option.Short}")} = {Quoted(values)}\n");
            }

            if (command.Takes == Takes.Shell) script.Append($"  {Quoted(command.Name)} = 'zsh bash fish powershell'\n");
            if (command.Takes == Takes.CommandName) script.Append($"  {Quoted(command.Name)} = {Quoted(string.Join(' ', WithLooks()))}\n");
        }

        return script.Append("""
            }
            Register-ArgumentCompleter -Native -CommandName cui -ScriptBlock {
              param($word, $line, $cursor)
              $words = @($line.CommandElements | Where-Object { $_.Extent.EndOffset -lt $cursor -or $_.Extent.Text -ne $word } | ForEach-Object { $_.Extent.Text })
              function Offer($text, $help) {
                if ($text -like "$word*") { [System.Management.Automation.CompletionResult]::new($text, $text, 'ParameterValue', $(if ($help) { $help } else { $text })) }
              }
              if ($words.Count -lt 2) {
                foreach ($name in $CuiCommands.Keys) { Offer $name $CuiCommands[$name] }
                return
              }
              $command = $words[1]
              $values = $CuiValues["$command $($words[-1])"]
              if (-not $values -and $word -notlike '-*' -and $words.Count -eq 2) { $values = $CuiValues[$command] }
              if ($values) { foreach ($value in $values.Split(' ')) { Offer $value }; return }
              if ($word -like '-*') { foreach ($option in $CuiOptions[$command]) { Offer $option[0] $option[1] } }
            }


            """.ReplaceLineEndings("\n")).ToString();
    }
}
