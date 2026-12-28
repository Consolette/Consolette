using System.ComponentModel.DataAnnotations;
using Xunit;

namespace Consolette.Tests;

/// <summary>Forms that fill a class or a record of the program.</summary>
public sealed class TypedFormTests
{
    public enum Role
    {
        User,
        SuperAdmin,
    }

    public sealed record User([Required] string Name, [Range(18, 99)] int Age, Role Role, bool SendNews, string? Note = null);

    public sealed class Settings
    {
        [Display(Name = "Server", Description = "Name or address", Order = 2)]
        public string Host { get; set; } = "localhost";

        [Range(1, 65535), Display(Order = 1)]
        public int Port { get; set; } = 80;

        public List<string> Tags { get; set; } = [];

        public string? Proxy { get; set; }

        public int? Limit { get; set; }

        [Display(AutoGenerateField = false)]
        public int Id { get; set; } = 7;

        public object? Other { get; set; }

        public int Computed => Port + 1;
    }

    public readonly record struct Money(decimal Amount);

    public sealed class Order
    {
        public Order(string code, Money price)
        {
            if (code == "x") throw new ArgumentException("The code x is taken.", nameof(code));
            (Code, Price) = (code, price);
        }

        public string Code { get; }

        public Money Price { get; }

        [EmailAddress(ErrorMessage = "This is no address")]
        public string? Mail { get; set; }
    }

    public sealed class Login
    {
        public required string User { get; set; }

        [DataType(DataType.Password)]
        public required string Key { get; set; }
    }

    public struct Point
    {
        public int X { get; set; }

        public int Y { get; set; }
    }

    private sealed class Hidden
    {
        private Hidden()
        {
        }

        public int X { get; set; }
    }

    private static T Asked<T>(Func<T> ask, Action<UiKeys> keys)
    {
        T? result = default;
        UI.Test(() => result = ask(), keys);
        return result!;
    }

    [Fact]
    public void One_line_fills_a_record()
    {
        User user = Asked(() => UI.Fill<User>("New user"), keys => keys.See("▸ Name").See("Send news").See("18 to 99")
            .Enter().See("Please type something").Type("Ann").Enter().Type("7").Enter().See("from 18 to 99").Backspace().Type("30").Enter()
            .Down().See("Super admin").Enter().Space().Enter().Enter().Enter());
        Assert.Equal(new User("Ann", 30, Role.SuperAdmin, true), user);
    }

    public sealed class Trip
    {
        public List<string> Tags { get; set; } = ["old", "Paris, France", "a \"b\"", " x"];

        public string[]? Names { get; set; }

        public int[] Sizes { get; set; } = [1204, 2];

        public IReadOnlyList<decimal> Prices { get; set; } = [1.5m];

        public HashSet<string> Colors { get; set; } = [];

        public List<DayOfWeek> Days { get; set; } = [DayOfWeek.Monday];

        public Role[] Roles { get; set; } = [];

        // Nobody can type these.
        public byte[] Picture { get; set; } = [1, 2];

        public List<Point> Points { get; set; } = [new()];

        public Dictionary<string, string> More { get; set; } = [];

        public Lazy<string>? Late { get; set; }
    }

    public sealed record Tagged(string Name, List<string> Tags, [MinLength(2, ErrorMessage = "Two, please")] string[] Two);

    [Fact]
    public void A_list_of_simple_values_is_one_line_with_commas()
    {
        var trip = new Trip();
        List<string> tags = trip.Tags;
        Recording shown = UI.Test(() => UI.Fill("Trip", trip), keys => keys
            .See("Tags     old, \"Paris, France\", a \"b\",").See("Names    with commas between them").See("Sizes    1204, 2").See("Prices   1.5").See("Days     Monday")
            .Look(window => Assert.All(new[] { "Picture", "Points", "More", "Late" }, name => Assert.False(window.Contains(name))))
            .Enter().Enter() // Tags and Names stay as they are
            .Type(", x").Enter().See("\"x\": Please type a whole number").Backspace().Type("7,").Enter()
            .Type(", 2").Enter()
            .Type("red, \"dark, blue\", red").Enter()
            .Type(", sunday").Enter()
            .Type("boss").Enter().See("\"boss\": Please type one of these: ").Backspace(4).Type("super-admin, User").Enter()
            .Enter());
        Assert.Same(tags, trip.Tags);
        Assert.Equal(["old", "Paris, France", "a \"b\"", " x"], tags);
        Assert.Null(trip.Names);
        Assert.Equal([1204, 2, 7], trip.Sizes);
        Assert.Equal([1.5m, 2m], trip.Prices);
        Assert.Equal(["red", "dark, blue"], trip.Colors);
        Assert.Equal([DayOfWeek.Monday, DayOfWeek.Sunday], trip.Days);
        Assert.Equal([Role.SuperAdmin, Role.User], trip.Roles);
    }

