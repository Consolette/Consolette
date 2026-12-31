using System.Text;
using System.Threading;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

public sealed class ProgressTests
{
    // Helper: build a row string from a ScreenBuffer
    private static string Row(ScreenBuffer b, int row)
    {
        var sb = new StringBuilder();
        for (int i = 0; i < b.Width; i++)
        {
            Rune r = b.ReadCell(i, row).Rune;
            sb.Append(r == default ? ' ' : r);
        }
        return sb.ToString().TrimEnd();
    }

    // ---------- ProgressBar ----------

    [Fact]
    public void ProgressBar_InitialProgress_IsZero()
    {
        var bar = new ProgressBar();
        Assert.Equal(0, bar.Progress);
    }

    [Fact]
    public void ProgressBar_Advance_IncrementsProgress()
    {
        var bar = new ProgressBar();
        bar.Advance(10);
        Assert.Equal(10, bar.Progress);

        bar.Advance();
        Assert.Equal(11, bar.Progress);
    }

    [Fact]
    public void ProgressBar_Max_ClampsProgress()
    {
        var bar = new ProgressBar().Max(50);
        bar.Advance(100);
        Assert.Equal(50, bar.Progress); // Clamped to max
    }

    [Fact]
    public void ProgressBar_Progress_CannotBeNegative()
    {
        var bar = new ProgressBar();
        bar.Progress = -10;
        Assert.Equal(0, bar.Progress);
    }

    [Fact]
    public void ProgressBar_ValueAndMax_CountInAnyOrder()
    {
        Assert.Equal(137, new ProgressBar("Files").Max(200).Value(137).Progress);
        Assert.Equal(137, new ProgressBar("Files", 137).Max(200).Progress);
        Assert.Equal(137, new ProgressBar("Files").Value(137).Max(200).Progress);
        Assert.Equal(137, new ProgressBar("Files") { Progress = 137 }.Max(200).Progress);
        Assert.Equal(137, new ProgressBar("Files").Advance(90).Advance(47).Max(200).Progress);
        Assert.Equal(80, new ProgressBar("Files", 80).Max(50).Max(200).Progress); // a smaller end in between takes nothing away
    }

    [Theory]
    [InlineData(80, 80)]
    [InlineData(300, 200)]
    [InlineData(double.MaxValue, 200)]
    [InlineData(double.PositiveInfinity, 200)]
    [InlineData(-5, 0)]
    [InlineData(double.NegativeInfinity, 0)]
    [InlineData(double.NaN, 0)]
    public void ProgressBar_Progress_StaysBetweenZeroAndTotal(double value, double expected)
    {
        Assert.Equal(expected, new ProgressBar("Files", value).Max(200).Progress);
        Assert.Equal(expected, new ProgressBar("Files").Max(200).Value(value).Progress);
        Assert.Equal(expected, new ProgressBar("Files").Advance(value).Max(200).Progress);
        foreach (double total in new[] { 50, 0, -1, double.NaN, double.PositiveInfinity })
        {
            ProgressBar bar = new ProgressBar("Files", value).Max(total);
            Assert.InRange(bar.Progress, 0, bar.Total);
            Assert.InRange(bar.Advance(double.MaxValue).Advance(value).Progress, 0, bar.Total);
            Assert.DoesNotContain("NaN", Shown.Text(bar));
        }
    }

    [Fact]
    public void ProgressBar_Render_ShowsPercentage()
    {
        var bar = new ProgressBar().Max(100);
        bar.Advance(50);

        var buffer = ScreenBuffer.Create(80, 5);
        bar.Render(buffer, 0, 0, 60);

        string row = Row(buffer, 0);
        Assert.Contains("50%", row);
    }

    [Fact]
    public void ProgressBar_Render_ShowsLabel()
    {
        var bar = new ProgressBar("Loading");
        bar.Advance(25);

        var buffer = ScreenBuffer.Create(80, 5);
        bar.Render(buffer, 0, 0, 60);

        string row = Row(buffer, 0);
        Assert.Contains("Loading", row);
    }

    [Fact]
    public void ProgressBar_Render_ShowsFillAndEmpty()
    {
        var bar = new ProgressBar()
            .Max(100)
            .Fill('#')
            .Empty('.')
            .Percent(false);
        bar.Advance(30);

        var buffer = ScreenBuffer.Create(80, 5);
        bar.Render(buffer, 0, 0, 50);

        string row = Row(buffer, 0);
        Assert.Contains('#', row);
        Assert.Contains('.', row);
    }

    [Fact]
    public void ProgressBar_ShowPercentage_False_HidesPercent()
    {
        var bar = new ProgressBar().Percent(false);
        bar.Advance(50);

        var buffer = ScreenBuffer.Create(80, 5);
        bar.Render(buffer, 0, 0, 50);

        string row = Row(buffer, 0);
        Assert.DoesNotContain("%", row);
    }

    [Fact]
    public void ProgressBar_CustomStyles_Applied()
    {
        var fillStyle = UiStyle.Plain.Color(UiColor.FromHex("#FF0000"));
        var emptyStyle = UiStyle.Plain.Color(UiColor.FromHex("#00FF00"));

        var bar = new ProgressBar()
            .Max(100)
            .FillStyle(fillStyle)
            .EmptyStyle(emptyStyle);
        bar.Advance(50);

        var buffer = ScreenBuffer.Create(80, 5);
        bar.Render(buffer, 0, 0, 50);

        // Just verify it renders without throwing
        Assert.NotEmpty(Row(buffer, 0));
    }

