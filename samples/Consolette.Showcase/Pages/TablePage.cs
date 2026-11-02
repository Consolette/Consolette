using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Batch 4 page: tables with headers, footers, alignment, width policies, wrapping and frames.
/// </summary>
public sealed class TablePage : ShowcasePage
{
    public override string Name => "table";
    public override string Title => "Table";
    public override string Description => "Data tables with alignment, widths, wrapping and frames";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        UiTheme t = ThemeManager.Current;
        int width = buffer.Width;
        int col = 2;
        int row = 1;

        // Section: heading + description
        buffer.WriteText(col, row++, Title, t.HeadingStyle);
        row++;

        buffer.WriteText(col, row, "Tables present data clearly — one accent, no rainbow, generous spacing.", t.MutedStyle);
        row++;
        row++;

        // Section: basic table with semantic status colors
        buffer.WriteText(col, row++, "basic table", t.HeadingStyle);
        row++;
        var basic = new Table("Service", "Status", "Version");
        basic.AddRow(["api-gateway", new TableContent.Styled("● running", UiStyle.Plain.WithForeground(t.Success)), "2.14.0"]);
        basic.AddRow(["worker-pool", new TableContent.Styled("● running", UiStyle.Plain.WithForeground(t.Success)), "2.14.0"]);
        basic.AddRow(["legacy-sync", new TableContent.Styled("● degraded", UiStyle.Plain.WithForeground(t.Warning)), "1.9.2"]);
        basic.AddRow(["backup-agent", new TableContent.Styled("● stopped", UiStyle.Plain.WithForeground(t.Error)), "0.8.1"]);
        row += basic.Render(buffer, col, row, t) + 2;

        // Section: alignment
        if (row + 10 < buffer.Height)
        {
            buffer.WriteText(col, row++, "alignment (left, center, right)", t.HeadingStyle);
            row++;
            var aligned = new Table();
            aligned.AddColumn("Left", TextAlignment.Left);
            aligned.AddColumn("Center", TextAlignment.Center);
            aligned.AddColumn("Right", TextAlignment.Right);
            aligned.AddRow("this", "text", "is");
            aligned.AddRow("aligned", "within", "columns");
            row += aligned.Render(buffer, col, row, t) + 2;
        }

        // Section: wrapped content
        if (row + 8 < buffer.Height)
        {
            buffer.WriteText(col, row++, "wrapped content", t.HeadingStyle);
            row++;
            var wrapped = new Table("Description");
            wrapped.AddColumn("Text", TextAlignment.Left, TableColumnWidth.Fixed, 40);
            wrapped.AddWrappedRow("The quick brown fox jumps over the lazy dog. This text wraps inside the column when it's too wide.");
            row += wrapped.Render(buffer, col, row, t) + 2;
        }

        // Section: framed table
        if (row + 8 < buffer.Height)
        {
            buffer.WriteText(col, row++, "framed table with title", t.HeadingStyle);
            row++;
            var framed = new Table("Task", "State");
            framed.WithFrame();
            framed.Title("Build Progress");
            framed.AddRow(["compile", new TableContent.Styled("✓ done", UiStyle.Plain.WithForeground(t.Success))]);
            framed.AddRow(["test", new TableContent.Styled("⟳ running", UiStyle.Plain.WithForeground(t.Accent))]);
            framed.AddRow(["package", new TableContent.Styled("○ pending", t.MutedStyle)]);
            framed.Footer("3 tasks, 1 complete");
            row += framed.Render(buffer, col, row, t) + 2;
        }
    }
}