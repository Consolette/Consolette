using System.Reflection;
using System.Text;
using Consolette.Rendering;
using Consolette.Showcase.Catalog;
using Xunit;

namespace Consolette.Showcase.Tests;

/// <summary>Rules that every component must keep. New components are tested as soon as they have examples.</summary>
public sealed class CatalogSweepTests
{
    public static TheoryData<string> Components => [.. Catalog.Catalog.Components];

    /// <summary>The classes with presets of the library, for example TableStyles.</summary>
    private static List<Type> PresetClasses { get; } =
        [.. typeof(UI).Assembly.GetExportedTypes().Where(t => t is { IsAbstract: true, IsSealed: true } && t.GetProperty("All") is not null && t.Name.EndsWith("Styles", StringComparison.Ordinal))];

    private static string Cells(ScreenBuffer buffer)
    {
        var text = new StringBuilder();
        for (int y = 0; y < buffer.Height; y++)
        {
            for (int x = 0; x < buffer.Width; x++)
            {
                Cell cell = buffer.ReadCell(x, y);
                text.Append(cell.Rune.Value).Append(':').Append(cell.Style.GetHashCode()).Append(' ');
            }
        }

        return text.ToString();
    }

    private static string Text(ScreenBuffer buffer) => string.Concat(
        from y in Enumerable.Range(0, buffer.Height)
        from x in Enumerable.Range(0, buffer.Width)
        select buffer.ReadCell(x, y) is { Rune.Value: > 0, IsContinuation: false } cell ? cell.Rune.ToString() : " ");

    [Fact]
    public void Every_preset_of_the_library_is_an_example()
    {
        Assert.True(PresetClasses.Count > 10);
        var shown = Catalog.Catalog.All.Select(e => e.Description).ToHashSet();
        var missing = PresetClasses.SelectMany(t => Names(t).Select(name => $"{t.Name}.{name}")).Where(name => !shown.Contains(name));
        Assert.Empty(missing);
    }

    [Fact]
    public void All_lists_every_preset_once()
    {
        foreach (Type presets in PresetClasses)
        {
            var all = (System.Collections.ICollection)presets.GetProperty("All")!.GetValue(null)!;
            Assert.True(all.Count >= 6, $"{presets.Name} has only {all.Count} presets");
            Assert.True(Names(presets).Count == all.Count, $"{presets.Name}.All has {all.Count} of {Names(presets).Count}");
        }
    }

    private static List<string> Names(Type presets) =>
        [.. presets.GetProperties(BindingFlags.Public | BindingFlags.Static).Where(p => p.Name != "All").Select(p => p.Name)];

    [Theory]
    [MemberData(nameof(Components))]
    public void No_two_presets_look_the_same(string component)
    {
        var seen = new Dictionary<string, string>();
        foreach (Example example in Catalog.Catalog.ForComponent(component).Where(e => e.Description.Contains("Styles.")))
        {
            string cells = string.Concat(example.DrawFrames(UiThemes.Aurora).Select(Cells));
            Assert.False(seen.TryGetValue(cells, out string? twin), $"{example.Description} looks like {twin}");
            seen[cells] = example.Description;
        }
    }

    [Theory]
    [MemberData(nameof(Components))]
    public void Ascii_presets_and_themes_use_only_ascii(string component)
    {
        UiTheme ascii = UiThemes.Aurora.WithAsciiGlyphs();
        foreach (Example example in Catalog.Catalog.ForComponent(component))
        {
            if (!example.Name.StartsWith("Ascii", StringComparison.Ordinal)) continue;
            foreach (ScreenBuffer frame in example.DrawFrames(ascii))
            {
                string other = string.Concat(Text(frame).Where(c => c > 127).Distinct());
                Assert.True(other.Length == 0, $"{component} / {example.Name} prints {other}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Components))]
    public void Every_example_fits_every_width(string component)
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora);
        foreach (Example example in Catalog.Catalog.ForComponent(component))
        {
            foreach (int width in new[] { 200, 64, 40, 24, 9, 2, 1 })
            {
                UiComponent part = example.Build(UiThemes.Aurora);
                (int wide, int high) = part.Measure(width);
                Assert.True(wide <= width, $"{component} / {example.Name} wants {wide} columns of {width}");

                // Drawn into a larger buffer: nothing may be outside of the rectangle, and all rows are there.
                var buffer = ScreenBuffer.Create(width + 6, high + 4);
                int rows = part.RenderComponent(buffer, 3, 2, width, high);
                Assert.True(rows == high, $"{component} / {example.Name} at {width}: {rows} rows drawn, {high} measured");
                for (int y = 0; y < buffer.Height; y++)
                {
                    for (int x = 0; x < buffer.Width; x++)
                    {
                        bool inside = x >= 3 && x < width + 3 && y >= 2 && y < high + 2;
                        Assert.True(inside || buffer.ReadCell(x, y).IsEmpty, $"{component} / {example.Name} at {width} draws outside, at {x - 3},{y - 2}");
                    }
                }
            }
        }
    }

    /// <summary>What a program has shown in a wide window lies cut in a narrow picture, so it runs for every width.</summary>
    [Theory]
    [InlineData("Tools for AI agents", "Its list of servers needs this:")]
    [InlineData("Its own shell", "Type help to see the commands, and exit to leave.")]
    public void The_picture_of_a_program_has_whole_lines_on_a_phone_too(string name, string line)
    {
        Example example = Catalog.Catalog.ForComponent("App").Single(e => e.Name == name);
        foreach (int width in new[] { 64, 40 })
        {
            string words = string.Join(' ', Text(example.Draw(UiThemes.Aurora, width)).Split(' ', StringSplitOptions.RemoveEmptyEntries));
            Assert.Contains(line, words, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Every_component_has_five_examples()
    {
        foreach (string component in Catalog.Catalog.Components)
            Assert.True(Catalog.Catalog.ForComponent(component).Count >= 5, component);
    }
}
