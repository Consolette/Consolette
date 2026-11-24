using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;
using Consolette.Layout;
using Consolette.Input;

namespace Consolette.Showcase;

/// <summary>
/// Page demonstrating Pane, TabBar and Form controls.
/// </summary>
public sealed class LayoutPage : ShowcasePage
{
    public override string Name => "layout";
    public override string Title => "Layout";
    public override string Description => "Panes, TabBar, Form with focus cycling";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        UiTheme t = ThemeManager.Current;
        int width = buffer.Width;
        int col = 2;
        int row = 1;

        buffer.WriteText(col, row++, Title, t.HeadingStyle);
        row++;

        // Pane section
        if (row + 8 < buffer.Height)
        {
            buffer.WriteText(col, row++, "pane (bordered container)", t.HeadingStyle);
            row++;
            var pane = new Pane().WithTitle("Status Report");
            pane.Render(buffer, col, row, Math.Min(50, width - 4), 5);
            row += 5 + 2;
        }

        // TabBar section
        if (row + 6 < buffer.Height)
        {
            buffer.WriteText(col, row++, "tab bar", t.HeadingStyle);
            row++;
            var tab = new TabBar().WithTabs(["Overview", "Details", "Settings"]);
            tab.Render(buffer, col, row, width);
            row += 3 + 2;
        }

        // Form section
        if (row + 10 < buffer.Height)
        {
            buffer.WriteText(col, row++, "form (Tab/Shift+Tab to cycle fields)", t.HeadingStyle);
            row++;
            buffer.WriteText(col, row, "Form demo: focus starts on first field. Press Tab to advance.", t.MutedStyle);
            row += 2;

            // Create a test reader for static demo
            var reader = new TestInputReader();
            var form = new Form(reader);
            var tb = new TextBox(reader).WithLabel("Name");
            form.AddField(tb);
            var nb = new NumberBox(reader).WithLabel("Age").WithMin(0).WithMax(120);
            form.AddField(nb);

            // Render form manually (fields need buffer space)
            int fieldRow = row;
            for (int i = 0; i < form.Fields.Count && fieldRow < buffer.Height - 1; i++)
            {
                var field = form.Fields[i];
                bool focused = i == form.FocusedFieldIndex;
                var labelStyle = focused ? t.AccentStyle : t.MutedStyle;

                // Render label if present
                if (field is TextBox text && !string.IsNullOrEmpty(text.Label))
                {
                    buffer.WriteText(col, fieldRow, text.Label, labelStyle);
                    fieldRow++;
                }

                // Render the field
                field.Render(buffer, col, fieldRow, Math.Min(40, width - col));
                fieldRow += 2;
            }
        }

        WriteHints(buffer, "q quit  Esc back");
    }
}
