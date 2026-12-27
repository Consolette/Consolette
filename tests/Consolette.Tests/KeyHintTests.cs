using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>The line below a question in windows of every width: which keys stay when not all of them fit.</summary>
public class KeyHintTests
{
    private static readonly (string, string)[] Select = [("↑↓", "move"), ("Enter", "choose"), ("Esc", "cancel"), ("type", "to filter")];

    private static readonly (string, string)[] Many = [("↑↓", "move"), ("Space", "choose"), ("Enter", "done"), ("Ctrl+A", "all"), ("Esc", "cancel")];

    [Theory]
    [InlineData(80, "↑↓ move   Enter choose   Esc cancel   type to filter")]
    [InlineData(40, "↑↓ move   Enter choose   Esc cancel")]
    [InlineData(30, "Enter choose   Esc cancel")]
    [InlineData(24, "↑↓ move   Enter choose")]
    [InlineData(8, "↑↓ move")]
    [InlineData(3, "")]
    public void The_way_out_is_worth_more_than_the_arrows(int width, string expected) => Assert.Equal(expected, Shown(width, "", Select));

    [Theory]
    [InlineData(80, "↑↓ move   Space choose   Enter done   Ctrl+A all   Esc cancel")]
    [InlineData(55, "Space choose   Enter done   Ctrl+A all   Esc cancel")]
    [InlineData(45, "Space choose   Enter done   Esc cancel")]
    [InlineData(37, "↑↓ move   Space choose   Enter done")]
    public void Of_many_keys_the_last_ones_go_for_it(int width, string expected) => Assert.Equal(expected, Shown(width, "", Many));

    [Fact]
    public void The_text_in_front_needs_room_too() =>
        Assert.Equal("2 of 9   Enter choose   Esc cancel", Shown(40, "2 of 9", Select));

    [Theory]
    [InlineData(44, "0 of 5 chosen   Space choose   Enter done")]
    [InlineData(40, "Space choose   Enter done   Esc cancel")]
    [InlineData(20, "↑↓ move   Enter done")]
    public void How_to_finish_is_worth_more_than_the_text_in_front(int width, string expected) =>
        Assert.Equal(expected, Shown(width, "0 of 5 chosen", [("↑↓", "move"), ("Space", "choose"), ("Enter", "done"), ("Esc", "cancel")]));

    [Theory]
    [InlineData(TestLanguage.Long)]
    [InlineData(TestLanguage.Small)]
    public void No_line_is_wider_than_the_window(string language)
    {
        string before = UI.Language;
        try
        {
            TestLanguage.Use(language);
            for (int width = 0; width < 90; width++)
                foreach ((string, string)[] keys in new[] { Select, Many }) Assert.True(CharacterWidth.Width(Shown(width, "3", keys)) <= Math.Max(1, width));
        }
        finally
        {
            UI.Language = before;
        }
    }

    private static string Shown(int width, string before, (string, string)[] keys) =>
        string.Concat(PromptLook.Keys(width, before, UiThemes.Aurora, keys).Select(part => part.Text));
}
