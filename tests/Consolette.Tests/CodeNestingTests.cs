namespace Consolette.Tests;

/// <summary>
/// A container asks a component how wide it wants to be and then gives it exactly that width. So a component must look
/// the same in the width that it asked for.
/// </summary>
public class CodeNestingTests
{
    private sealed class Traced(string message, string trace, Exception? cause = null) : Exception(message, cause)
    {
        public override string StackTrace => trace;
    }

    public static IEnumerable<(string Name, UiComponent Component)> All()
    {
        string[] codes = ["x", "int a = 1;", "if (a)\n    b();", "return first + second + third + fourth + fifth + sixth + seventh + eighth;\nx"];
        foreach (CodeStyle style in CodeStyles.All)
            foreach (string code in codes)
            {
                yield return ($"code {code.Length} {style}", new CodeBlock(code, "csharp").Style(style));
                yield return ($"code with all {code.Length} {style}", new CodeBlock(code, "csharp").Style(style).Title("A.cs").LineNumbers().Highlight(1).Note(1, 1, "why?"));
            }

        string[] data = ["1", "[]", "[1]", """{"a":1}""", """{"a":{"b":[{"c":1},{"d":"a text that is a bit longer than the others, so it needs two rows"}]}}""", "{"];
        foreach (JsonStyle style in JsonStyles.All)
            foreach (string json in data) yield return ($"json {json} {style}", JsonView.From(json).Style(style));

        foreach (ObjectStyle style in ObjectStyles.All)
            foreach (object? value in new object?[] { null, 1, new { A = 1 }, new { Name = "Ann", Place = new { X = 1, Y = new[] { 1, 2 } } } })
                yield return ($"object {value} {style}", new ObjectView(value).Style(style));

        foreach (DiffStyle style in DiffStyles.All)
        {
            yield return ($"diff small {style}", DiffView.Of("a", "b").Style(style));
            yield return ($"diff {style}", DiffView.Of("one\ntwo\nthree is a long line with many words in it\nfour", "one\ntwo!\nthree is a long line with more words in it\nfour").Title("a.txt").Style(style));
        }

        foreach (ExceptionStyle style in ExceptionStyles.All)
        {
            yield return ($"error small {style}", new ExceptionView(new Traced("No.", "")).Style(style));
            yield return ($"error {style}", new ExceptionView(new Traced("It is not there.", "at A.B.C(Int32 number, String text) in /home/ann/src/B.cs:line 7\n at System.X.Y()", new Traced("Why?", "at A.D.E()"))).Style(style));
        }

        foreach (MarkdownStyle style in MarkdownStyles.All)
        {
            yield return ($"markdown small {style}", new Markdown("a").Style(style));
            yield return ($"markdown {style}", new Markdown("# Title\n\ntext\n\n- a\n  - b\n\n> [!NOTE]\n> c\n\n|a|b|\n|-|-|\n|1|2|\n\n```cs\nvar x = 1;\n```\n\n> quote").Style(style));
        }

        foreach (PathStyle style in PathStyles.All)
            foreach (string path in new[] { "a", "/a/b", "/home/ann/shop/src/Payments/Checkout.cs" }) yield return ($"path {path} {style}", new TextPath(path).Line(3).Style(style));
    }

    [Fact]
    public void A_component_looks_the_same_in_the_width_it_asked_for()
    {
        var wrong = new List<string>();
        foreach ((string name, UiComponent component) in All())
        {
            foreach (int width in new[] { 100, 60, 30, 12 })
            {
                int wanted = component.Measure(width).Width;
                string first = Shown.Text(component, width), second = Shown.Text(component, Math.Max(1, wanted));
                if (first != second) wrong.Add($"{name} at {width}, wants {wanted}\n{first}\n--- but gets\n{second}\n");
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} times:\n" + string.Join('\n', wrong.Take(400).Select(w => w)));
    }
}
