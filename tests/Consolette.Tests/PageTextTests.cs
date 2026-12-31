using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>What stands in the page of UI.Serve, and what the server says about it.</summary>
public sealed partial class PageTextTests
{
    private static readonly string Page = Encoding.UTF8.GetString(PageFile.Html);

    [Fact]
    public void The_library_has_the_page_of_the_source_without_its_notes()
    {
        string folder = Path.Combine(SaidTexts.Folder, "Remote", "Page");
        Assert.Equal(Lines("Page.html"), Page.Split('\n'));

        IEnumerable<string> Lines(string file)
        {
            bool isNote = false; // a note can have several lines
            foreach (string line in File.ReadAllLines(Path.Combine(folder, file)).Select(line => line.Trim()))
            {
                isNote |= line.StartsWith("/*");
                if (isNote) isNote = !line.EndsWith("*/");
                else if (OtherFile().Match(line) is { Success: true } other) foreach (string part in Lines(other.Groups[1].Value)) yield return part;
                else if (line.Length > 0 && !line.StartsWith("// ")) yield return line;
            }
        }
    }

    [GeneratedRegex(@"^\{\{(\w+\.js)\}\}$")]
    private static partial Regex OtherFile();

    [Fact]
    public void Every_text_of_the_page_has_a_name_and_every_name_is_used()
    {
        string[] names = Names().Match(Page).Groups[1].Value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(names.Length, PageText.Words().Split('\n').Length);
        string code = Page.Replace(Names().Match(Page).Value, "");
        Assert.All(names, name => Assert.Matches($"said\\.{name}\\b|'{name}'", code));
        Assert.All(Used().Matches(code), used => Assert.Contains(used.Groups[1].Value, names));
    }

    [GeneratedRegex("names = `([^`]+)`")]
    private static partial Regex Names();

    [GeneratedRegex(@"\bsaid\.(\w+)")]
    private static partial Regex Used();

    /// <summary>A page that somebody looks at says so in time, also when the server does not wait long for a key.</summary>
    [Theory]
    [InlineData(3_600_000, 60_000), InlineData(60_000, 20_000), InlineData(1500, 500), InlineData(1, 100), InlineData(Timeout.Infinite, 60_000)]
    public void The_page_says_often_enough_that_somebody_is_there(int maxIdle, int here)
    {
        string page = Encoding.UTF8.GetString(PageText.Answer(200, "127.0.0.1:8080", "Shop", TimeSpan.FromMilliseconds(maxIdle)));
        Assert.Contains($"data-here=\"{here}\"", page);
    }

    [Fact]
    public void Nothing_in_the_page_stays_open()
    {
        string page = Encoding.UTF8.GetString(PageText.Answer(200, "127.0.0.1:8080", "Ann's </title><script>", TimeSpan.FromHours(1)));
        Assert.DoesNotContain("{{", page);
        Assert.Contains("<title>Ann&#39;s &lt;/title&gt;&lt;script&gt;</title>", page);
    }

