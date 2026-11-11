using System.Text;
using System.Threading;
using Consolette.Input;
using Consolette.Rendering;
using Consolette.Style;
using Xunit;

namespace Consolette.Tests;

public sealed class InputTests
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

    // ---------- TestInputReader ----------

    [Fact]
    public void TestInputReader_EmptyQueue_ReturnsFalse()
    {
        var reader = new TestInputReader();
        bool result = reader.TryReadKey(out _, CancellationToken.None);
        Assert.False(result);
    }

    [Fact]
    public void TestInputReader_SendText_ReturnsEachCharacter()
    {
        var reader = new TestInputReader();
        reader.SendText("ab");

        Assert.True(reader.TryReadKey(out ConsoleKeyInfo key1, CancellationToken.None));
        Assert.Equal('a', key1.KeyChar);

        Assert.True(reader.TryReadKey(out ConsoleKeyInfo key2, CancellationToken.None));
        Assert.Equal('b', key2.KeyChar);

        Assert.False(reader.TryReadKey(out _, CancellationToken.None));
    }

    [Fact]
    public void TestInputReader_SendEnter_ReturnsEnterKey()
    {
        var reader = new TestInputReader();
        reader.SendEnter();

        Assert.True(reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None));
        Assert.Equal(ConsoleKey.Enter, key.Key);
        Assert.Equal('\r', key.KeyChar);
    }

    [Fact]
    public void TestInputReader_SendEscape_ReturnsEscapeKey()
    {
        var reader = new TestInputReader();
        reader.SendEscape();

        Assert.True(reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None));
        Assert.Equal(ConsoleKey.Escape, key.Key);
    }

    [Fact]
    public void TestInputReader_SendBackspace_ReturnsBackspaceKey()
    {
        var reader = new TestInputReader();
        reader.SendBackspace();

        Assert.True(reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None));
        Assert.Equal(ConsoleKey.Backspace, key.Key);
    }

    [Fact]
    public void TestInputReader_SendTab_ReturnsTabKey()
    {
        var reader = new TestInputReader();
        reader.SendTab();

        Assert.True(reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None));
        Assert.Equal(ConsoleKey.Tab, key.Key);
    }

    [Fact]
    public void TestInputReader_SendArrows_ReturnArrowKeys()
    {
        var reader = new TestInputReader();
        reader.SendUp();
        reader.SendDown();
        reader.SendLeft();
        reader.SendRight();

        Assert.True(reader.TryReadKey(out ConsoleKeyInfo k1, CancellationToken.None));
        Assert.Equal(ConsoleKey.UpArrow, k1.Key);

        Assert.True(reader.TryReadKey(out ConsoleKeyInfo k2, CancellationToken.None));
        Assert.Equal(ConsoleKey.DownArrow, k2.Key);

        Assert.True(reader.TryReadKey(out ConsoleKeyInfo k3, CancellationToken.None));
        Assert.Equal(ConsoleKey.LeftArrow, k3.Key);

        Assert.True(reader.TryReadKey(out ConsoleKeyInfo k4, CancellationToken.None));
        Assert.Equal(ConsoleKey.RightArrow, k4.Key);
    }

    // ---------- TextBox ----------

    [Fact]
    public void TextBox_InitialText_IsEmpty()
    {
        var reader = new TestInputReader();
        var box = new TextBox(reader);
        Assert.Equal(string.Empty, box.Text);
        Assert.Equal(0, box.CursorPosition);
        Assert.False(box.IsFocused);
    }

    [Fact]
    public void TextBox_SendText_UpdatesTextAndCursor()
    {
        var reader = new TestInputReader();
        var box = new TextBox(reader);
        reader.SendText("hi");

        // Read and handle each key
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        Assert.Equal("hi", box.Text);
        Assert.Equal(2, box.CursorPosition);
    }

    [Fact]
    public void TextBox_MaxLength_ClampsInput()
    {
        var reader = new TestInputReader();
        var box = new TextBox(reader).WithMaxLength(3);
        reader.SendText("abcdef");

        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        Assert.Equal("abc", box.Text);
    }

    [Fact]
    public void TextBox_Backspace_RemovesCharacter()
    {
        var reader = new TestInputReader();
        var box = new TextBox(reader);
        reader.SendText("ab");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        reader.SendBackspace();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        Assert.Equal("a", box.Text);
        Assert.Equal(1, box.CursorPosition);
    }

    [Fact]
    public void TextBox_ArrowKeys_MoveCursor()
    {
        var reader = new TestInputReader();
        var box = new TextBox(reader);
        reader.SendText("ab");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        reader.SendLeft();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }
        Assert.Equal(1, box.CursorPosition);

        reader.SendLeft();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }
        Assert.Equal(0, box.CursorPosition);

        reader.SendRight();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }
        Assert.Equal(1, box.CursorPosition);
    }

    [Fact]
    public void TextBox_Focus_Blur_UpdatesState()
    {
        var reader = new TestInputReader();
        var box = new TextBox(reader);
        Assert.False(box.IsFocused);

        box.Focus();
        Assert.True(box.IsFocused);

        box.Blur();
        Assert.False(box.IsFocused);
    }

    [Fact]
    public void TextBox_Validator_CalledOnChange()
    {
        var reader = new TestInputReader();
        var box = new TextBox(reader);
        bool validatorCalled = false;
        box.Validator = text =>
        {
            validatorCalled = true;
            return (text.Length > 0, "Required");
        };

        // Setting validator triggers Validate()
        Assert.True(validatorCalled);

        reader.SendText("x");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        Assert.True(validatorCalled);
        Assert.True(box.Validate());
    }

    [Fact]
    public void TextBox_Render_ShowsText()
    {
        var reader = new TestInputReader();
        var box = new TextBox(reader);
        reader.SendText("test");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        var buffer = ScreenBuffer.Create(80, 5);
        box.Render(buffer, 0, 0, 40);

        Assert.Contains("test", Row(buffer, 0));
    }

    [Fact]
    public void TextBox_Render_ShowsPlaceholder_WhenEmpty()
    {
        var reader = new TestInputReader();
        var box = new TextBox(reader).WithPlaceholder("Enter...");

        var buffer = ScreenBuffer.Create(80, 5);
        box.Render(buffer, 0, 0, 40);

        Assert.Contains("Enter...", Row(buffer, 0));
    }

    [Fact]
    public void TextBox_Render_TruncatesToWidth()
    {
        var reader = new TestInputReader();
        var box = new TextBox(reader);
        reader.SendText("This is a very long text that exceeds the width");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        var buffer = ScreenBuffer.Create(80, 5);
        box.Render(buffer, 0, 0, 20); // Narrow width

        string row = Row(buffer, 0);
        // Should be truncated, not throw
        Assert.True(row.Length <= 20);
    }

    // ---------- PasswordBox ----------

    [Fact]
    public void PasswordBox_MasksCharacters()
    {
        var reader = new TestInputReader();
        var box = new PasswordBox(reader);
        reader.SendText("secret");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        Assert.Equal("secret", box.Text);

        var buffer = ScreenBuffer.Create(80, 5);
        box.Render(buffer, 0, 0, 40);

        string row = Row(buffer, 0);
        Assert.Contains("••••••", row); // 6 mask chars
        Assert.DoesNotContain("secret", row);
    }

    [Fact]
    public void PasswordBox_CustomMask_Works()
    {
        var reader = new TestInputReader();
        var box = new PasswordBox(reader).WithMaskChar('*');
        reader.SendText("ab");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        var buffer = ScreenBuffer.Create(80, 5);
        box.Render(buffer, 0, 0, 40);

        Assert.Contains("**", Row(buffer, 0));
    }

    [Fact]
    public void PasswordBox_MaxLength_ClampsInput()
    {
        var reader = new TestInputReader();
        var box = new PasswordBox(reader).WithMaxLength(2);
        reader.SendText("abcd");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        Assert.Equal("ab", box.Text);
    }

    // ---------- NumberBox ----------

    [Fact]
    public void NumberBox_Digits_UpdateValue()
    {
        var reader = new TestInputReader();
        var box = new NumberBox(reader);
        reader.SendText("42");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        Assert.Equal(42, box.Value);
    }

    [Fact]
    public void NumberBox_UpArrow_Increments()
    {
        var reader = new TestInputReader();
        var box = new NumberBox(reader);
        reader.SendUp();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        Assert.Equal(1, box.Value);
    }

    [Fact]
    public void NumberBox_DownArrow_Decrements()
    {
        var reader = new TestInputReader();
        var box = new NumberBox(reader);
        reader.SendDown();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        Assert.Equal(-1, box.Value);
    }

    [Fact]
    public void NumberBox_MinMax_ClampsValue()
    {
        var reader = new TestInputReader();
        var box = new NumberBox(reader).WithMin(0).WithMax(10);
        reader.SendText("99");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        Assert.Equal(10, box.Value); // Clamped to max
    }

    [Fact]
    public void NumberBox_Increment_Decrement_Work()
    {
        var reader = new TestInputReader();
        var box = new NumberBox(reader);
        box.Increment();
        Assert.Equal(1, box.Value);

        box.Decrement();
        Assert.Equal(0, box.Value);
    }

    // ---------- Confirm ----------

    [Fact]
    public void Confirm_Y_SetsTrue()
    {
        var reader = new TestInputReader();
        var confirm = new Confirm(reader).WithPrompt("Proceed?");
        reader.SendKey(ConsoleKey.Y, 'y');
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            confirm.HandleKey(key);
        }

        Assert.True(confirm.Result);
    }

    [Fact]
    public void Confirm_N_SetsFalse()
    {
        var reader = new TestInputReader();
        var confirm = new Confirm(reader).WithPrompt("Proceed?");
        reader.SendKey(ConsoleKey.N, 'n');
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            confirm.HandleKey(key);
        }

        Assert.False(confirm.Result);
    }

    [Fact]
    public void Confirm_Enter_UsesDefault()
    {
        var reader = new TestInputReader();
        var confirm = new Confirm(reader).WithPrompt("Proceed?").WithDefaultToYes(true);
        reader.SendEnter();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            confirm.HandleKey(key);
        }

        Assert.True(confirm.Result);
    }

    [Fact]
    public void Confirm_Enter_WithDefaultNo_ReturnsFalse()
    {
        var reader = new TestInputReader();
        var confirm = new Confirm(reader).WithPrompt("Proceed?").WithDefaultToYes(false);
        reader.SendEnter();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            confirm.HandleKey(key);
        }

        Assert.False(confirm.Result);
    }

    [Fact]
    public void Confirm_Render_ShowsPromptAndOptions()
    {
        var reader = new TestInputReader();
        var confirm = new Confirm(reader).WithPrompt("Save changes?").WithDefaultToYes(true);

        var buffer = ScreenBuffer.Create(80, 5);
        confirm.Render(buffer, 0, 0, 40);

        string row = Row(buffer, 0);
        Assert.Contains("Save changes?", row);
        Assert.Contains("[Y/n]", row);
    }

    // ---------- Select<T> ----------

    [Fact]
    public void Select_AddItems_SetsFirstSelected()
    {
        var reader = new TestInputReader();
        var select = new Select<string>(reader).AddItems(new[] { "a", "b", "c" });

        Assert.Equal(0, select.SelectedIndex);
        Assert.Equal("a", select.SelectedItem);
    }

    [Fact]
    public void Select_DownArrow_MovesSelection()
    {
        var reader = new TestInputReader();
        var select = new Select<string>(reader).AddItems(new[] { "a", "b", "c" });

        reader.SendDown();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            select.HandleKey(key);
        }

        Assert.Equal(1, select.SelectedIndex);
        Assert.Equal("b", select.SelectedItem);
    }

    [Fact]
    public void Select_UpArrow_AtTop_StaysAtTop()
    {
        var reader = new TestInputReader();
        var select = new Select<string>(reader).AddItems(new[] { "a", "b", "c" });

        reader.SendUp();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            select.HandleKey(key);
        }

        Assert.Equal(0, select.SelectedIndex);
    }

    [Fact]
    public void Select_DownArrow_AtBottom_StaysAtBottom()
    {
        var reader = new TestInputReader();
        var select = new Select<string>(reader).AddItems(new[] { "a", "b", "c" });

        reader.SendDown();
        reader.SendDown();
        reader.SendDown(); // Past the end
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            select.HandleKey(key);
        }

        Assert.Equal(2, select.SelectedIndex);
    }

    [Fact]
    public void Select_MaxVisibleItems_RendersSubset()
    {
        var reader = new TestInputReader();
        var select = new Select<string>(reader)
            .AddItems(new[] { "a", "b", "c", "d", "e" })
            .WithMaxVisibleItems(3);

        var buffer = ScreenBuffer.Create(80, 10);
        select.Render(buffer, 0, 0, 40);

        // Should render at most 3 items
        int rowCount = 0;
        for (int i = 0; i < 10; i++)
        {
            if (!string.IsNullOrWhiteSpace(Row(buffer, i)))
            {
                rowCount++;
            }
        }

        Assert.True(rowCount <= 3);
    }

    // ---------- MultiSelect<T> ----------

    [Fact]
    public void MultiSelect_Spacebar_TogglesItem()
    {
        var reader = new TestInputReader();
        var multi = new MultiSelect<string>(reader).AddItems(new[] { "a", "b", "c" });

        reader.SendKey(ConsoleKey.Spacebar, ' ');
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            multi.HandleKey(key);
        }

        Assert.Contains("a", multi.SelectedItems);
    }

    [Fact]
    public void MultiSelect_Enter_TogglesItem()
    {
        var reader = new TestInputReader();
        var multi = new MultiSelect<string>(reader).AddItems(new[] { "a", "b", "c" });

        reader.SendEnter();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            multi.HandleKey(key);
        }

        Assert.Contains("a", multi.SelectedItems);
    }

    [Fact]
    public void MultiSelect_Twice_Untoggles()
    {
        var reader = new TestInputReader();
        var multi = new MultiSelect<string>(reader).AddItems(new[] { "a", "b", "c" });

        reader.SendKey(ConsoleKey.Spacebar, ' ');
        reader.SendKey(ConsoleKey.Spacebar, ' ');
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            multi.HandleKey(key);
        }

        Assert.Empty(multi.SelectedItems);
    }

    [Fact]
    public void MultiSelect_DownArrow_MovesCursor()
    {
        var reader = new TestInputReader();
        var multi = new MultiSelect<string>(reader).AddItems(new[] { "a", "b", "c" });

        reader.SendDown();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            multi.HandleKey(key);
        }

        Assert.Equal(1, multi.CursorIndex);
    }

    [Fact]
    public void MultiSelect_ToggleAtCursor_ThenMove_SelectsCorrectItem()
    {
        var reader = new TestInputReader();
        var multi = new MultiSelect<string>(reader).AddItems(new[] { "a", "b", "c" });

        reader.SendKey(ConsoleKey.Spacebar, ' '); // Toggle 'a'
        reader.SendDown(); // Move to 'b'
        reader.SendKey(ConsoleKey.Spacebar, ' '); // Toggle 'b'
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            multi.HandleKey(key);
        }

        Assert.Contains("a", multi.SelectedItems);
        Assert.Contains("b", multi.SelectedItems);
        Assert.Equal(2, multi.SelectedItems.Count);
    }

    // ---------- SearchBox<T> ----------

    [Fact]
    public void SearchBox_WithItems_FiltersInitialList()
    {
        var reader = new TestInputReader();
        var search = new SearchBox<string>(reader).WithItems(new[] { "apple", "banana", "cherry" });

        Assert.Equal(3, search.FilteredItems.Count);
        Assert.Equal(0, search.SelectedIndex);
    }

    [Fact]
    public void SearchBox_SendText_FiltersResults()
    {
        var reader = new TestInputReader();
        var search = new SearchBox<string>(reader).WithItems(new[] { "apple", "banana", "cherry" });

        reader.SendText("an");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            search.HandleKey(key);
        }

        // "banana" contains "an"
        Assert.Single(search.FilteredItems);
        Assert.Equal("banana", search.FilteredItems[0]);
    }

    [Fact]
    public void SearchBox_EmptyQuery_RestoresAllItems()
    {
        var reader = new TestInputReader();
        var search = new SearchBox<string>(reader).WithItems(new[] { "apple", "banana", "cherry" });

        reader.SendText("an");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            search.HandleKey(key);
        }

        Assert.Single(search.FilteredItems);

        // Delete all characters
        reader.SendBackspace();
        reader.SendBackspace();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            search.HandleKey(key);
        }

        Assert.Equal(3, search.FilteredItems.Count);
    }

    [Fact]
    public void SearchBox_WithSelector_UsesCustomSearch()
    {
        var reader = new TestInputReader();
        var search = new SearchBox<string>(reader)
            .WithItems(new[] { "apple", "banana", "cherry" })
            .WithSearchTextSelector(s => s.Substring(0, 1)); // Search by first letter only

        reader.SendText("b");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            search.HandleKey(key);
        }

        // Only "banana" starts with 'b' (first letter selector)
        Assert.Single(search.FilteredItems);
    }

    [Fact]
    public void SearchBox_DownArrow_MovesSelection()
    {
        var reader = new TestInputReader();
        var search = new SearchBox<string>(reader).WithItems(new[] { "a", "b", "c" });

        reader.SendDown();
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            search.HandleKey(key);
        }

        Assert.Equal(1, search.SelectedIndex);
    }

    [Fact]
    public void SearchBox_OnFilterChanged_CalledOnChange()
    {
        var reader = new TestInputReader();
        int callbackCount = 0;
        var search = new SearchBox<string>(reader)
            .WithItems(new[] { "a", "b" })
            .OnFilterChanged(_ => callbackCount++);

        reader.SendText("a");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            search.HandleKey(key);
        }

        Assert.True(callbackCount > 0);
    }

    // ---------- Width variations (40, 80, 120) ----------

    [Theory]
    [InlineData(40)]
    [InlineData(80)]
    [InlineData(120)]
    public void TextBox_RendersAtVariousWidths(int width)
    {
        var reader = new TestInputReader();
        var box = new TextBox(reader);
        reader.SendText("test");
        while (reader.TryReadKey(out ConsoleKeyInfo key, CancellationToken.None))
        {
            box.HandleKey(key);
        }

        var buffer = ScreenBuffer.Create(width, 5);
        box.Render(buffer, 0, 0, width);

        Assert.Contains("test", Row(buffer, 0));
    }

    [Theory]
    [InlineData(40)]
    [InlineData(80)]
    [InlineData(120)]
    public void Select_RendersAtVariousWidths(int width)
    {
        var reader = new TestInputReader();
        var select = new Select<string>(reader).AddItems(new[] { "item1", "item2" });

        var buffer = ScreenBuffer.Create(width, 10);
        select.Render(buffer, 0, 0, width);

        Assert.Contains("item1", Row(buffer, 0));
    }
}
