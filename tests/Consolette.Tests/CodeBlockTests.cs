namespace Consolette.Tests;

public class CodeBlockTests
{
    private const string Code = "int a = 1;\nint b = 2;\nreturn a + b;";

    [Fact]
    public void In_a_pipe_code_without_a_frame_keeps_its_lines()
    {
        string line = "var names = new[] { " + string.Join(", ", Enumerable.Repeat("\"name …\"", 20)) + " };", code = $"// one\n{line}\n";
        Assert.Equal(code, UI.Capture(() => UI.Print(new CodeBlock(code, "csharp").Style(CodeStyles.Plain))));
        Assert.Equal($"1 │ // one\n2 │ {line}\n", UI.Capture(() => UI.Print(new CodeBlock(code, "csharp").Style(CodeStyles.Numbered))));
        Assert.Equal($"Names\n// one\n{line}\n", UI.Capture(() => UI.Print(new CodeBlock(code, "csharp").Style(CodeStyles.Plain).Title("Names"))));
        // A frame is a picture, and Shorten() is what somebody wants.
        Assert.Contains("↪", UI.Capture(() => UI.Code(code, "csharp")));
        Assert.All(UI.Capture(() => UI.Print(new CodeBlock(code, "csharp").Style(CodeStyles.Plain).Shorten())).Split('\n'), row => Assert.InRange(row.Length, 0, 80));
    }


    [Fact]
    public void Shows_code_in_a_pane() => Shown.Is("""
        ╭─ Sum.cs ──────╮
        │ int a = 1;    │
        │ int b = 2;    │
        │ return a + b; │
        ╰───────────────╯
        """, new CodeBlock(Code, "csharp").Title("Sum.cs"));

    [Fact]
    public void Marks_lines_by_the_number_that_is_shown() => Shown.Is("""
           9 │ int a = 1;
        ▌ 10 │ int b = 2;
          11 │ return a + b;
        """, new CodeBlock(Code, "csharp").Style(CodeStyles.Numbered).From(9).Highlight(10));

    [Fact]
    public void A_note_points_at_its_column() => Shown.Is("""
        1 │ int a = 1;
        2 │ int b = 2;
          │     ▲ never used
        3 │ return a + b;
        """, new CodeBlock(Code, "csharp").Style(CodeStyles.Numbered).Note(2, 5, "never used"));

    [Fact]
    public void Long_lines_go_on_below_their_start() => Shown.Is("""
        if (x)
            return first + second + third +
            ↪ fourth;
        """, new CodeBlock("if (x)\n    return first + second + third + fourth;", "csharp").Style(CodeStyles.Plain), 40);

    [Fact]
    public void A_narrow_window_has_smaller_steps() => Shown.Is("""
        if (x)
          return first +
          ↪ second;
        """, new CodeBlock("if (x)\n    return first + second;", "csharp").Style(CodeStyles.Plain), 18);

    [Fact]
    public void Cut_ends_a_long_line() => Shown.Is("""
        return first +…
        """, new CodeBlock("return first + second;", "csharp").Style(CodeStyles.Plain).Shorten(), 15);

    [Fact]
    public void Only_keeps_the_real_numbers() => Shown.Is("""
        2 │ int b = 2;
        3 │ return a + b;
        """, new CodeBlock(Code, "csharp").Style(CodeStyles.Numbered).Only(2, 99));

    [Fact]
    public void No_code_says_so() => Shown.Is("(no data)", new CodeBlock("", "csharp").Style(CodeStyles.Plain));

    [Fact]
    public void Wide_characters_keep_the_frame_straight() => Shown.Is("""
        ╭─────────────────╮
        │ var 語 = "🚀é"; │
        │ // ok           │
        ╰─────────────────╯
        """, new CodeBlock("var 語 = \"🚀é\";\n// ok", "csharp"));

    [Fact]
    public void Colors_say_what_a_word_is()
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora);
        UiColor Of(string code, string language, int column) => Buffer(new CodeBlock(code, language).Style(CodeStyles.Plain)).ReadCell(column, 0).Style.Foreground;
        UiColor keyword = Of("return x;", "csharp", 0), text = Of("\"x\"", "csharp", 1), number = Of("42", "csharp", 0), comment = Of("// x", "csharp", 3);
        Assert.Equal(4, new[] { keyword, text, number, comment }.Distinct().Count());

        // The same meaning has the same color in every language.
        Assert.Equal(keyword, Of("SELECT 1", "sql", 0));
        Assert.Equal(keyword, Of("def f():", "python", 0));
        Assert.Equal(comment, Of("# x", "yaml", 2));
        Assert.Equal(comment, Of("-- x", "sql", 3));
        Assert.Equal(text, Of("'x'", "python", 1));
        Assert.Equal(number, Of("42", "json", 0));
        Assert.Equal(comment, Of("<!-- x -->", "xml", 5));
    }

    [Fact]
    public void A_sign_in_a_string_starts_no_comment()
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora);
        var buffer = Buffer(new CodeBlock("var a = \"// no\"; // yes", "csharp").Style(CodeStyles.Plain));
        Assert.Equal(buffer.ReadCell(8, 0).Style.Foreground, buffer.ReadCell(12, 0).Style.Foreground);
        Assert.NotEqual(buffer.ReadCell(12, 0).Style.Foreground, buffer.ReadCell(20, 0).Style.Foreground);
    }

    [Theory]
    [InlineData("csharp")]
    [InlineData(".cs")]
    [InlineData("Program.cs")]
    [InlineData("C#")]
    [InlineData("csharp title=\"x\"")]
    public void A_language_has_many_names(string name)
    {
        using var scope = ThemeManager.Use(UiThemes.Aurora);
        Assert.Equal(Shown.Cells(new CodeBlock(Code, "csharp").Style(CodeStyles.Plain)), Shown.Cells(new CodeBlock(Code, name).Style(CodeStyles.Plain)));
    }

    [Fact]
    public void Stands_in_other_components() => Shown.Is("""
        ╭─ Outside ────────────────╮
        │ 1 │ int a = 1;     A tip │
        │ 2 │ int b = 2;           │
        │ 3 │ return a + b;        │
        ╰──────────────────────────╯
        """, new Pane(new Columns(new CodeBlock(Code, "csharp").Style(CodeStyles.Numbered), UI.Line("A tip"))).Title("Outside"));

    [Fact]
    public void Every_look_is_different() => Shown.Presets<CodeStyle>(typeof(CodeStyles), style => new CodeBlock(Code, "csharp").Title("Sum.cs").Style(style));

    private static Rendering.ScreenBuffer Buffer(UiComponent component)
    {
        var buffer = Rendering.ScreenBuffer.Create(60, component.Measure(60).Height);
        component.RenderComponent(buffer, 0, 0, buffer.Width, buffer.Height);
        return buffer;
    }
}
