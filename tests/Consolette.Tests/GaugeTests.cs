using Xunit;

namespace Consolette.Tests;

/// <summary>A gauge as the text a reader sees.</summary>
public sealed class GaugeTests
{
    [Fact]
    public void Segments() =>
        Shown.Is("""
            Disk ▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▱▱▱▱▱▱▱▱▱▱▱  72%
            """, new Gauge("Disk", 72).Unit("%"), 60);

    [Fact]
    public void Several_values_share_their_columns() =>
        Shown.Is("""
            Disk   ▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▱▱▱▱▱▱▱▱▱  72%
            Memory ▰▰▰▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱   8%
            語     ▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰ 100%
            """, new Gauge().Add("Disk", 72).Add("Memory", 8).Add("語", 100).Unit("%"), 44);

    [Fact]
    public void Full_means_full_and_a_little_is_not_nothing() =>
        Shown.Is("""
            a ● ● ● ● ● ● ● ● ● ○  99.9
            b ● ● ● ● ● ● ● ● ● ● 100.0
            c ● ○ ○ ○ ○ ○ ○ ○ ○ ○   0.1
            d ○ ○ ○ ○ ○ ○ ○ ○ ○ ○   0.0
            """, new Gauge().Add("a", 99.9).Add("b", 100).Add("c", 0.1).Add("d", 0).Style(GaugeStyles.Dots), 30);

    [Fact]
    public void Meter() =>
        Shown.Is("""
            Outside                              21.5°
            ▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▆▁▁▁▁▁▁▁▁▁▁▁▁▁
            ┴──────┴──────┴─────┴──────┴──────┴──────┴
            -20   -10     0     10     20     30    40
            """, new Gauge("Outside", 21.5).Range(-20, 40).Unit("°").Style(GaugeStyles.Meter), 42);

    [Fact]
    public void Arc() =>
        Shown.Is("""
                  ⢀⣠⣴⣶⣶⣶⣤⣄⣀⡀
               ⢀⣤⣾⣿⣿⠿⠟⠛⠛  ⠈⠉⠓⢦⣄
              ⣠⣿⣿⡿⠋           ⠈⠳⣄
             ⣰⣿⣿⠋               ⠙⣆
            ⢰⣿⣿⠇                 ⠸⡆
            ⢸⣿⣿       50%         ⣷
            0         Disk       100
            """, new Gauge("Disk", 50).Unit("%").Style(GaugeStyles.Arc), 30);

    [Fact]
    public void Needle() =>
        Shown.Is("""
                  ⢀⣠⢴⠶⠒⠒⡖⠒⠶⡦⣄⡀
               ⢀⣤⠾⠉ ⠈   ⡆  ⠁ ⠉⠷⣤⡀
              ⣠⢟⠁       ⡇      ⠈⡻⣄
             ⣰⠃         ⡇        ⠘⣆
            ⢰⡏⠂         ⡇        ⠐⢹⡆
            ⢸⣀⡀         ⡇        ⣀⣀⡇
            0          50        100
                     Speed
            """, new Gauge("Speed", 50).Style(GaugeStyles.Needle), 30);

    [Fact]
    public void Dials_beside_each_other() =>
        Shown.Is("""
               ⢀⣤⣴⣶⣶⠶⢤⣤⣀           ⣀⣤⡤⠶⠶⢤⣤⣀
             ⢀⣴⡿⠟⠉     ⠉⠳⣄       ⣠⠞⠉      ⠉⠳⣄
            ⢀⣿⡟⠁         ⠘⣧     ⣼⠃          ⠘⣧
            ⢸⣿     50     ⢹⡄   ⢠⡏     0      ⢹⡄
            0     Disk   100   0    Memory  100
            """, new Gauge().Add("Disk", 50).Add("Memory", 0).Height(4).Style(GaugeStyles.Arc), 60);

    [Fact]
    public void Thermometer() =>
        Shown.Is("""
             ╭─╮         ╭─╮
             │ │ 40      │ │ 40
             │ │ 30      │ │ 30
             │▄│ 20      │ │ 20
             │█│ 10      │ │ 10
             │█│ 0       │ │ 0
             │█│ -10     │█│ -10
            ╭╯█╰╮       ╭╯█╰╮
            │███│       │███│
            ╰───╯       ╰───╯
            20°         -5°
            in          out
            """, new Gauge().Add("in", 20).Add("out", -5).Range(-10, 40).Unit("°").Style(GaugeStyles.Thermometer), 30);

    [Fact]
    public void Solid() =>
        Shown.Is("""
            Disk █████████████████████72% ▎
            """, new Gauge("Disk", 72).Unit("%").Style(GaugeStyles.Solid), 40);

    [Fact]
    public void Ascii() =>
        Shown.Is("""
            Disk [####################--------]  72%
            """, new Gauge("Disk", 72).Unit("%").Style(GaugeStyles.Ascii), 40);

    [Fact]
    public void Out_of_the_range() =>
        Shown.Is("""
            low  ▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱   -50
            high ▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰▰ 5,000
            none ▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱▱     –
            """, new Gauge().Add("low", -50).Add("high", 5000).Add("none", double.NaN), 30);

    [Fact]
    public void Very_narrow() =>
        Shown.Is("""
            D… ▰▰▱
            """, new Gauge("Disk", 72).Unit("%"), 6);

    [Fact]
    public void No_value() =>
        Shown.Is("""
            (no data)
            """, new Gauge(), 24);

    [Fact]
    public void Every_preset_has_its_own_look() =>
        Shown.Presets<GaugeStyle>(typeof(GaugeStyles), s => new Gauge("Disk", 72).Style(s));

    [Fact]
    public void The_picture_keeps_its_size_when_the_value_changes()
    {
        foreach (GaugeStyle style in GaugeStyles.All)
        {
            var size = new Gauge("Disk", 0).Style(style).Measure(60);
            for (int value = 0; value <= 100; value += 5) Assert.Equal(size.Height, new Gauge("Disk", value).Style(style).Measure(60).Height);
        }
    }

    [Fact]
    public void A_zone_gives_the_value_its_color()
    {
        Assert.Contains(Code(UiThemes.Aurora.Success), Number(50));
        Assert.Contains(Code(UiThemes.Aurora.Warning), Number(70));
        Assert.Contains(Code(UiThemes.Aurora.Error), Number(95));

        static string Code(UiColor color) => $"38;2;{color.R};{color.G};{color.B}";
        static string Number(double value)
        {
            // The number is the last text of the row.
            string ansi = new Gauge("", value).Zones((90, Tone.Error), (70, Tone.Warning)).ToAnsi(60);
            return ansi[ansi.LastIndexOf('▱')..];
        }
    }

    [Fact]
    public void Gauges_come_from_objects()
    {
        var disks = new[] { (Name: "a", Used: 20.0), (Name: "b", Used: 90.0) };
        Assert.Equal(Shown.Text(new Gauge().Add("a", 20).Add("b", 90)), Shown.Text(Gauge.From(disks, d => d.Name, d => d.Used)));
    }
}
