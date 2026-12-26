using System.Text;
using System.Xml.Linq;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Emoji names, SVG and files, recordings, and the tools for testing a program.</summary>
public sealed class ExportTests
{
    // ------------------------------------------------------------------ emoji

    [Fact]
    public void Names_become_pictures_and_everything_else_stays()
    {
        Assert.Equal("🚀 ready ✅", UI.Markup(":rocket: ready :check:").ToText());
        Assert.Equal("🚀🚀", UI.Markup(":rocket::rocket:").ToText());
        Assert.Equal("👍", UI.Markup("<b>:thumbs_up:</>").ToText());
        foreach (string same in new[] { "12:30:45", "at 9:30: go", ":no_such_name:", "a:rocket:b", "https://example.com:80/x", "std::vector", ":", "::", ":rocket", "key: value: more", "{a:b}" })
            Assert.Equal(same, UI.Markup(same).ToText());
        Assert.Equal(":rocket: is 🚀", UI.Markup("\\:rocket: is :rocket:").ToText());
        // A normal text has no names, and a value that is put into a markup is never changed.
        Assert.Equal(":rocket:", new Pane().Border(false).Add(":rocket:").ToText());
        string value = ":rocket:", half = "rocket";
        Assert.Equal(":rocket: 🚀 :rocket:", UI.Markup($"{value} :rocket: :{half}:").ToText());
    }

    [Fact]
    public void Emoji_can_be_switched_off()
    {
        try
        {
            UI.Emoji = false;
            Assert.Equal(":rocket: \\:rocket:", UI.Markup(":rocket: \\:rocket:").ToText());
        }
        finally
        {
            UI.Emoji = true;
        }
    }

    [Fact]
    public void Every_name_can_be_found_and_is_one_or_two_columns_wide()
    {
        Assert.InRange(Emoji.All.Count, 300, 700);
        foreach ((string name, string picture) in Emoji.All)
        {
            Assert.Equal(name.ToLowerInvariant(), name);
            Assert.Equal(picture, Emoji.Find(name));
            Assert.Equal(picture, Emoji.Find($":{name}:"));
            Assert.Equal(picture, UI.Markup(":" + name + ":").ToText());
            Assert.Equal(1, new System.Globalization.StringInfo(picture).LengthInTextElements);
            Assert.InRange(CharacterWidth.Width(picture), 1, 2);
        }

        Assert.Null(Emoji.Find("no_such_name"));
        Assert.Equal("ready 🚀 at 12:30:45", Emoji.Replace("ready :rocket: at 12:30:45"));
    }

    /// <summary>The older pictures are two columns wide like the others; signs that are text are not.</summary>
    [Theory]
    [InlineData("⭐", 2)]
    [InlineData("✅", 2)]
    [InlineData("❌", 2)]
    [InlineData("⚡", 2)]
    [InlineData("☕", 2)]
    [InlineData("⌛", 2)]
    [InlineData("🚀", 2)]
    [InlineData("✓", 1)]
    [InlineData("✗", 1)]
    [InlineData("★", 1)]
    [InlineData("●", 1)]
    [InlineData("→", 1)]
    [InlineData("☰", 1)]
    public void Width_of_older_pictures(string text, int columns) => Assert.Equal(columns, CharacterWidth.Width(text));

    [Fact]
    public void A_wide_character_in_one_column_is_a_dot()
    {
        Assert.Equal("…\n…", UI.Line("語語").ToText(1));
        Assert.Equal((1, 3), UI.Line("a語b").Measure(1));
    }

    // ------------------------------------------------------------------ files

    [Fact]
    public void An_svg_is_correct_xml_with_links_and_nothing_can_break_out()
    {
        UiComponent component = new Pane(UI.Markup("<link=https://example.com?a=1&b=2>open</> <b>a < b</> \"q\" <red>👍</>")).Title("T & U");
        XDocument svg = XDocument.Parse(component.ToSvg(40, "</title><script>alert(1)</script>"));
        XNamespace ns = "http://www.w3.org/2000/svg";
        Assert.Empty(svg.Descendants(ns + "script"));
        Assert.Equal("</title><script>alert(1)</script>", svg.Root!.Element(ns + "title")!.Value);
        Assert.Equal("https://example.com?a=1&b=2", svg.Descendants(ns + "a").Single().Attribute("href")!.Value);
        string[] texts = [.. svg.Descendants(ns + "text").Select(t => t.Value)];
        Assert.Contains("T & U", texts);
        Assert.Contains("a < b", texts);
        Assert.Contains("👍", texts);
        XElement wide = svg.Descendants(ns + "text").Single(t => t.Value == "👍");
        Assert.Equal("18", wide.Attribute("textLength")!.Value);

        // Only web addresses are links, and characters that XML does not know are gone.
        Assert.DoesNotContain("<a ", UI.Line("a ").Link("x", "javascript:alert(1)").ToSvg());
        XDocument.Parse(UI.Line("bell \a zero \0 end").ToSvg());
        XDocument.Parse(new Stack().ToSvg());
    }

