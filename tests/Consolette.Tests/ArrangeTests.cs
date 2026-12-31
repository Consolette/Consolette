using Xunit;

namespace Consolette.Tests;

/// <summary>A list that the user brings into an order.</summary>
public sealed class ArrangeTests
{
    private static Arrange<string> List() => new Arrange<string>("Most important first").Items("speed", "looks", "size", "price");

    private static string Order(Arrange<string> list) => string.Join(" ", list.Order);

    [Fact]
    public void Space_takes_an_item_and_the_arrows_move_it()
    {
        IReadOnlyList<string> order = [];
        Recording shown = UI.Test(() => order = UI.Arrange("Most important first", ["speed", "looks", "size"]), keys => keys
            .See("1. speed").Down().Down().Space().See("↕ 3. size").Up().Up().See("↕ 1. size").Space().See("❯ 1. size").Down().Enter());
        Assert.Equal(["size", "speed", "looks"], order);
        Assert.Equal("✓ Most important first  size, speed, looks", shown.Text);
    }

    [Fact]
    public void Its_picture_shows_the_places()
    {
        Shown.Is("""
            ? Most important first
              1. speed
            ❯ 2. looks
              3. size
              4. price
              ↑↓ move   Space take   Enter done   Esc cancel   type to filter
            """, List().Press(ConsoleKey.DownArrow), 70);
        Shown.Is("""
            ? Most important first
            ↕ 1. speed
              2. looks
              3. size
              4. price
              ↑↓ move   Space put down   Enter done   Esc back
            """, List().Press(ConsoleKey.Spacebar), 70);
        string ascii = List().Style(SelectStyles.Ascii).Press(ConsoleKey.Spacebar).ToText();
        Assert.All(ascii.Where(c => c != '\n'), c => Assert.InRange(c, ' ', '~'));
        Assert.Contains("* 1. speed", ascii);
    }

    [Fact]
    public void Escape_puts_the_item_back()
    {
        Arrange<string> list = List().Press(ConsoleKey.Spacebar).Press(ConsoleKey.End);
        Assert.Equal("looks size price speed", Order(list));
        list.Press(ConsoleKey.Escape);
        Assert.Equal("speed looks size price", Order(list));
        Assert.False(list.IsCancelled);
        Assert.True(list.Press(ConsoleKey.Escape).IsCancelled);
    }

    [Fact]
    public void Control_and_an_arrow_move_at_once_and_digits_are_places()
    {
        Assert.Equal("looks speed size price", Order(List().Press(ConsoleKey.DownArrow, ConsoleModifiers.Control)));
        Assert.Equal("price speed looks size", Order(List().Press(ConsoleKey.End).Press(ConsoleKey.UpArrow, ConsoleModifiers.Alt).Press(ConsoleKey.UpArrow, ConsoleModifiers.Alt).Press(ConsoleKey.UpArrow, ConsoleModifiers.Alt)));
        Assert.Equal("size speed looks price", Order(List().Type("31")));
        Assert.Equal("speed looks size price", Order(List().Press(ConsoleKey.UpArrow, ConsoleModifiers.Control))); // it is the first one already
    }

    [Fact]
    public void Typing_finds_the_item_to_move()
    {
        Arrange<string> list = List().Type("pri");
        Assert.Equal(["price"], list.FilteredItems);
        list.Press(ConsoleKey.Tab).Press(ConsoleKey.UpArrow);
        Assert.Equal(string.Empty, list.FilterText);
        Assert.Equal("speed looks price size", Order(list));
    }

    [Fact]
    public void It_is_a_field_of_a_form_and_starts_with_the_order_of_before()
    {
        FormAnswers? answers = null;
        UI.Test(() => answers = new Form("Plan").Question("Order", List().Default(["price", "size"])).Question("Name", new TextBox("Name")).Ask(),
            keys => keys.See("1. price").Space().Down().Tab().Type("x").Enter().Enter());
        Assert.Equal(["size", "price", "speed", "looks"], answers!.Items<string>("Order"));
    }

    [Fact]
    public void The_order_of_before_waits_for_all_items()
    {
        Arrange<string> list = new Arrange<string>("Most important first").Default(["price", "speed"]).Items("speed", "looks").Items("size", "price");
        Assert.Equal("speed price looks size", Order(list.Press(ConsoleKey.DownArrow, ConsoleModifiers.Control))); // the first key moves the first item
        Assert.Equal("price speed looks size", Order(list.Reset()));
        Assert.Equal("size price speed looks", Order(list.Default(["size", "price"])));
    }

    [Fact]
    public void In_a_pipe_the_line_has_the_first_places() => PipeTests.With("size, 1\n\nmars\n", () =>
    {
        Assert.Equal(["size", "speed", "looks", "price"], List().Ask());
        Assert.Equal(["speed", "looks", "size", "price"], List().Ask());
        Assert.Contains("\"mars\"", Assert.Throws<InvalidOperationException>(() => List().Ask()).Message);
    });

    [Fact]
    public void Groups_and_empty_lists()
    {
        Assert.Contains("no groups", Assert.Throws<InvalidOperationException>(() => List().Group("More", "x").ToText()).Message);
        UI.Test(() => Assert.Empty(UI.Arrange("Order", Array.Empty<string>())));
        Arrange<string> list = List().Press(ConsoleKey.DownArrow, ConsoleModifiers.Control);
        Assert.Equal("speed looks size price", Order(list.Reset()));
    }
}
