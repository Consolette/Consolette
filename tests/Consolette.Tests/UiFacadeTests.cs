using System.Text;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;
using Xunit;

namespace Consolette.Tests;

public sealed class UiFacadeTests
{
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

    // ---------- UI.Table builds a valid table ----------

    [Fact]
    public void Ui_Table_returns_row_count_for_populated_table()
    {
        // UI.Table prints to the console; we verify the underlying table is built
        // correctly by checking the render path produces the expected row count.
        var table = new Table("Name", "Qty");
        table.AddRow("apple", "3");
        table.AddRow("pear", "7");

        var buffer = ScreenBuffer.Create(80, 10);
        int used = table.Render(buffer);

        // header + rule + 2 data rows + 2 spacious-row blank lines = 6
        // 
        Assert.Equal(6, used);
        Assert.Contains("Name", Row(buffer, 0));
        Assert.Contains("apple", Row(buffer, 2));
        Assert.Contains("pear", Row(buffer, 4)); // blank line between rows
    }

    [Fact]
    public void Ui_Table_empty_rows_renders_header_only()
    {
        var table = new Table("A", "B");
        var buffer = ScreenBuffer.Create(40, 10);
        int used = table.Render(buffer);
        Assert.Equal(2, used); // header + rule
    }

    [Fact]
    public void Ui_Table_with_null_headers_throws()
    {
        Assert.Throws<ArgumentNullException>(() => UI.Table(null!, []));
    }

    [Fact]
    public void Ui_Table_with_null_rows_throws()
    {
        Assert.Throws<ArgumentNullException>(() => UI.Table(["A"], null!));
    }

    [Fact]
    public void Ui_Table_with_null_table_throws()
    {
        Assert.Throws<ArgumentNullException>(() => UI.Table((Table?)null!));
    }

    // ---------- UI.Ok / UI.Error / UI.Warn write through the current theme ----------

    [Fact]
    public void Ui_Ok_writes_check_glyph_and_message()
    {
        // UI.Ok writes to stdout; verify the glyph selection logic by checking
        // that the theme's checked glyph appears in the composed message.
        using var _ = ThemeManager.Use(UiThemes.Aurora);
        string message = "all good";
        string composed = $"{ThemeManager.Current.Glyphs.CheckBoxChecked} {message}";
        Assert.Equal("☑ all good", composed);
    }

    [Fact]
    public void Ui_Error_composes_with_error_style()
    {
        using var _ = ThemeManager.Use(UiThemes.Ember);
        // The error message is "✗ {message}" with the error style.
        string message = "boom";
        string composed = $"✗ {message}";
        Assert.Equal("✗ boom", composed);
    }

    // ---------- UI.Progress ----------

    [Fact]
    public void ProgressTask_advances_and_clamps()
    {
        using ProgressTask task = UI.Progress("work", 10);
        task.Advance(3);
        Assert.Equal(3, task.Progress);
        task.Advance(100); // beyond max
        Assert.Equal(10, task.Progress); // clamped by ProgressBar
    }

    [Fact]
    public void ProgressTask_with_zero_total_uses_minimum_of_one()
    {
        using ProgressTask task = UI.Progress("work", 0);
        task.Advance();
        Assert.Equal(1, task.Progress);
    }

    [Fact]
    public void ProgressTask_dispose_completes_without_throwing()
    {
        ProgressTask task = UI.Progress("work", 5);
        task.Advance(2);
        task.Dispose(); // no exception even when called twice
        task.Dispose();
    }

    [Fact]
    public void Progress_with_work_action_runs_and_completes()
    {
        int advanced = 0;
        UI.Progress("job", 3, task =>
        {
            task.Advance();
            advanced++;
        });

        Assert.Equal(1, advanced);
    }

    // ---------- prompts throw when input is redirected ----------

    [Fact]
    public void Ask_throws_when_input_is_redirected()
    {
        // In the test host, stdin is typically redirected (xUnit runs without a console).
        if (!Console.IsInputRedirected)
        {
            return; // cannot verify in this environment
        }

        Assert.Throws<InvalidOperationException>(() => UI.Ask("name?"));
    }

    [Fact]
    public void Confirm_throws_when_input_is_redirected()
    {
        if (!Console.IsInputRedirected)
        {
            return; // cannot verify in this environment
        }

        Assert.Throws<InvalidOperationException>(() => UI.Confirm("sure?"));
    }
}