    [Fact]
    public void An_empty_line_is_an_empty_list_and_the_checks_of_the_property_count()
    {
        Tagged made = Asked(() => UI.Fill<Tagged>("New"), keys => keys.Type("Ann").Enter().Enter().Type("a").Enter().See("Two, please").Type(", b").Enter().Enter());
        Assert.Equal("Ann", made.Name);
        Assert.Empty(made.Tags);
        Assert.Equal(["a", "b"], made.Two);
        var trip = new Trip();
        Asked(() => new Form<Trip>("Trip", trip).Field(t => t.Sizes).Ask(), keys => keys.Backspace(7).Enter().Enter());
        Assert.Empty(trip.Sizes);
        PipeTests.With("a,\"b, c\" , \"\", \"d\" e,,\n", () => trip = new Form<Trip>("Trip").Field(t => t.Tags).Ask());
        Assert.Equal(["a", "b, c", "", "\"d\" e"], trip.Tags);
    }

    [Fact]
    public void The_fields_can_be_chosen_with_the_properties()
    {
        User user = Asked(() => new Form<User>("New user").Text(u => u.Name, x => x.Required("Who?")).Number(u => u.Age, x => x.Range(20, 30)).Select(u => u.Role).Ask(),
            keys => keys.Look(window => Assert.False(window.Contains("news"))).Enter().See("Who?").Type("Ian").Enter().Type("21").Enter().Enter().Enter());
        Assert.Equal(new User("Ian", 21, Role.User, false), user);
    }

    [Fact]
    public void An_object_that_can_change_gets_the_values_itself()
    {
        var settings = new Settings { Host = "db1", Limit = 5 };
        Settings same = Asked(() => UI.Fill("Settings", settings), keys => keys.See("db1").Type("81").Backspace(2).Type("8").Enter().Type("0").Enter().Enter().Enter().Backspace().Enter().Enter());
        Assert.Same(settings, same);
        Assert.Equal((808, "db10", null, null, 7), (settings.Port, settings.Host, settings.Limit, settings.Proxy, settings.Id));
    }

    [Fact]
    public void Esc_changes_nothing()
    {
        var settings = new Settings { Host = "db1" };
        UI.Test(() => Assert.Throws<OperationCanceledException>(() => UI.Fill("Settings", settings)), keys => keys.Tab().Type("x").Escape());
        Assert.Equal("db1", settings.Host);
    }

    [Fact]
    public void A_record_that_is_changed_comes_back_as_a_new_one()
    {
        var before = new User("Ann", 30, Role.SuperAdmin, true, "old");
        User after = Asked(() => UI.Fill("Profile", before), keys => keys.Type("!").Enter().Enter().Enter().Enter().Enter().Enter());
        Assert.Equal("Ann", before.Name);
        Assert.Equal(before with { Name = "Ann!" }, after);
        after = Asked(() => new Form<User>("Age", before).Number(u => u.Age).Ask(), keys => keys.Backspace().Type("1").Enter().Enter());
        Assert.Equal(before with { Age = 31 }, after); // the values without a field stay
    }

    [Fact]
    public void Labels_help_and_order_come_from_the_attributes()
    {
        string picture = new Form<Settings>("Settings").ToText();
        Assert.True(picture.IndexOf("Port", StringComparison.Ordinal) < picture.IndexOf("Server", StringComparison.Ordinal));
        Assert.True(picture.IndexOf("Server", StringComparison.Ordinal) < picture.IndexOf("Proxy", StringComparison.Ordinal));
        Assert.DoesNotContain("Id", picture);
        Assert.DoesNotContain("Other", picture);
        Assert.DoesNotContain("Computed", picture);
        Assert.Contains("Name or address", new Form<Settings>("x").Text(s => s.Host).ToText());
    }

