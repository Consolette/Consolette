namespace Consolette.Tests;

/// <summary>Own types: said once how they are shown and read, known everywhere.</summary>
public sealed class ValueKindTests : IDisposable
{
    private readonly record struct Money(decimal Amount, string Currency)
    {
        public static Money Parse(string text) =>
            text.Split(' ') is [var amount, var currency] ? new Money(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), currency) : throw new FormatException("A currency is missing");
    }

    private sealed record Region(string Name, string Code);

    private enum Size
    {
        Small,
        ExtraLarge,
    }

    private static readonly Region[] Regions = [new("London", "lo"), new("Leeds", "le")];

    public ValueKindTests() => UI.Values.For<Money>().Show(m => FormattableString.Invariant($"{m.Amount:0.00} {m.Currency}")).Read(Money.Parse).Wanted("an amount like 12.50 EUR").Right();

    public void Dispose() => UI.Values.Forget<Money>().Forget<Region>().Forget<DateOnly>().Forget<double>().Forget<Exception>();

    [Fact]
    public void Tables_lists_and_texts_show_the_value()
    {
        var price = new Money(5, "EUR");
        Assert.Equal(
            """
            ╭──────┬─────────────╮
            │ Name │ Price       │
            ├──────┼─────────────┤
            │ Tea  │    5.00 EUR │
            │ Car  │ 9000.00 EUR │
            ╰──────┴─────────────╯
            """,
            new Table("Name", "Price").Style(TableStyles.Rounded).Row("Tea", price).Row("Car", new Money(9000, "EUR")).ToText(40));
        Assert.Contains("5.00 EUR", new KeyValueList().Add("Price", price).ToText(40));
        Assert.Equal("costs 5.00 EUR", UI.Markup($"costs {price}").ToText(40));
        Assert.Contains("5.00 EUR", new Select<Money>("Pay?").Items(price, new Money(6, "EUR")).ToText(40));
        Assert.Equal("5.00 EUR, 6.00 EUR", UI.Markup($"{new[] { price, new Money(6, "EUR") }}").ToText(40));
    }

    [Fact]
    public void A_question_reads_the_value_and_says_what_is_wrong()
    {
        Money got = default;
        UI.Test(() => got = UI.Ask<Money>("Price"), k => k.Type("12").Enter().See("Please type an amount like 12.50 EUR").Backspace(2).Type("12.5 EUR").Enter());
        Assert.Equal(new Money(12.5m, "EUR"), got);

        UI.Test(() => got = UI.Ask("Price", new Money(3, "USD")), k => k.See("3.00 USD").Enter());
        Assert.Equal(new Money(3, "USD"), got);
    }

    [Fact]
    public void A_question_can_bring_its_own_reader()
    {
        UI.Values.Forget<Money>();
        Money got = default;
        UI.Test(() => got = UI.Ask("Price", Money.Parse, m => m.Currency), k => k.Type("12").Enter().See("A currency is missing").Type(" EUR").Enter());
        Assert.Equal(12, got.Amount);
        Assert.Contains("UI.Values.For<Money>().Read", Assert.Throws<InvalidOperationException>(() => UI.Test(() => UI.Ask<Money>("Price"), k => k.Type("1").Enter())).Message);
    }

    [Fact]
    public void Known_values_become_a_list()
    {
        Size size = default;
        UI.Test(() => size = UI.Ask<Size>("Size"), k => k.See("Extra large").Down().Enter());
        Assert.Equal(Size.ExtraLarge, size);
        UI.Test(() => size = UI.Ask("Size", Size.ExtraLarge), k => k.Enter());
        Assert.Equal(Size.ExtraLarge, size);

        UI.Values.For<Region>().Show(r => r.Name).OneOf(() => Regions);
        Region? region = null;
        UI.Test(() => region = UI.Ask<Region>("Where"), k => k.See("Leeds").Down().Enter());
        Assert.Same(Regions[1], region);
    }

    [Fact]
    public void Options_of_a_program_know_the_type()
    {
        UI.Values.For<Region>().Show(r => r.Code).OneOf(Regions);
        string got = "";
        UiCommandBase app = UI.App("buy", "Buys").Argument<Money>("price", "How much").Option("to", "Where", Regions[0]).Do((price, to) => got = $"{price.Amount} {to.Name}");
        Assert.Equal(0, app.Test("\"7 EUR\" --to le").ExitCode);
        Assert.Equal("7 Leeds", got);
        Assert.Contains("needs an amount like 12.50 EUR, not \"7\"", app.Test("7").Errors);
        Assert.Contains("Possible: lo, le", app.Test("\"7 EUR\" --to du").Errors);
    }

    [Fact]
    public void Known_types_and_base_types_can_be_changed_too()
    {
        UI.Values.For<DateOnly>().Show(d => d.ToString("dd.MM.yyyy", System.Globalization.CultureInfo.InvariantCulture));
        UI.Values.For<double>().Show(d => $"{d:0}°");
        UI.Values.For<Exception>().Look(e => new Badge(e.GetType().Name, Tone.Error));
        string table = new Table("Day", "Warm", "Problem").Row(new DateOnly(2027, 3, 1), 21.4, new TimeoutException()).ToText(60);
        Assert.Contains("01.03.2027", table);
        Assert.Contains("21°", table);
        Assert.Contains("TimeoutException", table);
        Assert.DoesNotContain("has timed out", table); // the badge, not the text of the error
        Assert.Equal("01.03.2027", UI.Markup($"{(DateOnly?)new DateOnly(2027, 3, 1)}").ToText(20));
    }
}
