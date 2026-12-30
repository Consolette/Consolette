namespace Consolette.Tests;

public class ObjectViewTests
{
    private sealed class Person
    {
        public string Name { get; init; } = "Ann";
        public string Password { get; init; } = "secret";
        public Person? Friend { get; set; }
        public int[] Numbers { get; init; } = [1, 2];
    }

    private sealed class Broken
    {
        public int Good => 1;
        public int Bad => throw new InvalidOperationException("not now");
    }

    private sealed class Shop
    {
        public Lazy<int> Orders { get; } = new(() => 12);
        public Lazy<Person> Owner { get; } = new(() => new Person { Friend = new Person() });
    }

    private sealed class Empty;

    [Fact]
    public void A_loop_ends_with_a_sign()
    {
        var ann = new Person();
        ann.Friend = new Person { Name = "Ian", Friend = ann };
        Shown.Is("""
            Person
            ├─ Name      "Ann"
            ├─ Password  ••••••
            ├─ Friend    Person
            │  ├─ Name      "Ian"
            │  ├─ Password  ••••••
            │  ├─ Friend    ↺ Person
            │  ╰─ Numbers   [1, 2]
            ╰─ Numbers   [1, 2]
            """, new ObjectView(ann).Hide("password"));
    }

    [Fact]
    public void A_property_that_throws_is_shown() => Shown.Is("""
        Broken
        ├─ Good  1
        ╰─ Bad   ✗ not now
        """, new ObjectView(new Broken()));

    [Fact]
    public void A_value_that_is_made_later_is_shown_when_it_is_there()
    {
        var shop = new Shop();
        Shown.Is("""
            Shop
            ├─ Orders  not created
            ╰─ Owner   not created
            """, new ObjectView(shop));
        Assert.False(shop.Orders.IsValueCreated); // looking at it does not do its work

        Assert.Equal((12, "Ann"), (shop.Orders.Value, shop.Owner.Value.Name));
        Shown.Is("""
            Shop
            ├─ Orders  12
            ╰─ Owner   Person  … 4 values
            """, new ObjectView(shop).Depth(1));
        Shown.Is("12", new ObjectView(shop.Orders));
        Shown.Is("not created", new ObjectView(new Lazy<int>(() => 5)));
    }

    [Theory]
    [InlineData(null, "null")]
    [InlineData(42, "42")]
    [InlineData("a\"b", "\"a\\\"b\"")]
    [InlineData(true, "true")]
    [InlineData(DayOfWeek.Friday, "Friday")]
    public void Simple_values_are_one_row(object? value, string expected) => Shown.Is(expected, new ObjectView(value));

    [Fact]
    public void Lists_and_dictionaries_count_what_is_hidden() => Shown.Is("""
        List<int>  5 items
        ├─ [0]  1
        ├─ [1]  2
        ╰─ … 3 more
        """, new ObjectView(new List<int> { 1, 2, 3, 4, 5 }).MaxItems(2));

    [Fact]
    public void A_list_without_an_end_ends()
    {
        static IEnumerable<int> Forever()
        {
            for (int i = 0; ; i++) yield return i;
        }

        string shown = Shown.Text(new ObjectView(Forever()).MaxItems(2));
        Assert.EndsWith("╰─ … more", shown);
    }

    [Fact]
    public void Nothing_inside_says_so()
    {
        Shown.Is("Empty  no values", new ObjectView(new Empty()));
        Shown.Is("List<string>  no items", new ObjectView(new List<string>()));
    }

    [Fact]
    public void Depth_folds() => Shown.Is("""
        Person
        ├─ Name      "Ann"
        ├─ Password  "secret"
        ├─ Friend    null
        ╰─ Numbers   int[]  … 2 items
        """, new ObjectView(new Person()).Depth(1));

    [Fact]
    public void The_type_is_the_title_of_a_pane() => Shown.Is("""
        ╭─ Person ─────────╮
        │ Name      語     │
        │ Password  secret │
        │ Friend    null   │
        │ Numbers   [1, 2] │
        ╰──────────────────╯
        """, new ObjectView(new Person { Name = "語" }).Style(ObjectStyles.Pane));

    [Fact]
    public void Changes_are_seen_when_it_is_drawn_again()
    {
        var list = new List<int> { 1 };
        var view = new ObjectView(list);
        Assert.Contains("1 item", Shown.Text(view));
        list.Add(2);
        Assert.Contains("2 items", Shown.Text(view));
    }

    [Fact]
    public void Dump_gives_the_value_back()
    {
        int length = 0;
        string shown = UI.Capture(() => length = UI.Dump("abc").Length);
        Assert.Equal((3, "\"abc\""), (length, shown.Trim()));
    }

    [Fact]
    public void Every_look_is_different() => Shown.Presets<ObjectStyle>(typeof(ObjectStyles), style => new ObjectView(new { Id = 7, Place = new { X = 1, Y = 2 } }).Style(style));
}