    [Fact]
    public void Lists_fill_collections_and_can_follow_the_object()
    {
        var settings = new Settings { Tags = ["b"] };
        Asked(() => new Form<Settings>("Settings", settings).Number(s => s.Port).SelectMany(s => s.Tags, ["a", "b"])
                .Select(s => s.Host, s => s.Port == 443 ? ["safe"] : ["fast", "slow"]).Text(s => s.Proxy).When(s => s.Tags.Contains("a")).Ask(),
            keys => keys.Look(window => Assert.False(window.Contains("Proxy"))).Backspace(2).Type("443").Enter().Space().See("Proxy").Enter().See("safe").Enter().Type("p").Enter().Enter());
        Assert.Equal(["a", "b"], settings.Tags);
        Assert.Equal(("safe", "p"), (settings.Host, settings.Proxy));
    }

    [Fact]
    public void The_words_of_a_constructor_and_of_a_check_are_shown()
    {
        UI.Values.For<Money>().Show(m => m.Amount + " EUR").Read(text => decimal.TryParse(text, out decimal amount) ? new Money(amount) : throw new FormatException("This is no amount"));
        Order order = Asked(() => UI.Fill<Order>("Order"), keys => keys.Type("x").Enter().Type("a").Enter().See("no amount").Backspace().Type("5").Enter().Type("me").Enter().See("no address")
            .Type("@home.org").Enter().Enter().See("The code x is taken.").Look(window => Assert.False(window.Contains("Parameter"))).Up(3).Type("y").Tab(3).Enter());
        Assert.Equal(("xy", 5m, "me@home.org"), (order.Code, order.Price.Amount, order.Mail));
    }

    [Fact]
    public void An_empty_text_is_checked_only_when_it_is_required()
    {
        UI.Values.For<Money>().Read(text => new Money(decimal.Parse(text, System.Globalization.CultureInfo.InvariantCulture)));
        Order order = Asked(() => UI.Fill<Order>("Order"), keys => keys.Type("a").Enter().Type("5").Enter().Enter().Enter());
        Assert.Null(order.Mail); // and it stays null
    }

    [Fact]
    public void A_password_of_the_object_is_not_shown()
    {
        var login = new Login { User = "ann", Key = "horse" };
        Asked(() => UI.Fill("Log in", login), keys => keys.See("Enter keeps the old one").Look(window => Assert.False(window.Contains("horse"))).Enter().Enter().Enter());
        Assert.Equal("horse", login.Key);
    }

    [Fact]
    public void Structs_and_pages_work_too()
    {
        Point point = Asked(() => new Form<Point>("Point").Page("X").Number(p => p.X).Page("Y").When(p => p.X > 5).Number(p => p.Y).Ask(), keys => keys.Type("9").Enter().Type("4").Enter().Enter());
        Assert.Equal((9, 4), (point.X, point.Y));
    }

    [Fact]
    public void The_other_properties_can_follow_the_chosen_ones()
    {
        string picture = new Form<Settings>("x").Text(s => s.Proxy).Rest().ToText();
        Assert.True(picture.IndexOf("Proxy", StringComparison.Ordinal) < picture.IndexOf("Port", StringComparison.Ordinal));
        Assert.Contains("Limit", picture);
    }

    [Fact]
    public void Mistakes_of_the_program_have_clear_words()
    {
        string other = "";
        Assert.Contains("u => u.Name", Assert.Throws<ArgumentException>(() => new Form<User>().Text(u => u.Name.Trim())).Message);
        Assert.Contains("u => u.Name", Assert.Throws<ArgumentException>(() => new Form<User>().Text(_ => other)).Message);
        Assert.Contains("cannot be set", Assert.Throws<ArgumentException>(() => new Form<Settings>().Number(s => s.Computed)).Message);
        Assert.Contains("no question", Assert.Throws<ArgumentException>(() => new Form<Settings>().Field(s => s.Other)).Message);
        Assert.Contains("no public constructor", Assert.Throws<InvalidOperationException>(() => new Form<Hidden>("x")).Message);
    }

    [Fact]
    public void A_pipe_fills_a_record_too()
    {
        User? user = null;
        PipeTests.With("Ann\n30\nSuperAdmin\nyes\nhello\n", () => user = UI.Fill<User>("New user"));
        Assert.Equal(new User("Ann", 30, Role.SuperAdmin, true, "hello"), user);
    }

    [Fact]
    public async Task It_waits_without_blocking_the_thread()
    {
        Point point = default;
        await UI.Test(async () => point = await UI.FillAsync<Point>("Point"), keys => keys.Type("1").Enter().Type("2").Enter().Enter());
        Assert.Equal((1, 2), (point.X, point.Y));
    }
}
