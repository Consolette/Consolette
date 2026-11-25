using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>Base class for how-to pages that show code + output.</summary>
public abstract class HowToPageBase : ShowcasePage
{
    public abstract string Category { get; }

    protected static void WriteHeading(ScreenBuffer buffer, int col, int row, string text)
    {
        var t = ThemeManager.Current;
        buffer.WriteText(col, row, text, t.HeadingStyle);
    }

    protected static void WriteCode(ScreenBuffer buffer, int col, int row, string code)
    {
        var t = ThemeManager.Current;
        // Write code block with muted background
        int maxLen = Math.Min(code.Length, buffer.Width - col - 2);
        buffer.WriteText(col, row, code[..maxLen], t.MutedStyle);
    }

    protected static int WriteCodeBlock(ScreenBuffer buffer, int col, ref int row, string code, int maxHeight)
    {
        var t = ThemeManager.Current;
        int linesWritten = 0;
        foreach (var line in code.Split('\n'))
        {
            if (row >= buffer.Height - 1 || linesWritten >= maxHeight) break;
            WriteCode(buffer, col, row, line.TrimEnd());
            row++;
            linesWritten++;
        }
        return linesWritten;
    }

    /// <summary>Every how-to page ends with the standard key hints.</summary>
    protected static void WriteHints(ScreenBuffer buffer)
    {
        var t = ThemeManager.Current;
        string hints = "q quit  Esc back";
        if (hints.Length > buffer.Width - 2) hints = hints[..(buffer.Width - 2)];
        buffer.WriteText(1, buffer.Height - 1, hints, t.MutedStyle.WithDim());
    }
}

/// <summary>Base for the how-to pages that show one compiled snippet and its real output.</summary>
public abstract class HowToDocPage : HowToPageBase
{
    protected abstract Catalog.HowToExamples.Doc Doc { get; }

    public override string Title => Doc.Title;
    public override string Description => Doc.Description;

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        var t = ThemeManager.Current;
        int col = 2, row = 1;
        WriteHeading(buffer, col, row++, Title);
        row++;

        WriteHeading(buffer, col, row++, "code");
        int maxCode = Math.Max(1, Math.Min(12, buffer.Height - row - 8));
        WriteCodeBlock(buffer, col, ref row, Doc.Code, maxCode);

        // "output" heading only when the code does not already reach the bottom.
        if (row < buffer.Height - 6)
        {
            WriteHeading(buffer, col, row++, "output");
            DrawOutput(buffer, col, row, Doc.Output);
        }

        WriteHints(buffer);
    }

    /// <summary>Renders an output buffer cell by cell (no clipping surprises).</summary>
    private static int DrawOutput(ScreenBuffer buffer, int col, int row, ScreenBuffer output)
    {
        int drawn = 0;
        for (int y = 0; y < output.Height && row + y < buffer.Height - 1; y++)
        {
            for (int x = 0; x < output.Width && col + x < buffer.Width; x++)
            {
                var cell = output.ReadCell(x, y);
                if (cell.IsEmpty || cell.Rune.Value == 0) continue;
                buffer.WriteCell(col + x, row + y, cell.Rune, cell.Style, cell.IsContinuation);
            }
            drawn = y + 1;
        }
        return drawn;
    }
}

public sealed class HowToTablePage : HowToDocPage
{
    public override string Name => "howto-table";
    public override string Category => "tables";
    protected override Catalog.HowToExamples.Doc Doc => Catalog.HowToExamples.All[0];
}

public sealed class HowToPromptPage : HowToDocPage
{
    public override string Name => "howto-prompt";
    public override string Category => "prompts";
    protected override Catalog.HowToExamples.Doc Doc => Catalog.HowToExamples.All[1];
}

public sealed class HowToProgressPage : HowToDocPage
{
    public override string Name => "howto-progress";
    public override string Category => "progress";
    protected override Catalog.HowToExamples.Doc Doc => Catalog.HowToExamples.All[2];
}

public sealed class HowToLivePage : HowToDocPage
{
    public override string Name => "howto-live";
    public override string Category => "live";
    protected override Catalog.HowToExamples.Doc Doc => Catalog.HowToExamples.All[3];
}

public sealed class HowToChartPage : HowToDocPage
{
    public override string Name => "howto-chart";
    public override string Category => "charts";
    protected override Catalog.HowToExamples.Doc Doc => Catalog.HowToExamples.All[4];
}

public sealed class HowToThemePage : HowToDocPage
{
    public override string Name => "howto-theme";
    public override string Category => "theming";
    protected override Catalog.HowToExamples.Doc Doc => Catalog.HowToExamples.All[5];
}

public sealed class HowToLayoutPage : HowToDocPage
{
    public override string Name => "howto-layout";
    public override string Category => "layout";
    protected override Catalog.HowToExamples.Doc Doc => Catalog.HowToExamples.All[6];
}
