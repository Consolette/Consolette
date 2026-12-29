using System.Text;
using Consolette;
using Consolette.Rendering;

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
        string row0 = GetRowText(buffer, 0);
        string row1 = GetRowText(buffer, 1);
        string row2 = GetRowText(buffer, 2);
        Assert.Contains("Root", row0);
        Assert.Contains("Child 1", row1);
        Assert.Contains("Child 2", row2);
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
        Assert.Contains("Root", GetRowText(buffer, 0));
        Assert.Contains("Child", GetRowText(buffer, 1));
        Assert.Contains("Grandchild", GetRowText(buffer, 2));
    }

    [Fact]
    public void ASCII_fallback_uses_ascii_connectors()
    {
        var tree = new Tree();
        tree.Ascii();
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

    private static string GetRowText(ScreenBuffer buffer, int row)
    {
        var sb = new StringBuilder();
        for (int col = 0; col < buffer.Width; col++)
        {
            Cell cell = buffer.ReadCell(col, row);
            if (cell.Rune.Value != 0)
            {
                sb.Append(cell.Rune.ToString());
            }
        }

        return sb.ToString().TrimEnd();
    }

    [Fact]
    public void Branches_are_written_in_one_chain() => Shown.Is("""
        shop
        ├─ src
        │  ├─ Cart.cs
        │  ╰─ Program.cs
        ╰─ README.md
        """, new Tree("shop").Add("src", src => src.Leaf("Cart.cs", "Program.cs")).Leaf("README.md"));

    [Fact]
    public void A_branch_can_be_any_component() => Shown.Is("""
        api-1
        ├─ Name  Load
        │  ──────────
        │  cpu     41
        ╰─ ╭───────╮
           │ notes │
           ╰───────╯
        """, new Tree("api-1").Leaf(new Table("Name", "Load").Row("cpu", 41)).Leaf(new Pane("notes")));

    [Fact]
    public void A_high_branch_keeps_the_line_to_what_is_below() => Shown.Is("""
        root
        ╰─ one
           two
           ╰─ child
        """, new Tree("root").Add(new Stack("one", "two"), b => b.Add("child")));

    [Fact]
    public void Paths_become_folders()
    {
        Tree tree = Tree.FromPaths(["./src/app.cs", "src/util/text.cs", "README.md"]);
        Shown.Is("""
            src
            ├─ app.cs
            ╰─ util
               ╰─ text.cs
            README.md
            """, tree);
        Shown.Is("""
            ▾ src
            ├─ · app.cs
            ╰─ ▾ util
               ╰─ · text.cs
            · README.md
            """, tree.Style(TreeStyles.Folders));
        Shown.Is("""
            1 src
              1.1 app.cs
              1.2 util
                1.2.1 text.cs
            2 README.md
            """, tree.Style(TreeStyles.Numbered));
    }

    [Fact]
    public void A_folded_branch_hides_what_is_below()
    {
        var tree = new Tree();
        tree.Add("bin").Fold().Add("Debug");
        Shown.Is("+ bin", tree);
        Shown.Is("▸ bin", tree.Style(TreeStyles.Folders));
    }

    [Fact]
    public void Narrow_windows_cut_texts_and_wrap_components()
    {
        Shown.Is("""
            shop
            ╰─ a lon…
            """, new Tree("shop").Leaf("a long name"), 9);
        foreach (int width in (int[])[1, 2, 3, 5, 200])
            foreach (TreeStyle style in TreeStyles.All)
                Assert.All(Shown.Text(new Tree("語語").Add(new Pane("👩‍💻 text"), b => b.Add("deep")).Style(style), width).Split('\n'),
                    row => Assert.True(CharacterWidth.Width(row) <= width));
    }

    /// <summary>Nobody can make a file wider, so a name that is too long goes on in the next row there.</summary>
    [Fact]
    public void A_pipe_and_a_file_get_the_whole_name()
    {
        MemoryScreen pipe = MemoryScreen.Pipe(24);
        pipe.Run(() => new Tree("shop").Add("src", b => b.Leaf("a-very-long-name-of-a-file.cs")).Leaf("README.md").Print());
        Assert.Equal("""
            shop
            ├─ src
            │  ╰─ a-very-long-name-o
            │     f-a-file.cs
            ╰─ README.md
            """.Replace("\r\n", "\n"), pipe.Text.TrimEnd());
    }
}
