using System.Text;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>Every letter can be read on its background, in every look and every theme.</summary>
public class CodeColorTests
{
    private const string Before = "public double Total()\n{\n    return items.Sum(i => i.Price); // all\n}";
    private const string After = "public decimal Total(string? coupon)\n{\n    return coupon is null ? 1 : 0.9m; // \"some\"\n}";

    private static IEnumerable<UiComponent> Looks()
    {
        foreach (CodeStyle style in CodeStyles.All) yield return new CodeBlock(After, "csharp").Title("A.cs").Highlight(3).Style(style);
        foreach (DiffStyle style in DiffStyles.All)
        {
            yield return DiffView.Of(Before, After).Title("A.cs").Style(style);
            yield return DiffView.Of(Before, After).Language("csharp").Style(style);
        }

        foreach (JsonStyle style in JsonStyles.All) yield return JsonView.From("""{"a":1,"b":[true,null,"x"],"c":{"d":"text"}}""").Style(style);
        foreach (ObjectStyle style in ObjectStyles.All) yield return new ObjectView(new { Id = 1, Day = DayOfWeek.Friday, Name = "Ann" }).Style(style);
        foreach (ExceptionStyle style in ExceptionStyles.All) yield return new ExceptionView(new InvalidOperationException("No.", new IOException("Full."))).Style(style);
        foreach (MarkdownStyle style in MarkdownStyles.All) yield return new Markdown("# A\n\n## B\n\ntext `code` [link](http://a.b)\n\n> quote\n\n|a|\n|-|\n|b|\n\n```cs\nvar x = 1;\n```").Style(style);
        foreach (PathStyle style in PathStyles.All) yield return new TextPath("/home/ann/shop/src/a.cs").Line(4).Style(style);
    }

    [Fact]
    public void Every_letter_can_be_read_in_every_theme()
    {
        var weak = new SortedSet<string>();
        foreach ((string name, UiTheme theme) in ThemeNames.All)
        {
            using var scope = ThemeManager.Use(theme);
            if (theme.Background.Kind != ColorKind.Rgb) continue; // the terminal chooses the colors
            double least = Math.Min(3, UiTheme.Contrast(theme.Muted, theme.Background) * 0.8);
            foreach (UiComponent look in Looks())
            {
                var buffer = ScreenBuffer.Create(80, look.Measure(80).Height);
                look.RenderComponent(buffer, 0, 0, buffer.Width, buffer.Height);
                for (int y = 0; y < buffer.Height; y++)
                {
                    for (int x = 0; x < buffer.Width; x++)
                    {
                        Cell cell = buffer.ReadCell(x, y);
                        if (!Rune.IsLetterOrDigit(cell.Rune) || cell.Style.Foreground.Kind != ColorKind.Rgb) continue;
                        UiColor back = cell.Style.Background.Kind == ColorKind.Rgb ? cell.Style.Background : theme.Background;
                        double contrast = UiTheme.Contrast(cell.Style.Foreground, back);
                        if (contrast < least) weak.Add($"{name}: {look.GetType().Name} {contrast:0.0} at '{Shown.Row(buffer, y).Trim()}'");
                    }
                }
            }
        }

        Assert.True(weak.Count == 0, string.Join('\n', weak.Take(30)));
    }
}