    [Theory]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36", "Chrome")]
    [InlineData("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36 Edg/140.0.0.0", "Edge")]
    [InlineData("Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/139.0.0.0 Safari/537.36 OPR/123.0.0.0", "Opera")]
    [InlineData("Mozilla/5.0 (X11; Linux x86_64; rv:143.0) Gecko/20100101 Firefox/143.0", "Firefox")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 26_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.0 Mobile/15E148 Safari/604.1", "Safari")]
    [InlineData("Mozilla/5.0 (iPhone; CPU iPhone OS 26_0 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) CriOS/140.0 Mobile/15E148 Safari/604.1", "Chrome")]
    [InlineData("something new", "Browser")]
    [InlineData("", "Browser")]
    public void The_terminal_has_the_name_of_the_browser(string agent, string name) => Assert.Equal(name, PageText.NameOf(agent));

    /// <summary>From now on there are words in this language, and the program still speaks English.</summary>
    private static void Bring(string language)
    {
        TestLanguage.Use(language);
        UI.Language = "en";
    }

    [Theory]
    [InlineData("cy-GB,cy;q=0.9,en;q=0.8", "en")] // no test brings Welsh words
    [InlineData("cy-GB,uk;q=0.9,en;q=0.8", "uk")]
    [InlineData("uk-UA,uk;q=0.9", "uk-ua")]
    [InlineData("en-GB,uk;q=0.9", "en-gb")]
    [InlineData("cy-GB,cy;q=0.9", "cy-gb")]
    [InlineData("*", "en")]
    [InlineData(";;,, ,x y;q=2", "en")]
    [InlineData("", "en")]
    [InlineData(null, "en")]
    public void The_first_language_with_words_is_taken(string? wanted, string language)
    {
        Bring(TestLanguage.Small);
        Assert.Equal(language, UI.Words.BestOf(wanted));
    }

    // ------------------------------------------------------------------ the address

    private static int PortOf(TcpListener listener) => ((IPEndPoint)listener.LocalEndpoint).Port;

    [Fact]
    public void A_port_that_somebody_else_has_is_not_taken()
    {
        using TcpListener other = PageAddress.Listen(IPAddress.Loopback, 0);
        var error = Assert.Throws<IOException>(() => PageAddress.Listen(IPAddress.Loopback, PortOf(other)));
        Assert.Equal($"Another program uses port {PortOf(other)}. Take another one, or leave Port(…) out, then the next free one is taken.", error.Message);
    }

    /// <summary>The system would let two programs in, and one of them would lose its visitors to the other one.</summary>
    [Theory]
    [InlineData("127.0.0.1", "127.0.0.1", true)]
    [InlineData("127.0.0.1", "0.0.0.0", true)]
    [InlineData("127.0.0.1", "::", true)]
    [InlineData("0.0.0.0", "127.0.0.1", true)]
    [InlineData("0.0.0.0", "192.168.1.20", true)]
    [InlineData("127.0.0.1", "192.168.1.20", false)]
    [InlineData("192.168.1.20", "127.0.0.1", false)]
    public void A_port_is_taken_when_both_would_have_the_same_visitors(string address, string other, bool isTaken)
    {
        IPEndPoint[] others = [new(IPAddress.Parse(other), 8080)];
        Assert.Equal(isTaken, PageAddress.IsTaken(IPAddress.Parse(address), 8080, others));
        Assert.False(PageAddress.IsTaken(IPAddress.Parse(address), 8081, others));
    }

    [Fact]
    public void The_system_says_who_listens()
    {
        using TcpListener other = PageAddress.Listen(IPAddress.Loopback, 0);
        Assert.Contains((IPEndPoint)other.LocalEndpoint, PageAddress.Listeners());
    }

    /// <summary>A Mac does not say where other programs listen, so there it knocks. tests/remote/people_check.py does it with another program.</summary>
    [Fact]
    public void It_can_knock_at_a_port()
    {
        TcpListener other = PageAddress.Listen(IPAddress.Loopback, 0);
        int port = PortOf(other);
        Assert.True(PageAddress.Answers(IPAddress.Loopback, port));
        other.Dispose();
        Assert.False(PageAddress.Answers(IPAddress.Loopback, port));
        Assert.False(PageAddress.Answers(IPAddress.Parse("203.0.113.7"), port)); // it is only for examples, and no address of this computer
    }

    [Fact]
    public void Without_a_port_the_first_free_one_is_taken()
    {
        using TcpListener first = PageAddress.Listen(IPAddress.Loopback, null), second = PageAddress.Listen(IPAddress.Loopback, null);
        Assert.InRange(PortOf(first), 8080, IPEndPoint.MaxPort);
        Assert.NotEqual(PortOf(first), PortOf(second));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(9000)]
    public void An_address_of_another_computer_is_refused_at_once(int? port)
    {
        long begun = Environment.TickCount64;
        var error = Assert.Throws<IOException>(() => PageAddress.Listen(IPAddress.Parse("203.0.113.7"), port)); // it is only for examples
        Assert.Equal("203.0.113.7 is no address of this computer.", error.Message);
        Assert.InRange(Environment.TickCount64 - begun, 0, 250); // nobody has knocked there
    }

    [Theory]
    [InlineData("127.0.0.1", 8080, null, "http://127.0.0.1:8080")]
    [InlineData("127.0.0.1", 80, null, "http://127.0.0.1")]
    [InlineData("192.168.1.20", 9000, "abc", "http://192.168.1.20:9000/#abc")]
    [InlineData("::1", 9000, "abc", "http://[::1]:9000/#abc")]
    public void The_address_can_be_opened_as_it_stands(string address, int port, string? key, string text) => Assert.Equal(text, PageAddress.Text(IPAddress.Parse(address), port, key));

    [Fact]
    public void The_settings_say_what_cannot_be()
    {
        var server = new UiServer();
        Assert.StartsWith("\"home\" is no address of a computer. It has to be like 192.168.1.20.", Assert.Throws<ArgumentException>(() => server.Network("home")).Message);
        Assert.Throws<ArgumentOutOfRangeException>(() => server.Port(70_000));
        Assert.Throws<ArgumentOutOfRangeException>(() => server.Port(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => server.MaxPeople(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => server.MaxIdle(TimeSpan.Zero));
        Assert.Same(server, server.MaxIdle(Timeout.InfiniteTimeSpan));
    }

    // ------------------------------------------------------------------ what the page hears

    private static string ColorsOf(UiTheme theme)
    {
        string Hex(UiColor color) => ScreenText.Hex(color, theme);
        return $"\e]10;{Hex(theme.Text)}\e\\\e]11;{Hex(ScreenText.PageColor(theme))}\e\\\e]12;{Hex(theme.Accent)}\e\\\e]777;colors;{Hex(theme.Muted)};";
    }

    [Fact]
    public async Task The_page_takes_the_colors_of_every_theme()
    {
        await using PageHost host = await PageHost.Start(() =>
        {
            UI.Theme = UiThemes.Paper;
            UI.Ask("Name");
            using (ThemeManager.Use(UiThemes.Aurora)) UI.Ask("City");
            UI.Ask("Go");
        });
        using PageClient ann = await host.Open();
        await (await ann.Sees("? Name")).Types("\r");
        await (await ann.Sees("? City")).Types("\r");
        await ann.Sees("? Go");
        Assert.StartsWith("\e]10;#", ann.Codes);
        Assert.Equal(1, ann.Codes.Split(ColorsOf(UiThemes.Paper)).Length - 1); // a part with other colors does not change the page
        Assert.Equal(1 + 6, Regex.Match(ann.Codes, "777;colors((?:;#[0-9a-f]{6})+)\e").Groups[1].Value.Count(c => c == '#'));
    }

    [Fact]
    public async Task The_page_speaks_the_language_of_the_program()
    {
        Bring(TestLanguage.Long);
        await using PageHost host = await PageHost.Start(() =>
        {
            UI.Language = "auto";
            UI.Ask("Name");
        });
        using PageClient ann = await host.Open(speaks: $"cy-GB,{TestLanguage.Long};q=0.9"), evan = await host.Open();
        await Task.WhenAll(ann.Sees("? Name"), evan.Sees("? Name"));
        Match said = Regex.Match(ann.Codes, "777;words;qaa;([^\e]+)\e");
        Assert.True(said.Success);
        string[] english = PageText.Words().Split('\n'), other = said.Groups[1].Value.Split('\n');
        Assert.Equal(english.Length, other.Length);
        Assert.All(other.Zip(english).Where(pair => pair.Second.Length > 2), pair => Assert.NotEqual(pair.Second, pair.First)); // "Up" is the same there
        Assert.Contains("777;words;en;The program has ended.\n", evan.Codes);
    }

    [Fact]
    public async Task The_page_says_the_words_of_the_program()
    {
        await using PageHost host = await PageHost.Start(() =>
        {
            UI.Words["move"] = "go"; // the page itself does not say it
            UI.Words["The program has ended."] = "Good bye, Ann.";
            UI.Ask("Name");
        });
        using PageClient ann = await host.Open();
        await ann.Sees("? Name");
        Assert.Equal(["Good bye, Ann."], Regex.Matches(ann.Codes, "777;words;en;([^\n]+)\n").Select(said => said.Groups[1].Value));
    }

    [Fact]
    public async Task A_password_is_not_read_aloud()
    {
        await using PageHost host = await PageHost.Start(() =>
        {
            UI.AskPassword("Password");
            UI.Ask("Name");
        });
        using PageClient ann = await host.Open(look: "plain");
        await ann.Sees("Password:");
        await ServeTests.Until(() => ann.Codes.Contains("777;secret;1"), "the page does not hear that it is a password");
        Assert.EndsWith("\e]777;secret;1\e\\", ann.Codes[..(ann.Codes.LastIndexOf('\\') + 1)]);
        await ann.Types("1234\r");
        await ann.Sees("Name:");
        Assert.Contains("\e]777;secret;0\e\\", ann.Codes);
        Assert.DoesNotContain("1234", ann.Codes);
    }

    // ------------------------------------------------------------------ what the server shows

    private static async Task<string> Console(Action<UiServer> settings)
    {
        var console = new StringWriter();
        using var stop = new CancellationTokenSource();
        Task runs = UI.WriteTo(UiOutput.To(TextWriter.Synchronized(console)), () => UI.Serve(() => UI.Ok("Hello"), settings, stop.Token));
        string Text()
        {
            lock (console) return console.ToString().ReplaceLineEndings("\n"); // Windows has others
        }

        for (long end = Environment.TickCount64 + 20_000; !Text().Contains("ends it.") && Environment.TickCount64 < end;) await Task.Delay(5);
        await stop.CancelAsync();
        await runs;
        return Text();
    }

    [Fact]
    public async Task The_server_shows_where_the_page_is() =>
        Assert.Matches("^✓ The shop  http://127\\.0\\.0\\.1:[0-9]+\nCtrl\\+C ends it\\.\n$", await Console(server => server.Port(0).Title("The shop")));

    [Fact]
    public async Task In_a_network_it_says_who_can_come_in() =>
        Assert.Matches("^✓ The shop  http://127\\.0\\.0\\.1:[0-9]+/#[\\w-]{22}\nEverybody with this address can come in\\.[^#]+\nCtrl\\+C ends it\\.\n$",
            await Console(server => server.Port(0).Title("The shop").Network("127.0.0.1")));
}