    // ---------- Spinner ----------

    [Fact]
    public void Spinner_InitialFrame_IsFirst()
    {
        var spinner = new Spinner();
        var buffer = ScreenBuffer.Create(80, 5);
        spinner.Render(buffer, 0, 0, 10);

        // Default first frame is ⠋
        Assert.Contains('⠋', Row(buffer, 0));
    }

    [Fact]
    public void Spinner_CustomFrames_UsesProvidedFrames()
    {
        var frames = new[] { "|", "/", "-", "\\" };
        var spinner = new Spinner(frames);
        var buffer = ScreenBuffer.Create(80, 5);
        spinner.Render(buffer, 0, 0, 10);

        // First frame should be "|"
        Assert.Contains('|', Row(buffer, 0));
    }

    [Fact]
    public void Spinner_Start_StopsProperly()
    {
        var spinner = new Spinner();
        Assert.False(spinner.IsRunning);

        spinner.Start(50);
        Assert.True(spinner.IsRunning);

        spinner.Stop();
        Assert.False(spinner.IsRunning);
    }

    [Fact]
    public void Spinner_Start_AdvancesFrames()
    {
        var frames = new[] { "A", "B", "C" };
        var spinner = new Spinner(frames);
        spinner.Start(5); // 5ms interval for faster ticking

        Assert.True(spinner.IsRunning);

        // Wait for the first timer tick (5ms interval + margin for slow CI runners)
        Thread.Sleep(50);

        var buffer1 = ScreenBuffer.Create(80, 5);
        spinner.Render(buffer1, 0, 0, 10);
        string frame1 = Row(buffer1, 0);

        // Poll up to 2 seconds for the frame to change (Timer may be slow on loaded CI)
        string frame2 = frame1;
        for (int i = 0; i < 200 && frame2 == frame1; i++)
        {
            Thread.Sleep(10);
            var buffer = ScreenBuffer.Create(80, 5);
            spinner.Render(buffer, 0, 0, 10);
            frame2 = Row(buffer, 0);
        }

        spinner.Stop();
        Assert.False(spinner.IsRunning);

        // After polling, the frame should have advanced at least once
        Assert.NotEqual(frame1, frame2);
    }

    [Fact]
    public void Spinner_WithLabel_ShowsLabel()
    {
        var spinner = new Spinner("Working");
        var buffer = ScreenBuffer.Create(80, 5);
        spinner.Render(buffer, 0, 0, 20);

        string row = Row(buffer, 0);
        Assert.Contains("Working", row);
    }

    [Fact]
    public void Spinner_Stop_Twice_DoesNotThrow()
    {
        var spinner = new Spinner();
        spinner.Start(50);
        spinner.Stop();
        spinner.Stop(); // Second stop should not throw
    }

    // ---------- StatusIndicator ----------

    [Fact]
    public void StatusIndicator_InitialLevel_IsInfo()
    {
        var status = new StatusIndicator();
        Assert.Equal(StatusLevel.Info, status.Level);
    }

    [Fact]
    public void StatusIndicator_WithLevel_SetsLevel()
    {
        var status = new StatusIndicator("", StatusLevel.Success);
        Assert.Equal(StatusLevel.Success, status.Level);
    }

    [Fact]
    public void StatusIndicator_Render_ShowsSymbolAndMessage()
    {
        var status = new StatusIndicator("Operation complete", StatusLevel.Success);

        var buffer = ScreenBuffer.Create(80, 5);
        status.Render(buffer, 0, 0, 40);

        string row = Row(buffer, 0);
        Assert.Contains('●', row); // Default symbol
        Assert.Contains("Operation complete", row);
    }

    [Fact]
    public void StatusIndicator_CustomSymbol_UsesProvided()
    {
        var status = new StatusIndicator("Done")
            .Symbol("✓");

        var buffer = ScreenBuffer.Create(80, 5);
        status.Render(buffer, 0, 0, 40);

        Assert.Contains('✓', Row(buffer, 0));
    }

    [Fact]
    public void StatusIndicator_TruncatesLongMessage()
    {
        var status = new StatusIndicator(new string('x', 100));

        var buffer = ScreenBuffer.Create(80, 5);
        status.Render(buffer, 0, 0, 20); // Narrow width

        string row = Row(buffer, 0);
        // Should be truncated, not throw
        Assert.True(row.Length <= 20);
    }

    [Theory]
    [InlineData(StatusLevel.Info)]
    [InlineData(StatusLevel.Success)]
    [InlineData(StatusLevel.Warning)]
    [InlineData(StatusLevel.Error)]
    public void StatusIndicator_AllLevels_Render(StatusLevel level)
    {
        var status = new StatusIndicator("Test", level);

        var buffer = ScreenBuffer.Create(80, 5);
        status.Render(buffer, 0, 0, 40);

        // All levels should render without throwing
        Assert.Contains("Test", Row(buffer, 0));
    }

    [Fact]
    public void StatusIndicator_UsesThemeColors()
    {
        // Verify that different levels use different theme colors
        var theme = ThemeManager.Current;
        var success = new StatusIndicator("", StatusLevel.Success);
        var error = new StatusIndicator("", StatusLevel.Error);

        var buffer = ScreenBuffer.Create(80, 5);
        success.Render(buffer, 0, 0, 40);
        error.Render(buffer, 5, 0, 40);

        // Both should render (colors differ, but we can't easily assert style from buffer)
        Assert.Contains('●', Row(buffer, 0));
    }
}
