using static Consolette.Cli.Tests.Cui;

namespace Consolette.Cli.Tests;

/// <summary>"cui init --show": the functions that show the output of a command by themselves. tests/shell runs them in real shells.</summary>
public sealed class ShownCommandsTests
{
    [Theory]
    [InlineData("zsh", "whence -p")]
    [InlineData("bash", "type -P")]
    public void Zsh_and_bash_get_a_function_for_every_program(string shell, string find) => Assert.Equal($$"""
        if {{find}} df >/dev/null; then
          function df { _cui_show df "$@"; }
        fi
        if {{find}} docker >/dev/null; then
          function docker {
            case "${1-} ${2-} " in
              "ps "*|"compose ps "*) _cui_show docker "$@" ;;
              *) command docker "$@" ;;
            esac
          }
        fi
        """, Functions(shell, "df,docker ps,docker compose ps"));

    [Fact]
    public void Fish_gets_a_function_for_every_program() => Assert.Equal("""
        if command -sq df
            function df
                if isatty stdout
                    command df $argv | command cui show
                    return $pipestatus[1]
                end
                command df $argv
            end
        end
        if command -sq docker
            function docker
                switch "$argv[1..2] "
                    case 'ps *' 'compose ps *'
                        if isatty stdout
                            command docker $argv | command cui show
                            return $pipestatus[1]
                        end
                end
                command docker $argv
            end
        end
        """, Functions("fish", "df,docker ps,docker compose ps"));

    [Fact]
    public void PowerShell_gets_the_list_for_the_key_Enter() =>
        Assert.Contains("-Key Enter -BriefDescription 'cui: show' -ScriptBlock { Add-CuiShow 'docker ps', 'Get-Service' }\n", Run("init", "powershell", "--show", " docker  ps , Get-Service"));

    [Theory]
    [InlineData("docker,docker ps")]
    [InlineData("docker ps,docker")]
    [InlineData(" docker ,, docker  ps ,")]
    public void A_program_alone_stands_for_all_its_commands(string list) => Assert.Equal(Functions("zsh", "docker"), Functions("zsh", list));

    [Theory]
    [InlineData("df,ps,'docker ps'")] // the list as the message writes it, in quotes itself
    [InlineData(" 'df' , \"ps\",docker ps")]
    public void A_command_can_have_quotes(string list) => Assert.Equal(Functions("zsh", "df,ps,docker ps"), Functions("zsh", list));

    [Theory]
    [InlineData("zsh")]
    [InlineData("bash")]
    [InlineData("fish")]
    [InlineData("powershell")]
    public void Keys_and_commands_can_stand_together(string shell)
    {
        string script = Run("init", shell), show = Run("init", shell, "--show", "df"), keys = Run("init", shell, "--keys"), both = Run("init", shell, "--keys", "--show", "df");
        Assert.StartsWith(script, show);
        Assert.StartsWith(show, both);
        Assert.Equal(both.Length - show.Length, keys.Length - script.Length);
        Assert.All([script, show, keys, both], text => Assert.DoesNotContain("# --", text));
        Assert.DoesNotContain("<commands>", both);
        Assert.DoesNotContain("\r", both);
        // Nobody who wants no tables gets a function that nobody calls.
        Assert.DoesNotContain("_cui_show()", script);
        Assert.DoesNotContain("-Key Enter", keys);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" , ")]
    [InlineData("df;ls")]
    [InlineData("$(ls)")]
    [InlineData("`ls`")]
    [InlineData("df|cat")]
    [InlineData("'df")]
    [InlineData("df'")]
    [InlineData("'df\"")]
    [InlineData("''")]
    [InlineData("a\"b")]
    [InlineData("/bin/df")]
    [InlineData("-x")]
    [InlineData("naïve")]
    [InlineData("docker *")]
    [InlineData("df,cui table")] // it shows its own output
    [InlineData("command")] // the functions need it
    [InlineData("type")]
    [InlineData("whence")]
    [InlineData("isatty")]
    [InlineData("cd")] // a function would go to the folder in another process
    [InlineData("df,jobs")]
    [InlineData("kill")]
    public void Only_commands_that_print_rows_come_into_the_script(string list) =>
        Assert.Contains("must be commands that print rows, with commas between them, such as df,ps,'docker ps', not", string.Join(' ', Wrong("init", "zsh", "--show", list).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)));

    [Theory]
    [InlineData("apt-get")]
    [InlineData("g++")]
    [InlineData("python3.15 -m")] // only the first word cannot be an option
    [InlineData("_own")]
    public void Names_can_have_signs(string list) => Assert.Contains($"function {list.Split(' ')[0]} {{", Functions("bash", list));

    /// <summary>What "--show" adds, without the function that all of them call.</summary>
    private static string Functions(string shell, string list)
    {
        string script = Run("init", shell, "--show", list);
        return script[script.IndexOf(shell == "fish" ? "\nif command -sq " : "\nif ", script.IndexOf("On the terminal the output of a command becomes a table", StringComparison.Ordinal), StringComparison.Ordinal)..].TrimStart('\n');
    }
}
