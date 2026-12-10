namespace Consolette.Tests;

public class TextPathTests
{
    private const string Long = "/home/ann/projects/shop/src/Payments/Checkout.cs";

    [Theory]
    [InlineData(80, "/home/ann/projects/shop/src/Payments/Checkout.cs")]
    [InlineData(47, "/home/…/projects/shop/src/Payments/Checkout.cs")]
    [InlineData(34, "/home/…/src/Payments/Checkout.cs")]
    [InlineData(20, "/home/…/Checkout.cs")]
    [InlineData(14, "/…/Checkout.cs")]
    [InlineData(13, "…/Checkout.cs")]
    [InlineData(12, "Checkout.cs")]
    [InlineData(11, "Checkout.cs")]
    [InlineData(9, "Chec…t.cs")]
    public void Folders_in_the_middle_go_first(int width, string expected) => Shown.Is(expected, new TextPath(Long), width);

    [Theory]
    [InlineData(@"C:\Users\ann\Desktop\x.txt", 18, @"C:\Users\…\x.txt")]
    [InlineData(@"\\server\share\x.txt", 60, @"\\server\share\x.txt")]
    [InlineData("https://a.example/shop/orders/7", 24, "https://a.example/…/7")]
    [InlineData("a/b/", 60, "a/b/")]
    [InlineData("/", 60, "/")]
    [InlineData("name", 60, "name")]
    [InlineData("/long/漢字のフォルダ/ファイル.txt", 22, "/long/…/ファイル.txt")]
    [InlineData("", 60, "(no data)")]
    [InlineData("  ", 60, "(no data)")]
    public void Every_kind_of_path(string path, int width, string expected) => Shown.Is(expected, new TextPath(path), width);

    [Fact]
    public void Line_and_separator() => Shown.Is("src → Cart.cs:42", new TextPath("src/Cart.cs").Line(42).Separator(" → "));

    [Fact]
    public void Home_is_a_short_sign()
    {
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (home.Length < 2) return;
        Shown.Is("~" + Path.DirectorySeparatorChar + "a.txt", new TextPath(Path.Combine(home, "a.txt")).Home());
        Shown.Is(home + "x", new TextPath(home + "x").Home(), 200); // another folder that only starts the same
    }

    [Fact]
    public void Link_is_only_there_when_it_was_asked_for()
    {
        Assert.DoesNotContain("https://a.b/c\u001b\\", new TextPath("https://a.b/c").ToAnsi(60));
        Assert.Contains("\u001b]8;", new TextPath("https://a.b/c").Link().ToAnsi(60));
    }

    [Fact]
    public void Stairs_have_one_step_for_every_folder() => Shown.Is("""
        src
        ╰─ Payments
           ╰─ Bank.cs
        """, new TextPath("src/Payments/Bank.cs").Style(PathStyles.Stairs));

    [Fact]
    public void Every_look_is_different() => Shown.Presets<PathStyle>(typeof(PathStyles), style => new TextPath(Long).Style(style));
}