    [Fact]
    public void An_svg_draws_every_glyph_of_the_looks()
    {
        foreach (PaneStyle style in PaneStyles.All) XDocument.Parse(new Pane("text").Title("Title").Style(style).ToSvg(30));
        foreach (PixelStyle style in PixelStyles.All) XDocument.Parse(new Canvas(20, 20).Circle(9, 9, 8, Gradient.Ocean).Style(style).ToSvg(30));
        foreach (TableStyle style in TableStyles.All) XDocument.Parse(new Table("a", "b").Row("1", "2").Style(style).ToSvg(30));
        // A line is one stroke and not one for each character.
        Assert.True(new Pane("text").Width(100).ToSvg(100).Length < 2200);
    }

    [Fact]
    public void Save_goes_by_the_ending_of_the_file()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"consolette-{Guid.NewGuid():N}");
        var pane = new Pane(UI.Markup("<b>ok</> ```"));
        try
        {
            string Saved(string name, string? title = null)
            {
                string path = Path.Combine(folder, "new", name);
                pane.Save(path, 30, title);
                byte[] bytes = File.ReadAllBytes(path);
                Assert.NotEqual(0xEF, bytes[0]); // no byte order mark
                return Encoding.UTF8.GetString(bytes);
            }

            Assert.Equal(pane.ToText(30) + "\n", Saved("a.txt"));
            Assert.Equal(pane.ToAnsi(30) + "\n", Saved("a.ansi"));
            Assert.Equal(pane.ToSvg(30, "My report"), Saved("a.svg", "My report"));
            Assert.Equal($"## My report\n\n````text\n{pane.ToText(30)}\n````\n", Saved("a.md", "My report"));
            string page = Saved("a.HTML", "a < b");
            Assert.StartsWith("<!DOCTYPE html>", page);
            Assert.Contains("<title>a &lt; b</title>", page);
            Assert.Contains(pane.ToHtml(30), page);
            string message = Assert.Throws<ArgumentException>(() => pane.Save(Path.Combine(folder, "a.pdf"))).Message;
            Assert.Contains("\".pdf\"", message);
            Assert.Contains(".svg", message);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    // ------------------------------------------------------------------ recordings

    [Fact]
    public void A_recording_has_everything_a_program_writes()
    {
        TextWriter before = Console.Out;
        Recording shown = UI.Record(() =>
        {
            UI.Say($"<b>one</>");
            Console.WriteLine("two");
            Console.Write('t');
            Console.Write("hree\n");
            UI.Print(new Pane("four"));
        }, 30);
        Assert.Same(before, Console.Out);
        Assert.Equal("""
            one
            two
            three
            ╭──────╮
            │ four │
            ╰──────╯
            """, shown.Text);
        Assert.Equal((30, 6), (shown.Width, shown.Height));
        Assert.True(shown.Contains("four"));
        Assert.Contains("\x1b[0;1;", shown.ToAnsi());
        Assert.Contains(">two</text>", shown.ToSvg());
        // It is a component like every other.
        Assert.Equal("╭─────╮\n│ one │", string.Join('\n', new Pane(UI.Record(() => UI.Say("one"), 5)).ToText(40).Split('\n')[..2]));
    }

    [Fact]
    public void A_recording_can_be_as_long_as_it_likes_and_stops_after_an_exception()
    {
        Assert.Equal(500, UI.Record(() => { for (int i = 0; i < 500; i++) UI.Say($"row {i}"); }).Height);
        TextWriter before = Console.Out;
        Assert.Throws<InvalidOperationException>(() => UI.Record((Action)(() => throw new InvalidOperationException("no"))));
        Assert.Same(before, Console.Out);
        Assert.Equal("outer inner", UI.Record(() => Console.Write("outer " + UI.Record(() => Console.Write("inner")).Text)).Text);
    }

    [Fact]
    public async Task Recordings_at_the_same_time_do_not_mix()
    {
        string[] texts = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() => UI.Record(() =>
        {
            for (int row = 0; row < 50; row++)
            {
                Console.WriteLine($"{i}");
                if (row % 10 == 0) Thread.Sleep(1);
            }
        }).Text)));
        for (int i = 0; i < texts.Length; i++) Assert.Equal(string.Join('\n', Enumerable.Repeat($"{i}", 50)), texts[i]);
    }

    // ------------------------------------------------------------------ tests of a program

    [Fact]
    public void A_program_gets_its_keys()
    {
        string answer = "";
        var looks = new List<string>();
        Recording shown = UI.Test(() =>
        {
            answer = UI.Ask("Name");
            UI.Say($"Hello <b>{answer}</>");
        }, keys => keys.Type("Anna").Backspace(2).Look(window => looks.Add(window.Text)).See("An").Type("n").Enter().See("Hello"), width: 40, height: 10);
        Assert.Equal("Ann", answer);
        Assert.Contains("Hello Ann", shown.Text);
        Assert.Contains("An", Assert.Single(looks));
    }

    [Fact]
    public void Keys_have_their_characters()
    {
        var keys = new List<ConsoleKeyInfo>();
        UI.Test(() => UI.FullScreen(screen =>
        {
            for (int i = 0; i < 8; i++) keys.Add(screen.ReadKey());
        }), k => k.Type("aB 1").Press(ConsoleKey.C, with: ConsoleModifiers.Control).Tab().Escape().Down());
        Assert.Equal("aB 1\x03\t\x1b\0", string.Concat(keys.Select(k => k.KeyChar)));
        Assert.Equal([ConsoleKey.A, ConsoleKey.B, ConsoleKey.Spacebar, ConsoleKey.D1, ConsoleKey.C, ConsoleKey.Tab, ConsoleKey.Escape, ConsoleKey.DownArrow], keys.Select(k => k.Key));
        Assert.Equal(ConsoleModifiers.Shift, keys[1].Modifiers);
        Assert.Equal(ConsoleModifiers.Control, keys[4].Modifiers);
    }

    [Fact]
    public void Wrong_keys_are_told_with_the_screen()
    {
        string Error(Action program, Action<UiKeys> keys) => Assert.Throws<InvalidOperationException>(() => UI.Test(program, keys)).Message;

        string message = Error(() => UI.Ask("Name"), keys => keys.Type("Ann"));
        Assert.Contains("no more keys", message);
        Assert.EndsWith("The screen shows:\n\n? Name  Ann", message.ReplaceLineEndings("\n").TrimEnd());
        Assert.Contains("3 more keys", Error(() => UI.Say("done"), keys => keys.Type("abc")));
        Assert.Contains("1 more key ", Error(() => UI.Say("done"), keys => keys.Enter()));
        Assert.Contains("\"Hi\" is not on the screen", Error(() => UI.Say("Hello"), keys => keys.See("Hi")));
        // Also when the program catches every error, as an app does.
        UiCommandBase app = UI.App("tool", "").Do(() => UI.Ask("Name"));
        Assert.Contains("\"Hi\" is not on the screen", Error(() => app.Run([]), keys => keys.See("Hi").Enter()));
        Assert.Contains("no more keys", Error(() => app.Run([]), keys => keys.Type("Ann")));
        // What the test itself writes in a look is not a part of the picture.
        TextWriter console = Console.Out;
        var log = new StringWriter();
        try
        {
            Console.SetOut(log);
            Assert.Equal("Hello", UI.Test(() => UI.Say("Hello"), keys => keys.Look(_ => Console.WriteLine("from the test"))).Text);
        }
        finally
        {
            Console.SetOut(console);
        }

        Assert.Contains("from the test", log.ToString());
    }

    // ------------------------------------------------------------------ the whole window

    [Fact]
    public void A_full_screen_program_comes_and_goes()
    {
        bool stayed = false;
        Recording shown = UI.Test(() =>
        {
            UI.Say("before");
            stayed = UI.FullScreen(screen =>
            {
                Assert.Equal((30, 5), (screen.Width, screen.Height));
                int count = 0;
                do screen.Show(new Pane($"count {count++}").Title("App"));
                while (screen.ReadKey().Key != ConsoleKey.Q);
            });
            UI.Say("after");
        }, keys => keys.See("count 0").Down(2).See("count 2").Type("q"), width: 30, height: 5);
        Assert.True(stayed);
        Assert.Equal("before\nafter", shown.Text);
        Assert.Equal("""
            ╭─ App ──────────────────────╮
            │ count 2                    │
            │                            │
            │                            │
            ╰────────────────────────────╯
            """, shown.FullScreen!.Text);
    }

    [Fact]
    public void The_short_form_draws_again_after_every_key()
    {
        int drawn = 0, count = 0;
        Recording shown = UI.Test(() => UI.FullScreen(() => UI.Line($"{count} of {++drawn}"), key =>
        {
            if (key.Key == ConsoleKey.UpArrow) count++;
            return key.Key != ConsoleKey.Escape;
        }), keys => keys.Up(3).Escape());
        Assert.Equal("3 of 4", shown.FullScreen!.Text);
    }

    [Fact]
    public void Without_a_window_the_first_picture_is_printed_and_exceptions_come_through()
    {
        int after = 0;
        Recording shown = UI.Record(() =>
        {
            Assert.True(UI.FullScreen(screen =>
            {
                screen.Show(new Pane("one"));
                screen.ReadKey();
                after++;
            }));
        });
        Assert.Equal(0, after);
        Assert.Equal("╭─────╮\n│ one │\n╰─────╯", shown.Text);
        Assert.Throws<FormatException>(() => UI.Test(() => UI.FullScreen(Fails)));
        static void Fails(UiScreen screen)
        {
            screen.Show("x");
            throw new FormatException();
        }

        // The program goes on writing to the normal output.
        Assert.Equal("ok", UI.Record(() =>
        {
            try
            {
                UI.FullScreen(_ => throw new FormatException());
            }
            catch (FormatException)
            {
                UI.Say("ok");
            }
        }).Text);
    }

    [Fact]
    public void A_test_sees_what_moves_at_every_key_and_the_last_state()
    {
        Recording screen = UI.Test(() => UI.Progress(p =>
        {
            ProgressTask copy = p.Add("Copy", 4);
            copy.Advance(2);
            UI.Say("a line above");
            if (UI.Confirm("Go on?", defaultToYes: true)) copy.Advance(2);
        }), keys => keys.See("a line above").See("Go on?").Enter());
        Assert.Contains("Copy", screen.Text);
        Assert.Contains("100%", screen.Text);
        Assert.StartsWith("a line above", screen.Text);
    }

    [Fact]
    public void A_live_split_fills_the_window_and_a_recording_keeps_only_the_end()
    {
        var split = new Split("top", "main").Area("top", a => a.Size(1)).Style(SplitStyles.Framed);
        split["top"].Show("head");
        split["main"].Show("body");
        Recording screen = UI.Test(() => UI.Live(split, () => split["main"].Show("done")), width: 30, height: 8);
        Assert.Equal(7, screen.Height);
        Assert.Contains("done", screen.Text);
        Assert.DoesNotContain("body", screen.Text);
        Assert.DoesNotContain("body", UI.Record(() => UI.Live(split, () => split["main"].Show("done"))).Text);
    }

    [Fact]
    public void Without_colors_moving_pictures_are_drawn_for_paper_too()
    {
        var output = UiOutput.Record(40);
        UiComponent picture = Picture.From(8, 8, (x, y) => UiColor.Rgb((byte)(x * 30), (byte)(y * 30), 90));
        UI.WriteTo(output, () => UI.Live(picture, () => { }));
        Assert.Equal(picture.ToText(40).TrimEnd(), output.Text.TrimEnd());
    }

    [Fact]
    public void Every_kind_of_question_gets_its_keys_from_the_test()
    {
        string? name = null, city = null;
        bool sure = false;
        Recording screen = UI.Test(() =>
        {
            name = UI.Ask("Name");
            city = UI.Select("City", ["London", "Leeds", "Durham"]);
            sure = UI.Confirm("Sure?");
        }, keys => keys.Type("Ann").Enter().Down().See("❯ Leeds").Enter().Type("y"));
        Assert.Equal(("Ann", "Leeds", true), (name, city, sure));
        Assert.Equal("✓ Name  Ann\n✓ City  Leeds\n✓ Sure?  Yes", screen.Text.ReplaceLineEndings("\n").TrimEnd());
    }

    [Fact]
    public void A_list_takes_the_place_of_a_moving_picture_and_gives_it_back()
    {
        Recording screen = UI.Test(() => UI.Status("Working", status =>
        {
            string city = UI.Select("City", ["London", "Leeds"]);
            status.Ok("Ready for " + city);
        }), keys => keys.Look(window => Assert.DoesNotContain("Working", window.Text)).See("❯ London").Down().Enter());
        Assert.StartsWith("✓ City  Leeds", screen.Text);
        Assert.Contains("✓ Ready for Leeds", screen.Text);
        Assert.DoesNotContain("Working", screen.Text);
    }

    [Fact]
    public void A_page_keeps_the_last_rows_that_have_only_a_background()
    {
        Recording bar = UI.Record(() => Console.Write("title\n\e[41m     \e[0m\n"));
        Assert.Contains("title\n<span", bar.ToHtml());
        Assert.Contains(">     </span></pre>", bar.ToHtml());
        Assert.DoesNotContain("\n", UI.Record(() => Console.Write("title\n\n\n")).ToHtml());
    }
}
