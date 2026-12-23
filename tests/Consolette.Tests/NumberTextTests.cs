using System.Globalization;
using Xunit;

namespace Consolette.Tests;

/// <summary>Numbers that people type or paste: understood or refused, and never changed in silence.</summary>
public sealed class NumberTextTests
{
    /// <summary>A culture like in Spain or Germany. The tests run without the data of real ones.</summary>
    private static readonly CultureInfo Comma = Culture(",", "."), Point = CultureInfo.InvariantCulture;

    private static CultureInfo Culture(string point, string group)
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        (culture.NumberFormat.NumberDecimalSeparator, culture.NumberFormat.NumberGroupSeparator) = (point, group);
        return culture;
    }

    /// <summary>Runs something on a computer with this culture, and in a program that uses <paramref name="own"/> for its numbers.</summary>
    private static void In(CultureInfo culture, Action run, CultureInfo? own = null)
    {
        (CultureInfo before, CultureInfo ownBefore) = (CultureInfo.CurrentCulture, UI.Culture);
        (CultureInfo.CurrentCulture, UI.Culture) = (culture, own ?? culture);
        try
        {
            run();
        }
        finally
        {
            (CultureInfo.CurrentCulture, UI.Culture) = (before, ownBefore);
        }
    }

    private static string Decimal(string typed) => Answers.TryParse(typed, out decimal number, out string problem) ? number.ToString(CultureInfo.InvariantCulture) : problem;

    private static string Whole(string typed) => Answers.TryParse(typed, out int number, out string problem) ? number.ToString(CultureInfo.InvariantCulture) : problem;

    [Theory]
    [InlineData("1,234.50", "1234.50")]
    [InlineData("1.234,50", "1234.50")]
    [InlineData("1,234,567", "1234567")]
    [InlineData("1.234.567", "1234567")]
    [InlineData("1 234 567,5", "1234567.5")]
    [InlineData("1\u00a0234,5", "1234.5")]
    [InlineData("1'234.5", "1234.5")]
    [InlineData("1,5", "1.5")]
    [InlineData("0,125", "0.125")]
    [InlineData("1234,567", "1234.567")]
    [InlineData(".5", "0.5")]
    [InlineData("+7", "7")]
    [InlineData("\u22127.5", "-7.5")]
    [InlineData("1e3", "1000")]
    [InlineData("2.5E-3", "0.0025")]
    [InlineData("1e-400", "This number is too small")]
    [InlineData("1e400", "This number is too big")]
    [InlineData("192.168.1.5", "Please type a number")]
    [InlineData("1,23,4", "Please type a number")]
    [InlineData("12 34", "Please type a number")]
    [InlineData("1,234.5.6", "Please type a number")]
    [InlineData("1.234 567", "Please type a number")]
    [InlineData("5-3", "Please type a number")]
    [InlineData("e3", "Please type a number")]
    [InlineData("-", "Please type a number")]
    public void A_number_is_read_or_refused(string typed, string expected)
    {
        Assert.Equal(expected, Decimal(typed));
        In(Comma, () => Assert.Equal(expected, Decimal(typed)));
        In(Comma, () => Assert.Equal(expected, Decimal(typed)), CultureInfo.InvariantCulture);
    }

    [Fact]
    public void One_sign_before_three_digits_follows_the_culture()
    {
        Assert.Equal("1234", Decimal("1,234"));
        Assert.Equal("1.234", Decimal("1.234"));
        In(Comma, () =>
        {
            Assert.Equal("1.234", Decimal("1,234"));
            Assert.Equal("1234", Decimal("1.234"));
            Assert.Equal("1234", Whole("1.234"));
        });
        // In France a point is neither of them.
        In(Culture(",", "\u202f"), () => Assert.Equal("1.234", Decimal("1.234")));
        In(Comma, () => Assert.Equal("1234", Decimal("1.234")), own: Culture(",", "\u202f"));
    }

    [Fact]
    public void When_the_program_and_the_computer_have_different_signs_nobody_guesses() => In(Comma, () =>
    {
        Assert.Equal("\"1.234\" can be two numbers. Please type 1234 or 1.2340", Decimal("1.234"));
        Assert.Equal("\"1,234\" can be two numbers. Please type 1234 or 1.2340", Decimal("1,234"));
        Assert.Equal("1.2340", Decimal("1.2340"));
        Assert.Equal("1234", Whole("1,234"));
        Assert.Equal("1234", Whole("1.234"));
    }, CultureInfo.InvariantCulture);

    [Theory]
    [InlineData("1,234", "1234")]
    [InlineData("1 000", "1000")]
    [InlineData("5.00", "5")]
    [InlineData("2.5", "Please type a whole number")]
    [InlineData("1e3", "Please type a whole number")]
    [InlineData("3000000000", "This number is too big")]
    public void A_whole_number_has_no_decimal_places(string typed, string expected) => Assert.Equal(expected, Whole(typed));

    [Fact]
    public void The_field_for_a_number_shows_what_it_does_not_understand()
    {
        Shown.Is("✓ Price  1234.50", new NumberBox<decimal>("Price").Type("1,234.50").Press(ConsoleKey.Enter));
        Shown.Is("✓ Exp  1000", new NumberBox<double>("Exp").Type("1e3").Press(ConsoleKey.Enter));
        Assert.Contains("✗ Please type a whole number", new NumberBox("Whole").Type("2.5").Press(ConsoleKey.Enter).ToText());
        Assert.Contains("✗ Please type a number", new NumberBox<double>("V").Type("192.168.1.5").Press(ConsoleKey.Enter).ToText());
        Assert.Contains("✗ Please type a whole number", new Form("F").Number("a", "Age").Type("1.5").Press(ConsoleKey.Enter).ToText());
        Assert.Contains("not below 0", new NumberBox<uint>("N").Type("-5").Press(ConsoleKey.Enter).ToText());
    }

    [Fact]
    public void The_unit_may_be_pasted_too()
    {
        PipeTests.With("1,234.50 €\n12gb\n", () =>
        {
            Assert.Equal(1234.50m, new NumberBox<decimal>("Price").Unit("€").Ask());
            Assert.Equal(12, new NumberBox("Memory").Unit("GB").Ask());
        });
    }

    [Fact]
    public void A_field_reads_the_number_that_it_has_written()
    {
        foreach (double number in new[] { 1e-7, 1e20, 1.234, 0.1 + 0.2, 1e300, -2.5e-9, double.MaxValue, double.Epsilon })
        {
            foreach ((CultureInfo computer, CultureInfo program) in new[] { (Point, Point), (Comma, Comma), (Comma, Point) })
            {
                In(computer, () =>
                {
                    NumberBox<double> box = new NumberBox<double>("Rate").StartWith(NumberText.WriteForField(number)).Press(ConsoleKey.Enter);
                    Assert.True(box.IsAnswered, box.ToText());
                    Assert.Equal(number, box.Answer);
                }, program);
            }
        }

        Assert.Equal("0.0000001", Answers.Text(1e-7));
        Assert.Equal("100000000000000000000", Answers.Text(1e20));
        In(Comma, () => Shown.Is("✓ Rate  1,234", new NumberBox<double>("Rate").Type("1,234").Press(ConsoleKey.Enter)));
    }

    [Fact]
    public void Steps_do_not_leave_the_round_numbers()
    {
        Shown.Is("✓ Rate  0.00001", new NumberBox<double>("Rate").Step(0.00001).Press(ConsoleKey.UpArrow).Press(ConsoleKey.Enter));
        Shown.Is("✓ Rate  100000000000000000000", new NumberBox<double>("Rate").Default(1e20).Press(ConsoleKey.UpArrow).Press(ConsoleKey.Enter));
        NumberBox<double> box = new NumberBox<double>("Rate").Range(0, 1).Step(0.1);
        for (int i = 1; i <= 8; i++) Assert.Equal(i / 10.0, box.Press(ConsoleKey.UpArrow).Value);
        Assert.Equal(0.7, new NumberBox<double>("Rate").Step(0.07).Press(ConsoleKey.PageUp).Value);
        Assert.Equal(0.3f, new NumberBox<float>("Rate").Step(0.1f).Press(ConsoleKey.UpArrow).Press(ConsoleKey.UpArrow).Press(ConsoleKey.UpArrow).Value);
    }

    [Fact]
    public void A_slider_does_not_lose_signs()
    {
        Assert.Contains("Please choose a whole number", new Slider("Volume").Type("2.5").Press(ConsoleKey.Enter).ToText());
        PipeTests.With("1,234.5\n", () => Assert.Equal(1234.5, new Slider<double>("Price").Range(0, 5000).Ask()));
    }
}
