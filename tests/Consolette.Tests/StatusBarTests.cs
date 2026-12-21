using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

public sealed class StatusBarTests
{
    private static StatusBar Bar() => new StatusBar().Left("READY", Tone.Success).Left("main").Left("3 files").Right("UTF-8").Right("Ln 12").Right("12:45");

    private static string Text(StatusBar bar, int width) => bar.ToText(width).TrimEnd('\n');

    [Fact]
    public void Facts_stand_at_both_ends()
    {
        Assert.Equal(" READY │ main │ 3 files           UTF-8 │ Ln 12 │ 12:45", Text(Bar(), 56));
        Assert.Equal("─ READY ── main ── 3 files ──── UTF-8 ── Ln 12 ── 12:45 ─", Text(Bar().Style(StatusBarStyles.Lines), 57));
        Assert.Equal(" a │ b", Text(new StatusBar("a", "b"), 20));
        Assert.Equal("               12:45", Text(new StatusBar().Right("12:45").Style(StatusBarStyles.Quiet), 20));
        Assert.Equal(string.Empty, Text(new StatusBar(), 20));
    }

    [Fact]
    public void The_parts_in_the_middle_go_first()
    {
        Assert.Equal(" READY │ main          Ln 12 │ 12:45", Text(Bar(), 37));
        Assert.Equal(" READY │ main    12:45", Text(Bar(), 23));
        Assert.Equal(" READY    12:45", Text(Bar(), 16));
        Assert.Equal(" READY", Text(Bar(), 10));
    }

    [Fact]
    public void Every_look_fits_into_every_width()
    {
        foreach (StatusBarStyle style in StatusBarStyles.All)
        {
            for (int width = 1; width <= 80; width++)
            {
                var rows = Bar().Style(style).RowsFor(width);
                Assert.Equal(width, Assert.Single(rows).Columns());
            }

            Assert.Contains("READY", Text(Bar().Style(style), 80));
            Assert.Contains("12:45", Text(Bar().Style(style), 80));
        }

        Assert.All(Text(Bar().Style(StatusBarStyles.Ascii), 60), c => Assert.True(c < 128));
    }

    [Fact]
    public void Several_lines_become_one() => Assert.Equal(" one two", Text(new StatusBar("one\ntwo"), 20));

    [Fact]
    public void A_grid_without_a_number_has_as_many_columns_as_fit()
    {
        string[] names = ["apple", "fig", "kiwi", "banana", "plum"];
        Assert.Equal("apple  fig  kiwi  banana  plum", new Grid().Cells(names).Gap(2).ToText(40));
        Assert.Equal("apple  kiwi    plum\nfig    banana", new Grid().Cells(names).Gap(2).ToText(20));
        Assert.Equal("apple\nfig\nkiwi\nbanana\nplum", new Grid().Cells(names).Gap(2).ToText(12));
        Assert.Equal("1  2  3", new Grid().Cells([1, 2, 3]).Gap(2).ToText(40));
        Assert.Equal("#1  #2", new Grid().Cells([1, 2], n => $"#{n}").Gap(2).ToText(40));
        Assert.Equal(string.Empty, new Grid().Cells(Array.Empty<string>()).ToText(40));
        foreach (GridStyle style in GridStyles.All)
        {
            for (int width = 1; width < 60; width += 3) Assert.True(RowKit.Widest(new Grid().Cells(names).Style(style).RowsFor(width)) <= width);
        }
    }
}
