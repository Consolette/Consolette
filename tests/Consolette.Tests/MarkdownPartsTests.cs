namespace Consolette.Tests;

/// <summary>Flow charts, pictures and the table of contents of a Markdown text.</summary>
public sealed class MarkdownPartsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("consolette-md").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>A small BMP file: 24 bits, 4 × 4, all of one color.</summary>
    private void Save(string name)
    {
        var bytes = new byte[54 + 48];
        (bytes[0], bytes[1], bytes[2], bytes[10], bytes[14], bytes[18], bytes[22], bytes[26], bytes[28]) = ((byte)'B', (byte)'M', 102, 54, 40, 4, 4, 1, 24);
        Array.Fill(bytes, (byte)200, 54, 48);
        string path = Path.Combine(_folder, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
    }

    [Fact]
    public void A_flow_chart_of_mermaid_is_drawn() => Shown.Is("""
        ╭──────╮        ╭──────╮
        │ Code ├── ok ─▶│ Live │
        ╰──────╯        ╰──────╯
        """, new Markdown("```mermaid\nflowchart LR\nCode -->|ok| Live\n```"));

    [Fact]
    public void A_chart_that_grows_does_not_become_code_again()
    {
        const string all = "```mermaid\nflowchart LR\nCode -->|ok| Live\nLive --> Rest\n```\n";
        bool drawn = false;
        for (int length = 1; length <= all.Length; length++)
        {
            string shown = new Markdown(all[..length]).ToText(60);
            if (drawn) Assert.DoesNotContain("--", shown);
            drawn |= shown.Contains('╭');
        }

        Assert.True(drawn);
    }

    [Fact]
    public void Other_diagrams_stay_code()
    {
        string text = new Markdown("```mermaid\nsequenceDiagram\nAnn->>Evan: Hello\n```").ToText(60);
        Assert.Contains("sequenceDiagram", text);
        Assert.Contains("Ann->>Evan: Hello", text);
    }

    [Fact]
    public void Contents_is_a_tree_of_the_headings()
    {
        var text = new Markdown("# Shop\n## Start\n### Fast\n#### Deep\n## `End` of *it*\n```\n# no heading\n```");
        Shown.Is("""
            Shop
            ├─ Start
            │  ╰─ Fast
            ╰─ End of it
            """, text.Contents());
        Assert.Contains("Deep", text.Contents(4).ToText(40));
        Assert.DoesNotContain("Start", text.Contents(1).ToText(40));
        Shown.Is("", new Markdown("only text").Contents());
    }

    [Fact]
    public void Levels_that_are_missing_do_no_harm() => Shown.Is("""
        Deep
        Top
        ╰─ Under
        """, new Markdown("### Deep\n# Top\n### Under").Contents());

    [Fact]
    public void A_local_picture_is_drawn_with_its_text_below()
    {
        Save("img/a b.bmp");
        File.WriteAllText(Path.Combine(_folder, "README.md"), "Before\n\n![A square](img/a%20b.bmp)\n\nAfter");
        string[] rows = Markdown.FromFile(Path.Combine(_folder, "README.md")).ToText(40).TrimEnd().Split('\n');
        Assert.True(rows.Length > 6, string.Join('\n', rows));
        Assert.Contains("A square", rows);
        Assert.DoesNotContain("[image", string.Join('\n', rows));
        Assert.Equal("After", rows[^1]);
    }

    [Theory]
    [InlineData("https://example.com/a.bmp")]
    [InlineData("file:///a.bmp")]
    [InlineData("//server/share/a.bmp")]
    [InlineData("%2F%2Fserver/share/a.bmp")]
    [InlineData("\\\\server\\a.bmp")]
    [InlineData("missing.bmp")]
    [InlineData("broken.png")]
    [InlineData("a.txt")]
    public void Everything_else_stays_a_text(string address)
    {
        File.WriteAllText(Path.Combine(_folder, "broken.png"), "no picture");
        Save("a.txt");
        Shown.Is("[image: x]", new Markdown($"![x](<{address}>)").Pictures(_folder));
    }

    [Fact]
    public void Without_a_folder_no_file_is_read()
    {
        Save("a.bmp");
        Shown.Is("[image: x]", new Markdown($"![x]({_folder}/a.bmp)"));
        Shown.Is("[image: x]", new Markdown($"![x]({_folder}/a.bmp)").Pictures(_folder));
    }

    [Fact]
    public void A_picture_inside_a_sentence_stays_a_text()
    {
        Save("a.bmp");
        Shown.Is("See [image: x] here", new Markdown("See ![x](a.bmp) here").Pictures(_folder));
    }
}
