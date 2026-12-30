using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>What gets which color in the languages of the library. Every part is written as [k:word], [s:text] and so on.</summary>
public class CodeLanguageTests
{
    /// <summary>The code with a sign for the color of every part. Normal text has none.</summary>
    private static string Parts(string language, string code)
    {
        var colors = new Dictionary<UiColor, string>();
        using var scope = ThemeManager.Use(UiThemes.Aurora);
        // One known word of C# for every color.
        Learn("k", "return x", "return");
        Learn("s", "\"a\"", "a");
        Learn("c", "// a", "a");
        Learn("n", "x = 5", "5");
        Learn("t", "class Abc", "Abc");
        Learn("f", "x = call()", "call");
        var text = new System.Text.StringBuilder();
        UiColor plain = ThemeManager.Current.Text;
        ScreenBuffer cells = Draw(language, code);
        for (int y = 0; y < cells.Height; y++)
        {
            string open = "";
            for (int x = 0; x < cells.Width; x++)
            {
                Cell cell = cells.ReadCell(x, y);
                if (cell.Rune.Value is 0 or ' ') cell.Style = default;
                string part = cell.Rune.Value is 0 or ' ' ? open : cell.Style.Foreground == plain ? "" : colors.GetValueOrDefault(cell.Style.Foreground, "o");
                if (part != open) text.Append(open.Length > 0 ? "]" : "").Append(part.Length > 0 ? $"[{part}:" : "");
                open = part;
                text.Append(cell.Rune.Value == 0 ? " " : cell.Rune.ToString());
            }

            while (text.Length > 0 && text[^1] == ' ') text.Length--;
            if (open.Length > 0) text.Append(']');
            text.Append('\n');
        }

        return text.ToString().TrimEnd('\n').Replace(" ]", "] ");

        void Learn(string sign, string sample, string word)
        {
            ScreenBuffer row = Draw("csharp", sample);
            colors[row.ReadCell(sample.IndexOf(word, StringComparison.Ordinal), 0).Style.Foreground] = sign;
        }

        static ScreenBuffer Draw(string language, string code)
        {
            CodeBlock block = new CodeBlock(code, language).Style(CodeStyles.Plain);
            var cells = ScreenBuffer.Create(100, block.Measure(100).Height);
            block.RenderComponent(cells, 0, 0, cells.Width, cells.Height);
            return cells;
        }
    }

    [Theory]
    [InlineData("java", "final int x = 5; // a", "[k:final] [t:int] x = [n:5]; [c:// a]")]
    [InlineData("kotlin", "fun main() = \"a\"", "[k:fun] [f:main]() = [s:\"a\"]")]
    [InlineData("swift", "guard let x = y", "[k:guard let] x = y")]
    [InlineData("c", "char *s = \"a\"; /* b */", "[t:char] *s = [s:\"a\"]; [c:/* b */]")]
    [InlineData("cpp", "virtual void run();", "[k:virtual] [t:void] [f:run]();")]
    [InlineData("php", "echo 'a'; # b", "[k:echo] [s:'a']; [c:# b]")]
    [InlineData("ruby", "def add # a", "[k:def] add [c:# a]")]
    [InlineData("lua", "local x = 5 -- a", "[k:local] x = [n:5] [c:-- a]")]
    [InlineData("lua", "--[[ a\nb]] return", "[c:--[[ a]\n[c:b]]] [k:return]")]
    [InlineData("fsharp", "let x = 5 (* a *)", "[k:let] x = [n:5] [c:(* a *)]")]
    [InlineData("vb", "RETURN 5 ' a", "[k:RETURN] [n:5] [c:' a]")]
    [InlineData("toml", "# a\nport = 80", "[c:# a]\n[o:port] [c:=] [n:80]")]
    [InlineData("ini", "; a\nname = x;y ; b", "[c:; a]\n[o:name] [c:=] [s:x;y] [c:; b]")]
    [InlineData("dockerfile", "FROM a AS b\nRUN x \\\n  y # c", "[k:FROM] a [k:AS] b\n[k:RUN] [f:x] [c:\\]\n  y [c:# c]")]
    [InlineData("css", "a { color: #fff } /* b */", "[k:a] [c:{] [o:color][c::] [n:#fff] [c:} /* b */]")]
    public void The_parts_of_a_language_have_colors(string language, string code, string parts)
    {
        // Names of values share their color with other parts in some themes, so "o" stands for every other color.
        string shown = Parts(language, code).Replace("[f:port]", "[o:port]").Replace("[f:name]", "[o:name]").Replace("[f:color]", "[o:color]");
        Assert.Equal(parts, shown);
    }

    [Theory]
    [InlineData("Main.java", "java")]
    [InlineData("app.kt", "kotlin")]
    [InlineData("x.h", "c")]
    [InlineData("x.hpp", "cpp")]
    [InlineData("site.scss", "css")]
    [InlineData("Cargo.toml", "toml")]
    [InlineData("Dockerfile", "dockerfile")]
    [InlineData(".editorconfig", "ini")]
    [InlineData("a.rb", "ruby")]
    public void A_file_name_says_the_language(string file, string language) =>
        Assert.Same(CodeLanguage.Find(language), CodeLanguage.Find(file));

    [Theory]
    [InlineData("csharp", true)]
    [InlineData("Program.cs", true)]
    [InlineData("Dockerfile", true)]
    [InlineData("plain", false)]
    [InlineData("notes.txt", false)]
    [InlineData("README", false)]
    [InlineData("", false)]
    public void A_program_can_ask_for_a_language(string name, bool has) => Assert.Equal(has, CodeLanguages.Has(name));

    [Fact]
    public void Every_language_has_one_name_in_the_list()
    {
        Assert.Equal(CodeLanguages.All.Count, CodeLanguages.All.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.Contains("java", CodeLanguages.All);
        foreach (string name in CodeLanguages.All.Where(name => name != "plain")) Assert.NotSame(CodeLanguage.Kind.Plain, CodeLanguage.Find(name));
    }

    [Fact]
    public void A_style_sheet_in_a_page_has_its_own_colors() =>
        Assert.Contains("[n:#fff]", Parts("html", "<style>a { color: #fff }</style>"));
}
