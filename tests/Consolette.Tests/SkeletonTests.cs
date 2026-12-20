namespace Consolette.Tests;

public sealed class SkeletonTests
{
    [Fact]
    public void Bars_stand_where_the_text_will_be()
    {
        Shown.Is("▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆\n▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆\n▆▆▆▆▆▆▆▆▆▆▆▆", new Skeleton(3), 20);
        Shown.Is("▆\n▆", new Skeleton(2), 1);
    }

    [Fact]
    public void Of_keeps_the_size_and_the_lines_of_a_component()
    {
        var table = new Table("Name", "City").Row("Ann Walker", "Leeds").Row("語言", "London");
        Skeleton skeleton = Skeleton.Of(table);
        Shown.Is("""
            ▆▆▆▆        ▆▆▆▆
            ──────────────────
            ▆▆▆▆▆▆▆▆▆▆  ▆▆▆▆▆
            ▆▆▆▆        ▆▆▆▆▆▆
            """, skeleton, 40);
        Assert.Equal(table.Measure(40), skeleton.Measure(40));
    }

    [Fact]
    public void In_a_live_picture_a_light_goes_over_it()
    {
        var pictures = new HashSet<string>();
        var screen = new MemoryScreen(40, 4);
        screen.Run(() => UI.Live(live =>
        {
            live.Show(new Skeleton(2));
            for (int i = 0; i < 6; i++)
            {
                screen.Wait(0.2);
                pictures.Add(screen.Picture().ToAnsi(40));
            }
        }));
        Assert.True(pictures.Count > 3, $"{pictures.Count} pictures");
    }

    [Theory]
    [InlineData(12)]
    [InlineData(40)]
    [InlineData(140)]
    public void The_light_is_seen_nearly_always(int columns)
    {
        int seen = 0;
        var screen = new MemoryScreen(columns, 4);
        screen.Run(() => UI.Live(live =>
        {
            live.Show(new Skeleton(1));
            for (int i = 0; i < 32; i++)
            {
                screen.Wait(0.1);
                string row = screen.Picture().ToAnsi(columns);
                if (row.Split("38;").Length > 2) seen++; // more than one color
            }
        }));
        Assert.True(seen >= 26, $"seen {seen} times of 32");
    }

    [Fact]
    public void The_looks_are_different() => Shown.Presets<SkeletonStyle>(typeof(SkeletonStyles), style => new Skeleton(3).Style(style));
}
