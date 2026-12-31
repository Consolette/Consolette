using Xunit;

namespace Consolette.Tests;

/// <summary>The settings of a question can come in any order. So a default counts too when the range or the items come after it.</summary>
public sealed class SettingsOrderTests
{
    private static readonly DateOnly First = new(2026, 5, 18), Day = new(2026, 5, 20), Last = new(2026, 6, 12);
    private static readonly string[] Towns = ["London", "Leeds", "York", "Durham"];

    /// <summary>Enter gives the default, whatever was said first.</summary>
    private static void Is<TPrompt, TAnswer>(TAnswer answer, Func<TPrompt> question, Func<TPrompt, TPrompt> settings) where TPrompt : Prompt<TPrompt, TAnswer>
    {
        Assert.Equal(answer, Asked(settings(question().Default(answer))));
        Assert.Equal(answer, Asked(settings(question()).Default(answer)));

        static TAnswer Asked(TPrompt prompt)
        {
            for (int i = 0; i < 2 && !prompt.IsAnswered; i++) prompt.Press(ConsoleKey.Enter); // the first one can go from the day to the time
            Assert.True(prompt.IsAnswered);
            return prompt.Answer!;
        }
    }

    [Fact]
    public void A_range_can_come_after_the_default()
    {
        Is(8, () => new Rating("Points"), x => x.Max(10));
        Is(0, () => new Rating("Points"), x => x.Optional());
        Is(150, () => new Slider("Volume"), x => x.Range(100, 200).Step(50));
        Is((120, 180), () => new RangeSlider("Price"), x => x.Range(100, 200));
        Is(8080, () => new NumberBox<int>("Port"), x => x.Range(1, 65535));
        Is(Day, () => new DatePicker("Delivery"), x => x.Range(First, Last));
        Is(new DateSpan(First, Last), () => new DateSpanPicker("Trip"), x => x.Range(First, Last).MaxDays(40));
        Is(new TimeOnly(22, 45), () => new TimePicker("Start"), x => x.Range(new(20, 0), new(23, 0)).Step(15));
        Is(new DateTime(2026, 5, 20, 22, 45, 0), () => new DateTimePicker("Start"), x => x.Range(First, Last).Times(new(20, 0), new(23, 0)).Step(15));
    }

    [Fact]
    public void The_items_can_come_after_the_default()
    {
        Is("York", () => new Select<string>("Town"), x => x.Items(Towns));
        Is("York", () => new SearchBox<string>("Town"), x => x.Items(Towns));
        Is<MultiSelect<string>, IReadOnlyList<string>>(["Leeds", "York"], () => new MultiSelect<string>("Towns"), x => x.Items(Towns).Max(2));
        Is<Arrange<string>, IReadOnlyList<string>>(["York", "Leeds", "Durham", "London"], () => new Arrange<string>("Towns"), x => x.Items(Towns));
    }
}
