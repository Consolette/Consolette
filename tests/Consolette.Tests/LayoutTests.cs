using System.Text;
using System.Threading;
using Consolette.Input;
using Consolette.Layout;
using Consolette.Rendering;
using Consolette.Style;
using Xunit;

namespace Consolette.Tests;

public sealed class LayoutTests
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

    // ---------- Pane ----------

    [Fact]
    public void Pane_WithBorder_RendersBorders()
    {
        var pane = new Pane().WithTitle("Test");
        var buffer = ScreenBuffer.Create(80, 10);
        pane.Render(buffer, 0, 0, 40, 6);

        string topRow = Row(buffer, 0);
        string bottomRow = Row(buffer, 5);

        Assert.Contains('╭', topRow);
        Assert.Contains('╮', topRow);
        Assert.Contains('╰', bottomRow);
        Assert.Contains('╯', bottomRow);
    }

    [Fact]
    public void Pane_WithTitle_ShowsTitleInBorder()
    {
        var pane = new Pane().WithTitle("My Pane");
        var buffer = ScreenBuffer.Create(80, 10);
        pane.Render(buffer, 0, 0, 40, 6);

        Assert.Contains("My Pane", Row(buffer, 0));
    }

    [Fact]
    public void Pane_WithoutBorder_RendersNothing()
    {
        var pane = new Pane().WithBorder(false);
        var buffer = ScreenBuffer.Create(80, 10);
        pane.Render(buffer, 0, 0, 40, 6);

        // Should render nothing (empty buffer)
        for (int i = 0; i < 6; i++)
        {
            Assert.All(Row(buffer, i), c => Assert.Equal(' ', c));
        }
    }

    [Fact]
    public void Pane_GetContentArea_InsetsForBorder()
    {
        var pane = new Pane().WithBorder(true);
        var (x, y, w, h) = pane.GetContentArea(0, 0, 40, 10);

        Assert.Equal(1, x); // Inset by 1 for left border
        Assert.Equal(1, y); // Inset by 1 for top border
        Assert.Equal(38, w); // 40 - 2
        Assert.Equal(8, h);  // 10 - 2
    }

    [Fact]
    public void Pane_GetContentArea_NoBorder_FullArea()
    {
        var pane = new Pane().WithBorder(false);
        var (x, y, w, h) = pane.GetContentArea(0, 0, 40, 10);

        Assert.Equal(0, x);
        Assert.Equal(0, y);
        Assert.Equal(40, w);
        Assert.Equal(10, h);
    }

    [Fact]
    public void Pane_SmallWidth_DoesNotThrow()
    {
        var pane = new Pane().WithTitle("X");
        var buffer = ScreenBuffer.Create(80, 10);
        pane.Render(buffer, 0, 0, 1, 3); // Width < 2 should be guarded

        // Should not throw
    }

    [Fact]
    public void Pane_ZeroWidth_DoesNotThrow()
    {
        var pane = new Pane();
        var buffer = ScreenBuffer.Create(80, 10);
        pane.Render(buffer, 0, 0, 0, 5); // Width = 0

        // Should not throw
    }

    [Fact]
    public void Pane_CustomBorderStyle_Applied()
    {
        var borderStyle = UiStyle.Plain.WithForeground(UiColor.FromHex("#FF0000"));
        var pane = new Pane().WithBorderStyle(borderStyle).WithTitle("Test");
        var buffer = ScreenBuffer.Create(80, 10);
        pane.Render(buffer, 0, 0, 40, 6);

        // Should render without throwing
        Assert.Contains('╭', Row(buffer, 0));
    }

    // ---------- TabBar ----------

    [Fact]
    public void TabBar_WithTabs_RendersTabs()
    {
        var tabBar = new TabBar().WithTabs(new[] { "Tab1", "Tab2", "Tab3" });
        var buffer = ScreenBuffer.Create(80, 5);
        tabBar.Render(buffer, 0, 0, 60);

        string row = Row(buffer, 0);
        Assert.Contains("Tab1", row);
        Assert.Contains("Tab2", row);
        Assert.Contains("Tab3", row);
    }

    [Fact]
    public void TabBar_InitialSelectedIndex_IsZero()
    {
        var tabBar = new TabBar().WithTabs(new[] { "A", "B" });
        Assert.Equal(0, tabBar.SelectedIndex);
    }

    [Fact]
    public void TabBar_RightArrow_MovesSelection()
    {
        var reader = new TestInputReader();
        var tabBar = new TabBar().WithTabs(new[] { "A", "B", "C" });

        reader.SendRight();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            tabBar.HandleKey(key);
        }

        Assert.Equal(1, tabBar.SelectedIndex);
    }

    [Fact]
    public void TabBar_LeftArrow_AtStart_StaysAtStart()
    {
        var reader = new TestInputReader();
        var tabBar = new TabBar().WithTabs(new[] { "A", "B" });

        reader.SendLeft();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            tabBar.HandleKey(key);
        }

        Assert.Equal(0, tabBar.SelectedIndex);
    }

    [Fact]
    public void TabBar_RightArrow_AtEnd_StaysAtEnd()
    {
        var reader = new TestInputReader();
        var tabBar = new TabBar().WithTabs(new[] { "A", "B" });

        reader.SendRight();
        reader.SendRight(); // Past the end
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            tabBar.HandleKey(key);
        }

        Assert.Equal(1, tabBar.SelectedIndex);
    }

    [Fact]
    public void TabBar_LeftArrow_MovesSelection()
    {
        var reader = new TestInputReader();
        var tabBar = new TabBar().WithTabs(new[] { "A", "B", "C" });

        reader.SendRight();
        reader.SendRight();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            tabBar.HandleKey(key);
        }

        Assert.Equal(2, tabBar.SelectedIndex);

        reader.SendLeft();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            tabBar.HandleKey(key);
        }

        Assert.Equal(1, tabBar.SelectedIndex);
    }

    [Fact]
    public void TabBar_TruncatesOverflowingTabs()
    {
        var tabBar = new TabBar().WithTabs(new[] { "VeryLongTabName1", "VeryLongTabName2", "VeryLongTabName3" });
        var buffer = ScreenBuffer.Create(80, 5);
        tabBar.Render(buffer, 0, 0, 30); // Narrow width

        // Should not throw; some tabs may be cut off
        Assert.NotEmpty(Row(buffer, 0));
    }

    [Fact]
    public void TabBar_ZeroWidth_DoesNotThrow()
    {
        var tabBar = new TabBar().WithTabs(new[] { "A" });
        var buffer = ScreenBuffer.Create(80, 5);
        tabBar.Render(buffer, 0, 0, 0); // Zero width

        // Should not throw
    }

    [Fact]
    public void TabBar_CustomStyles_Applied()
    {
        var tabStyle = UiStyle.Plain.WithForeground(UiColor.FromHex("#00FF00"));
        var selectedStyle = UiStyle.Plain.WithForeground(UiColor.FromHex("#FF0000"));

        var tabBar = new TabBar()
            .WithTabs(new[] { "A", "B" })
            .WithTabStyle(tabStyle)
            .WithSelectedStyle(selectedStyle);

        var buffer = ScreenBuffer.Create(80, 5);
        tabBar.Render(buffer, 0, 0, 40);

        // Should render without throwing
        Assert.Contains("A", Row(buffer, 0));
    }

    // ---------- Form ----------

    [Fact]
    public void Form_AddField_SetsFirstFieldFocused()
    {
        var reader = new TestInputReader();
        var form = new Form(reader);
        var box1 = new TextBox(reader);
        var box2 = new TextBox(reader);

        form.AddField(box1);
        Assert.Equal(0, form.FocusedFieldIndex);
        Assert.True(box1.IsFocused);
    }

    [Fact]
    public void Form_Tab_MovesToNextField()
    {
        var reader = new TestInputReader();
        var form = new Form(reader);
        var box1 = new TextBox(reader);
        var box2 = new TextBox(reader);

        form.AddField(box1);
        form.AddField(box2);

        reader.SendTab();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            form.HandleKey(key);
        }

        Assert.Equal(1, form.FocusedFieldIndex);
        Assert.True(box2.IsFocused);
        Assert.False(box1.IsFocused);
    }

    [Fact]
    public void Form_Tab_CyclesBackToFirst()
    {
        var reader = new TestInputReader();
        var form = new Form(reader);
        var box1 = new TextBox(reader);
        var box2 = new TextBox(reader);

        form.AddField(box1);
        form.AddField(box2);

        // Tab to second field
        reader.SendTab();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            form.HandleKey(key);
        }

        // Tab again should cycle back to first
        reader.SendTab();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            form.HandleKey(key);
        }

        Assert.Equal(0, form.FocusedFieldIndex);
        Assert.True(box1.IsFocused);
    }

    [Fact]
    public void Form_ShiftTab_MovesToPreviousField()
    {
        var reader = new TestInputReader();
        var form = new Form(reader);
        var box1 = new TextBox(reader);
        var box2 = new TextBox(reader);
        var box3 = new TextBox(reader);

        form.AddField(box1);
        form.AddField(box2);
        form.AddField(box3);

        // Tab to second
        reader.SendTab();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            form.HandleKey(key);
        }

        // Tab to third
        reader.SendTab();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            form.HandleKey(key);
        }

        // Shift+Tab should go back to second
        reader.SendKey(ConsoleKey.Tab, '\t', ConsoleModifiers.Shift);
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            form.HandleKey(key);
        }

        Assert.Equal(1, form.FocusedFieldIndex);
    }

    [Fact]
    public void Form_ShiftTab_AtFirst_CyclesToLast()
    {
        var reader = new TestInputReader();
        var form = new Form(reader);
        var box1 = new TextBox(reader);
        var box2 = new TextBox(reader);

        form.AddField(box1);
        form.AddField(box2);

        // Shift+Tab at first should cycle to last
        reader.SendKey(ConsoleKey.Tab, '\t', ConsoleModifiers.Shift);
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            form.HandleKey(key);
        }

        Assert.Equal(1, form.FocusedFieldIndex);
    }

    [Fact]
    public void Form_NonTabKey_ForwardsToFocusedField()
    {
        var reader = new TestInputReader();
        var form = new Form(reader);
        var box1 = new TextBox(reader);
        var box2 = new TextBox(reader);

        form.AddField(box1);
        form.AddField(box2);

        // Type into first field
        reader.SendText("hello");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            form.HandleKey(key);
        }

        Assert.Equal("hello", box1.Text);
        Assert.Equal(string.Empty, box2.Text);
    }

    [Fact]
    public void Form_EmptyForm_HandlesKeysWithoutThrowing()
    {
        var reader = new TestInputReader();
        var form = new Form(reader);

        reader.SendTab();
        reader.SendText("test");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            form.HandleKey(key);
        }

        // Should not throw
    }

    [Fact]
    public void Form_Render_RendersAllFields()
    {
        var reader = new TestInputReader();
        var form = new Form(reader);
        var box1 = new TextBox(reader).WithLabel("Field 1");
        var box2 = new TextBox(reader).WithLabel("Field 2");

        form.AddField(box1);
        form.AddField(box2);

        var buffer = ScreenBuffer.Create(80, 10);
        form.Render(buffer, 0, 0, 40);

        // Both labels should appear
        Assert.Contains("Field 1", Row(buffer, 0));
        Assert.Contains("Field 2", Row(buffer, 2)); // Each field takes 2 rows
    }

    [Fact]
    public void Form_FocusedField_Property_ReturnsCorrectField()
    {
        var reader = new TestInputReader();
        var form = new Form(reader);
        var box1 = new TextBox(reader);
        var box2 = new TextBox(reader);

        form.AddField(box1);
        form.AddField(box2);

        Assert.Same(box1, form.FocusedField);

        reader.SendTab();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            form.HandleKey(key);
        }

        Assert.Same(box2, form.FocusedField);
    }

    [Fact]
    public void Form_Fields_Property_ReturnsAllFields()
    {
        var reader = new TestInputReader();
        var form = new Form(reader);
        var box1 = new TextBox(reader);
        var box2 = new TextBox(reader);

        form.AddField(box1);
        form.AddField(box2);

        Assert.Equal(2, form.Fields.Count);
        Assert.Same(box1, form.Fields[0]);
        Assert.Same(box2, form.Fields[1]);
    }
}
