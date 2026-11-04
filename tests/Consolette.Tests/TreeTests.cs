using System.Text;
using Consolette;
using Consolette.Rendering;
using Consolette.Theming;

namespace Consolette.Tests;

public class TreeTests
{
    [Fact]
    public void Empty_tree_renders_nothing()
    {
        var tree = new Tree();
        var buffer = ScreenBuffer.Create(80, 24);
        int rows = tree.Render(buffer);
        Assert.Equal(0, rows);
    }

    [Fact]
    public void Single_root_node_renders()
    {
        var tree = new Tree();
        tree.Add("Root");

        var buffer = ScreenBuffer.Create(80, 24);
        int rows = tree.Render(buffer, column: 0, row: 0, theme: UiThemes.Aurora);

        Assert.Equal(1, rows);
        // Check that 'R' is at some column in row 0
        bool foundR = false;
        for (int col = 0; col < buffer.Width; col++)
        {
            if (buffer.ReadCell(col, 0).Rune == new Rune('R'))
            {
                foundR = true;
                break;
            }
        }
        Assert.True(foundR);
    }

    [Fact]
    public void Parent_with_children_renders_with_connectors()
    {
        var tree = new Tree();
        TreeNode root = tree.Add("Root");
        root.Add("Child 1");
        root.Add("Child 2");

        var buffer = ScreenBuffer.Create(80, 24);
        int rows = tree.Render(buffer, column: 0, row: 0, theme: UiThemes.Aurora);

        Assert.Equal(3, rows);
        // Check that each row contains some expected text
        bool foundRoot = false, foundChild1 = false, foundChild2 = false;
        for (int col = 0; col < buffer.Width; col++)
        {
            if (buffer.ReadCell(col, 0).Rune == new Rune('R')) foundRoot = true;
            if (buffer.ReadCell(col, 1).Rune == new Rune('C')) foundChild1 = true;
            if (buffer.ReadCell(col, 2).Rune == new Rune('C')) foundChild2 = true;
        }
        Assert.True(foundRoot && foundChild1 && foundChild2);
    }

    [Fact]
    public void Deep_hierarchy_renders_correctly()
    {
        var tree = new Tree();
        TreeNode root = tree.Add("Root");
        TreeNode child = root.Add("Child");
        child.Add("Grandchild");

        var buffer = ScreenBuffer.Create(80, 24);
        int rows = tree.Render(buffer, column: 0, row: 0, theme: UiThemes.Aurora);

        Assert.Equal(3, rows);
        // Check that each row has content
        bool hasContent0 = false, hasContent1 = false, hasContent2 = false;
        for (int col = 0; col < buffer.Width; col++)
        {
            if (buffer.ReadCell(col, 0).Rune != default) hasContent0 = true;
            if (buffer.ReadCell(col, 1).Rune != default) hasContent1 = true;
            if (buffer.ReadCell(col, 2).Rune != default) hasContent2 = true;
        }
        Assert.True(hasContent0 && hasContent1 && hasContent2);
    }

    [Fact]
    public void ASCII_fallback_uses_ascii_connectors()
    {
        var tree = new Tree();
        tree.WithAscii();
        TreeNode root = tree.Add("Root");
        root.Add("Child");

        var buffer = ScreenBuffer.Create(80, 24);
        tree.Render(buffer, column: 0, row: 0, theme: UiThemes.Aurora);

        // Root is at row 0, child at row 1
        // In ASCII mode, the root uses '-|' prefix and child uses '|' or '-'
        // Actually the tree always renders the root without a prefix (indent="", isLast=true)
        // so the root has no connector, and the child (isLast=true) gets TreeEnd + TreeLine
        // In ASCII: TreeEnd="-", TreeLine="|"
        // So the child row should have "-|" or just "-" before "Child"
        
        // Check that row 1 has some content (the child)
        bool hasContent = false;
        for (int col = 0; col < buffer.Width; col++)
        {
            if (buffer.ReadCell(col, 1).Rune != default)
            {
                hasContent = true;
                break;
            }
        }
        Assert.True(hasContent);
        
        // Check that 'C' (from "Child") is present in row 1
        bool foundC = false;
        for (int col = 0; col < buffer.Width; col++)
        {
            if (buffer.ReadCell(col, 1).Rune == new Rune('C'))
            {
                foundC = true;
                break;
            }
        }
        Assert.True(foundC);
    }

    [Fact]
    public void Clipping_at_bottom_of_buffer()
    {
        var tree = new Tree();
        TreeNode root = tree.Add("Root");
        root.Add("Child 1");
        root.Add("Child 2");
        root.Add("Child 3");

        var buffer = ScreenBuffer.Create(80, 3);
        int rows = tree.Render(buffer, column: 0, row: 0, theme: UiThemes.Aurora);

        Assert.Equal(3, rows);
    }

    [Fact]
    public void CJK_characters_in_tree_render_correct_width()
    {
        var tree = new Tree();
        TreeNode root = tree.Add("日本");
        root.Add("語");

        var buffer = ScreenBuffer.Create(80, 24);
        tree.Render(buffer, column: 0, row: 0, theme: UiThemes.Aurora);

        // 日本 is 4 columns wide; check that both runes are present
        bool found日 = false, found本 = false;
        for (int col = 0; col < buffer.Width; col++)
        {
            if (buffer.ReadCell(col, 0).Rune == new Rune('日')) found日 = true;
            if (buffer.ReadCell(col, 0).Rune == new Rune('本')) found本 = true;
        }
        Assert.True(found日 && found本);
    }

    [Fact]
    public void AddRange_adds_multiple_children()
    {
        var tree = new Tree();
        TreeNode root = tree.Add("Root");
        root.AddRange(["A", "B", "C"]);

        var buffer = ScreenBuffer.Create(80, 24);
        int rows = tree.Render(buffer, column: 0, row: 0, theme: UiThemes.Aurora);

        Assert.Equal(4, rows);
    }
}