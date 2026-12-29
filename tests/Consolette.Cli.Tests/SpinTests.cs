using Consolette.Cli;

namespace Consolette.Cli.Tests;

/// <summary>How the spinner of <c>cui spin</c> looks. That it moves is checked in a real terminal, by tests/shell/shell_check.py.</summary>
public class SpinTests
{
    [Fact]
    public void Nothing_is_chosen_without_an_option() => Assert.Null(LiveCommands.LookOf(null, null, null));

    [Fact]
    public void Icons_stand_with_a_comma_between_them()
    {
        SpinnerStyle look = LiveCommands.LookOf(null, "◐, ◓ ,◑,◒", null)!;
        Assert.Equal(["◐", "◓", "◑", "◒"], look.Frames);
        Assert.Equal(150, look.Interval);
        Assert.Equal(["🌍"], LiveCommands.LookOf(null, "🌍", null)!.Frames);
        Assert.Equal(["Reading", "Thinking"], LiveCommands.LookOf(null, "Reading,Thinking", null)!.Frames);
    }

    [Fact]
    public void The_time_of_an_icon_works_with_every_look()
    {
        Assert.Equal(40, LiveCommands.LookOf(null, "a,b", 40)!.Interval);
        SpinnerStyle moon = LiveCommands.LookOf(SpinnerStyles.Moon, null, 40)!;
        Assert.Equal((40, SpinnerStyles.Moon.Frames), (moon.Interval, moon.Frames));
        SpinnerStyle usual = LiveCommands.LookOf(null, null, 40)!;
        Assert.Equal((40, SpinnerStyles.Dots.Frames), (usual.Interval, usual.Frames));
        Assert.Same(SpinnerStyles.Moon, LiveCommands.LookOf(SpinnerStyles.Moon, null, null));
    }

    [Fact]
    public void A_command_with_own_icons_can_be_read_in_a_pipe()
    {
        string[] words = ["spin", "Upload", "--icons", "🌍,🌎", "--interval", "100", "--", "dotnet", "--version"];
        UiAppResult result = Program.App(words).Test(words);
        Assert.Equal((0, ""), (result.ExitCode, result.Output));
        Assert.StartsWith("▸ Upload\n✓ Upload  ", result.Errors.ReplaceLineEndings("\n"), StringComparison.Ordinal); // the output is only for the command
    }

    [Theory]
    [InlineData("✗ --icons needs at least one icon, for example --icons ◐,◓,◑,◒", "--icons", " , ")]
    [InlineData("✗ --icons needs at least one icon, for example --icons ◐,◓,◑,◒", "--icons", "")]
    [InlineData("✗ Give --style or --icons, not both.", "--icons", "a,b", "--style", "Moon")]
    [InlineData("✗ Picture 2 of the spinner has more than one line.", "--icons", "a,b\nc")]
    [InlineData("✗ --interval must be more than 0, not \"0\".\nHelp: cui spin --help", "--interval", "0")]
    public void A_wrong_look_is_said_before_the_command_runs(string message, params string[] options) =>
        Assert.Equal(message, Cui.Wrong(["spin", "Upload", .. options, "--", "dotnet", "--version"]).ReplaceLineEndings("\n").TrimEnd());

    [Fact]
    public void The_help_shows_how_to_write_the_icons()
    {
        string help = Cui.Run("spin", "--help");
        Assert.Contains("-i, --icons <a,b>", help, StringComparison.Ordinal);
        Assert.Contains("cui spin Deploying --icons 🌑,🌓,🌕,🌗 -- ./deploy.sh", help, StringComparison.Ordinal);
    }
}
