using Consolette.Rendering;
using Consolette.Style;
using Consolette.Text;
using Consolette.Theming;

namespace Consolette.Showcase;

/// <summary>
/// Batch 3 page: styled text, wrapping, alignment and spacing.
/// Demonstrates the text/layout primitives of the library.
/// </summary>
public sealed class TextAndLayoutPage : ShowcasePage
{
    public override string Name => "text";
    public override string Title => "Text & layout";
    public override string Description => "Styled runs, wrapping, alignment, spacing";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        UiTheme t = ThemeManager.Current;
        int width = buffer.Width;
        int col = 2;
        int row = 1;

        // Section: heading + description
        buffer.WriteText(col, row++, Title, t.HeadingStyle);
        row++;

        buffer.WriteText(col, row, "Styled text — one accent, semantic colors, no rainbow.", t.MutedStyle);
        row++;
        row++;

        // Section: alignment demo
        buffer.WriteText(col, row++, "alignment", t.HeadingStyle);
        row++;
        int blockWidth = Math.Min(60, width - col - 2);
        foreach (var (label, align) in new[]
                 {
                     ("left", TextAlignment.Left),
                     ("center", TextAlignment.Center),
                     ("right", TextAlignment.Right),
                 })
        {
            StyledText.WritePadded(buffer, col, row++, "aligned " + label, t.TextStyle, blockWidth, align);
        }

        row++;

        // Section: wrapping with wide characters and long words
        buffer.WriteText(col, row++, "wrapping", t.HeadingStyle);
        row++;
        string longText =
            "The quick brown fox jumps over the lazy dog. 日本語のテキストも正しく折り返されます。" +
            "\n" +
            "Supercalifragilisticexpialidocious is a very long word that must be hard-broken when it does not fit.";
        row += StyledText.WriteWrapped(buffer, col, row, [StyledText.Run(longText, t.TextStyle)], blockWidth);

        row++;

        // Section: spacing — aligned columns like the design guide prescribes
        buffer.WriteText(col, row++, "spacing", t.HeadingStyle);
        row++;
        buffer.WriteText(col, row, "SERVICE", t.MutedStyle);
        buffer.WriteText(col + 18, row, "STATUS", t.MutedStyle);
        buffer.WriteText(col + 34, row, "VERSION", t.MutedStyle);
        row++;
        buffer.WriteText(col, row, new string('-', Math.Min(48, blockWidth)), t.MutedStyle);
        row++;
        (string svc, UiColor status, string ver)[] data =
        [
            ("api-gateway", t.Success, "2.14.0"),
            ("worker-pool", t.Success, "2.14.0"),
            ("legacy-sync", t.Warning, "1.9.2"),
        ];
        foreach (var (svc, status, ver) in data)
        {
            buffer.WriteText(col, row, svc, t.TextStyle);
            buffer.WriteText(col + 18, row, "● " + (status.Equals(t.Success) ? "running" : status.Equals(t.Warning) ? "degraded" : "stopped"), UiStyle.Plain.WithForeground(status));
            buffer.WriteText(col + 34, row, ver, t.MutedStyle);
            row++;
        }
    }
}