namespace Consolette.Tests;

/// <summary>Values that are not on the command line and are asked for.</summary>
public class MissingValueTests
{
    private enum Place
    {
        Test,
        Production,
    }

    private static string _got = "";

    private static UiCommandBase App() => UI.App("ship", "Ships things")
        .Argument<string>("name", "What to ship").Ask()
        .Option<Place>("to", "Where to?").Ask()
        .Option("count|n", "How many?", 2).Between(1, 9).Ask()
        .Flag("fast", "Fast?").Ask("Take the fast way?")
        .Do((name, to, count, fast) => _got = $"{name} {to} {count} {fast}");

    private static (int Code, string Got, Recording Screen) Run(string line, Action<UiKeys>? keys = null)
    {
        int code = -1;
        _got = "";
        Recording screen = UI.Test(() => code = App().Run(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)), keys);
        return (code, _got, screen);
    }

    [Fact]
    public void Every_missing_value_gets_a_question_that_fits()
    {
        var (code, got, _) = Run("", k => k
            .See("? What to ship").Type("apples").Enter()
            .See("Where to?").See("production").Down().Enter()
            .See("How many? (2)").Type("12").Enter().See("Must be from 1 to 9, not \"12\".").Backspace().Enter()
            .See("Take the fast way?").Type("y"));
        Assert.Equal((0, "apples Production 1 True"), (code, got));
    }

    [Fact]
    public void What_is_given_is_not_asked_and_enter_takes_the_usual_value()
    {
        Assert.Equal("apples Test 2 False", Run("apples --to test --fast=no", k => k.See("How many?").Enter()).Got);
        Assert.Equal("apples Test 5 True", Run("apples --to test -n 5 --fast").Got);
    }

    [Fact]
    public void Mistakes_come_before_questions_and_escape_ends_with_130()
    {
        Assert.Equal(2, Run("--to moon").Code);
        Assert.Equal((130, ""), (Run("", k => k.Escape()).Code, _got));
    }

    [Fact]
    public void Without_a_person_nothing_is_asked()
    {
        // app.Test has no keys, like a pipe.
        UiAppResult result = App().Test("--to test");
        Assert.Equal(2, result.ExitCode);
        Assert.Contains("<name> is missing.", result.Errors);
        Assert.Equal(0, App().Test("apples --to test").ExitCode);
        Assert.Equal("apples Test 2 False", _got);
        Assert.Contains("asked for if it is missing", App().Test("--help").Output.ReplaceLineEndings(" "));
    }

    [Fact]
    public void Several_values_and_secrets_are_asked_too()
    {
        string got = "";
        UiCommandBase app = UI.App("t", "")
            .Arguments<int>("numbers", "Which numbers?", 2).Ask()
            .Options<string>("tag", "Which tags?").OneOf("red", "green", "blue").Ask()
            .Option<string>("token", "Token").AskSecret()
            .Do((numbers, tags, token) => got = $"{string.Join('+', numbers)} {string.Join('+', tags)} {token}");
        Recording screen = UI.Test(() => app.Run([]), k => k
            .Type("4").Enter().See("At least 2, please").Type(" x").Enter().See("Needs a whole number, not \"x\".").Backspace().Type("7").Enter()
            .Space().Down(2).Space().Enter()
            .See("Token").Type("s3cret").Enter());
        Assert.Equal("4+7 red+blue s3cret", got);
        Assert.DoesNotContain("s3cret", screen.Text);
    }
}
