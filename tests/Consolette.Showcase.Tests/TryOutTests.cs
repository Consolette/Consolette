using Consolette.TryOut;

namespace Consolette.Showcase.Tests;

/// <summary>The program with which a person tries the library in a real window.</summary>
public sealed class TryOutTests : IDisposable
{
    private readonly string _file = Path.Combine(Path.GetTempPath(), $"try-{Guid.NewGuid():N}.txt");

    public void Dispose() => File.Delete(_file);

    private string Run(Action<UiKeys> keys, int width = 80, int height = 24)
    {
        UI.Test(() => new Tries(_ => { }).Run(_file), all =>
        {
            keys(all);
            all.See("Press a key to close").Enter();
        }, width, height);
        return File.ReadAllText(_file);
    }

    private static UiKeys Yes(UiKeys keys) => keys.See("Yes").Enter();

    [Fact]
    public void A_person_who_does_everything_gets_a_good_result()
    {
        string text = Run(keys =>
        {
            Yes(keys.See("東京"));
            Yes(keys);
            keys.Type("Leeds 42").Left(2).Type("1").Enter();
            keys.See("Your clipboard").Type("Ann lives in Leeds").Enter();
            keys.Down(2).Enter().See("space bar").Space().Down(3).Space().Enter();
            keys.Click("top left").Click("top right").Click("bottom left").Click("bottom right").See("✓ bottom right")
                .Wheel(5, 8, 20).See("❯ Room 40").Click("❯ Room 40", times: 2);
            keys.See("Pull the mouse").Drag(21, 0, 25, 0).Press(ConsoleKey.C, with: ConsoleModifiers.Control).Click("Copy").Press(ConsoleKey.V, with: ConsoleModifiers.Control).See("Copy  Leeds").Enter();
            keys.See("Make the window smaller").Escape();
            Yes(keys);
        });
        Assert.Contains("good     Signs and colors", text);
        Assert.Contains("good     Typing", text);
        Assert.Contains("good     Paste", text);
        Assert.Contains("good     Lists", text);
        Assert.Contains("good     Clicks and the wheel: 4 of 4 corners, Room 40", text);
        Assert.Contains("good     Mark with the mouse", text);
        Assert.Contains("skipped  Size of the window: the size stayed the same", text);
        Assert.Contains("good     Back in the terminal", text);
        Assert.DoesNotContain("BAD", text);
        Assert.DoesNotContain(Environment.UserName + Path.DirectorySeparatorChar, text);
    }

    [Theory]
    [InlineData(80, 24)]
    [InlineData(30, 12)]
    public void Esc_jumps_over_every_try(int width, int height)
    {
        string text = Run(keys => keys.Escape().Escape().Escape().Escape().Escape().Escape().Escape().Escape().Escape(), width, height);
        Assert.Equal(9, text.Split("skipped  ").Length - 1);
        Assert.DoesNotContain("BAD", text);
    }

    [Fact]
    public void What_is_wrong_stands_in_the_file()
    {
        string text = Run(keys => keys.Down().Enter().See("What did you see?").Type("the lines have gaps").Enter()
            .Escape().Type("Leeds").Enter().See("once more").Escape().Escape().Enter().See("once more").Escape().Click("top left").Escape().Type("Ann").Click("Copy").Type("Lee").Escape().Escape().Escape());
        Assert.Contains("BAD      Signs and colors: the lines have gaps", text);
        Assert.Contains("BAD      Typing: the program got \"Leeds\"", text);
        Assert.Contains("BAD      Lists: the program got Leeds", text);
        Assert.Contains("BAD      Clicks and the wheel: 1 of 4 corners, no room", text);
        Assert.Contains("BAD      Mark with the mouse: the program got \"Lee\"", text);
    }

    [Fact]
    public void Who_misread_the_text_may_do_it_once_more()
    {
        string text = Run(keys => keys.Escape().Escape()
            .See("1. Type the word and the number: Leeds 42").Type("142").Enter()
            .See("Not yet, the program got \"142\". Please do it once more. Esc goes on").Type("Leeds 42").Left(2).Type("1").Enter()
            .See("Your clipboard").Type("Ann").Enter().See("once more").Type("Evan").Enter()
            .Escape().Escape().Escape().Escape().Escape());
        Assert.Contains("good     Typing: the second time, first the program got \"142\"", text);
        Assert.Contains("BAD      Paste: the program got \"Evan\"", text);
    }

    [Fact]
    public void The_result_of_an_earlier_run_stays()
    {
        string second = Path.ChangeExtension(_file, null) + "-2.txt";
        File.WriteAllText(_file, "the first result");
        try
        {
            Assert.Equal("the first result", Run(keys => keys.Escape().Escape().Escape().Escape().Escape().Escape().Escape().Escape().Escape()));
            Assert.Contains("skipped  Typing", File.ReadAllText(second));
        }
        finally
        {
            File.Delete(second);
        }
    }

    [Fact]
    public void The_result_is_saved_elsewhere_when_the_folder_cannot_be_written()
    {
        string name = Path.GetFileName(_file), other = Path.Combine(Path.GetTempPath(), name);
        UI.Test(() => new Tries(_ => { }).Run(Path.Combine(Path.GetTempPath(), "no such folder", name)),
            keys => keys.Escape().Escape().Escape().Escape().Escape().Escape().Escape().Escape().Escape().Look(window => Assert.Contains(name, window.Text.ReplaceLineEndings("").Replace(" ", ""))).Enter());
        Assert.Contains("skipped  Typing", File.ReadAllText(other));
    }

    [Fact]
    public void Without_a_terminal_it_says_so_and_writes_nothing()
    {
        MemoryScreen pipe = MemoryScreen.Pipe();
        pipe.Run(() => Assert.False(new Tries(_ => { }).Run(_file)));
        Assert.Contains("needs a real window", pipe.Text);
        Assert.False(File.Exists(_file));
    }

    [Fact]
    public void The_size_is_good_after_one_step_in_each_direction()
    {
        var sizes = new SizeWatch();
        sizes.See(80, 24);
        Assert.Equal((false, false), (sizes.WasSmaller, sizes.WasLarger));
        sizes.See(60, 24);
        Assert.Equal((true, false), (sizes.WasSmaller, sizes.WasLarger));
        sizes.See(60, 40);
        Assert.Equal((true, true), (sizes.WasSmaller, sizes.WasLarger));
        Assert.Equal("from 60 × 24 to 80 × 40", sizes.ToString());
    }
}
