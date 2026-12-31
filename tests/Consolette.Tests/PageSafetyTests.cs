using System.Net.WebSockets;
using System.Text;

namespace Consolette.Tests;

/// <summary>Who may open the page. Every page of a stranger in the same browser can try it too.</summary>
public sealed class PageSafetyTests
{
    private const string Socket = "GET /terminal HTTP/1.1\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Version: 13\r\nSec-WebSocket-Key: dGhlIHNhbXBsZSBub25jZQ==\r\n";

    private static void Hello() => UI.Ask("Name");

    /// <summary>The first line of the answer.</summary>
    private static async Task<string> Status(PageHost host, string request) => (await host.Ask(request)).Split("\r\n")[0];

    [Fact]
    public async Task The_page_may_do_only_what_it_needs()
    {
        await using PageHost host = await PageHost.Start(Hello, server => server.Title("Shop <b> & Co"));
        string answer = await host.Ask($"GET / HTTP/1.1\r\nHost: {host.Host}\r\n\r\n"), again = await host.Ask($"GET /?a=b HTTP/1.1\r\nHost: {host.Host}\r\n\r\n");
        string[] parts = answer.Split("\r\n\r\n", 2);
        string head = parts[0], nonce = head.Split("script-src 'nonce-")[1].Split('\'')[0];
        Assert.StartsWith("HTTP/1.1 200 OK\r\nContent-Type: text/html; charset=utf-8\r\n", head);
        Assert.Contains($"Content-Length: {Encoding.UTF8.GetByteCount(parts[1])}\r\n", head);
        Assert.Contains($"default-src 'none'; script-src 'nonce-{nonce}'; style-src 'nonce-{nonce}'; connect-src 'self' ws://{host.Host} wss://{host.Host}; img-src data:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'", head);
        Assert.Contains("X-Frame-Options: DENY\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nCache-Control: no-store\r\n", head);
        Assert.Contains("<title>Shop &lt;b&gt; &amp; Co</title>", parts[1]);
        Assert.Equal(32, nonce.Length);
        Assert.DoesNotContain(nonce, again); // new for everybody
        Assert.DoesNotContain("{{", parts[1]);
        Assert.DoesNotContain("innerHTML", parts[1]);
    }

    [Theory]
    [InlineData("GET /files HTTP/1.1\r\nHost: {host}\r\n\r\n", "404 Not Found")]
    [InlineData("GET /../secret HTTP/1.1\r\nHost: {host}\r\n\r\n", "404 Not Found")]
    [InlineData("GET //evil.example/ HTTP/1.1\r\nHost: {host}\r\n\r\n", "404 Not Found")]
    [InlineData("POST / HTTP/1.1\r\nHost: {host}\r\n\r\n", "405 Method Not Allowed")]
    [InlineData("HEAD / HTTP/1.1\r\nHost: {host}\r\n\r\n", "405 Method Not Allowed")]
    [InlineData("GET / HTTP/1.1\r\n\r\n", "403 Forbidden")]
    [InlineData("GET / HTTP/1.1\r\nHost: evil.example\r\n\r\n", "403 Forbidden")]
    [InlineData("GET / HTTP/1.1\r\nHost: 127.0.0.1.evil.example\r\n\r\n", "403 Forbidden")]
    [InlineData("GET / HTTP/1.1\r\nHost: localhost:80:80\r\n\r\n", "403 Forbidden")]
    [InlineData("GET / HTTP/1.1\r\nHost: {host}\r\nHost: evil.example\r\n\r\n", "400 Bad Request")]
    [InlineData("GET / HTTP/1.1\r\nHost: {host}\r\nContent-Length: 5\r\n\r\n", "400 Bad Request")]
    [InlineData("GET / HTTP/1.1\r\nHost: {host}\r\nTransfer-Encoding: chunked\r\n\r\n", "400 Bad Request")]
    [InlineData("GET / HTTP/1.1\r\nHost: {host}\r\n\r\nmore", "400 Bad Request")]
    [InlineData("GET / HTTP/1.1\r\nHost : {host}\r\n\r\n", "400 Bad Request")]
    [InlineData("GET / HTTP/1.1\r\nHost: {host}\r\n folded: 1\r\n\r\n", "400 Bad Request")]
    [InlineData("GET / HTTP/1.1\r\nHost: {host}\nX: 1\r\n\r\n", "400 Bad Request")]
    [InlineData("GET / HTTP/2\r\nHost: {host}\r\n\r\n", "400 Bad Request")]
    [InlineData("GET http://evil.example/ HTTP/1.1\r\nHost: {host}\r\n\r\n", "400 Bad Request")]
    [InlineData("nonsense\r\n\r\n", "400 Bad Request")]
    public async Task Everything_else_is_refused(string request, string answer)
    {
        await using PageHost host = await PageHost.Start(Hello);
        Assert.Equal("HTTP/1.1 " + answer, await Status(host, request.Replace("{host}", host.Host)));
    }

    [Fact]
    public async Task A_head_without_an_end_is_refused()
    {
        await using PageHost host = await PageHost.Start(Hello);
        Assert.Equal("HTTP/1.1 431 Request Header Fields Too Large", await Status(host, $"GET / HTTP/1.1\r\nHost: {host.Host}\r\nCookie: {new string('a', 32 * 1024)}"));
        Assert.Equal("HTTP/1.1 200 OK", await Status(host, $"GET / HTTP/1.1\r\nHost: {host.Host}\r\nCookie: {new string('a', 20 * 1024)}\r\n\r\n")); // of other programs on this computer
    }

    [Theory]
    [InlineData("127.0.0.1:8080", true)]
    [InlineData("localhost:9000", true)] // a tunnel has a port of its own
    [InlineData("LOCALHOST", true)]
    [InlineData("[::1]:8080", true)]
    [InlineData("[::1]", true)]
    [InlineData("127.0.0.1:", false)]
    [InlineData("127.0.0.1:80a", false)]
    [InlineData("127.0.0.1:123456", false)]
    [InlineData("127.0.0.2:8080", false)]
    [InlineData("localhost.evil.example", false)]
    [InlineData("[::1", false)]
    [InlineData("[::1]x", false)]
    [InlineData("evil.example; script-src *", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Without_a_network_only_this_computer_has_a_name(string? host, bool isKnown) => Assert.Equal(isKnown, new PageGate(network: false).KnowsHost(host));

    [Theory]
    [InlineData("192.168.1.20:8080", true)]
    [InlineData("tools.example.com", true)] // another server stands in front
    [InlineData("tools.example.com; script-src *", false)] // it goes into the rules of the page
    [InlineData("a\r\nb", false)]
    public void In_a_network_it_can_have_any_name(string host, bool isKnown) => Assert.Equal(isKnown, new PageGate(network: true).KnowsHost(host));

    [Theory]
    [InlineData("http://127.0.0.1:8080", true)]
    [InlineData("https://127.0.0.1:8080", true)]
    [InlineData("http://127.0.0.1", false)]
    [InlineData("http://localhost:8080", false)]
    [InlineData("http://evil.example", false)]
    [InlineData("null", false)] // a page in a frame that hides where it comes from
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Only_a_page_of_this_server_opens_a_web_socket(string? origin, bool isKnown) => Assert.Equal(isKnown, PageGate.KnowsOrigin(origin, "127.0.0.1:8080"));

    [Fact]
    public async Task A_web_socket_of_a_stranger_is_refused_before_anything_runs()
    {
        int runs = 0;
        await using PageHost host = await PageHost.Start(() => Interlocked.Increment(ref runs));
        Assert.Equal("HTTP/1.1 403 Forbidden", await Status(host, $"{Socket}Host: {host.Host}\r\nOrigin: http://evil.example\r\n\r\n"));
        Assert.Equal("HTTP/1.1 403 Forbidden", await Status(host, $"{Socket}Host: {host.Host}\r\n\r\n"));
        Assert.Equal("HTTP/1.1 403 Forbidden", await Status(host, $"{Socket}Host: evil.example\r\nOrigin: http://evil.example\r\n\r\n"));
        Assert.Equal("HTTP/1.1 400 Bad Request", await Status(host, $"{Socket}Host: {host.Host}\r\nOrigin: http://{host.Host}\r\nOrigin: http://evil.example\r\n\r\n"));
        Assert.Equal("HTTP/1.1 426 Upgrade Required", await Status(host, $"GET /terminal HTTP/1.1\r\nHost: {host.Host}\r\nOrigin: http://{host.Host}\r\n\r\n"));
        Assert.Equal("HTTP/1.1 426 Upgrade Required", await Status(host, $"{Socket.Replace("jZQ==", "jZQ")}Host: {host.Host}\r\nOrigin: http://{host.Host}\r\n\r\n"));
        await Assert.ThrowsAsync<WebSocketException>(() => PageClient.Open(host, "start 60 12 dark full -", origin: "http://evil.example"));
        Assert.Equal(0, runs);
    }

    [Theory]
    [InlineData("start 60 12 dark full")]
    [InlineData("start 60 12 dark full - more")]
    [InlineData("start 60 12 blue full -")]
    [InlineData("start sixty 12 dark full -")]
    [InlineData("start 60 -12 dark full -")]
    [InlineData("run rm -rf")]
    [InlineData("")]
    public async Task A_wrong_first_message_starts_nothing(string first)
    {
        int runs = 0;
        await using PageHost host = await PageHost.Start(() => Interlocked.Increment(ref runs));
        using PageClient ann = await PageClient.Open(host, first);
        Assert.Equal(1008, await ann.Ends());
        Assert.Equal(0, runs);
    }

    [Fact]
    public async Task Other_computers_need_the_key_in_the_address()
    {
        int runs = 0;
        void Program()
        {
            Interlocked.Increment(ref runs);
            UI.Ask("Name");
        }

        await using PageHost host = await PageHost.Start(Program, server => server.Network("127.0.0.1")), other = await PageHost.Start(Program, server => server.Network("127.0.0.1"));
        string key = host.Address.Split('#')[1];
        Assert.Matches("^http://127\\.0\\.0\\.1:[0-9]+/#[A-Za-z0-9_-]{22}$", host.Address);
        Assert.NotEqual(key, other.Address.Split('#')[1]); // new at every start

        string page = await host.Ask($"GET / HTTP/1.1\r\nHost: {host.Host}\r\n\r\n");
        Assert.DoesNotContain(key, page); // the page does not tell it

        foreach (string wrong in new[] { "-", key[..^1], key + "a", other.Address.Split('#')[1], key.ToUpperInvariant() })
        {
            using PageClient stranger = await host.Open(key: wrong);
            Assert.Equal(4004, await stranger.Ends());
        }

        Assert.Equal(0, runs);
        using PageClient ann = await host.Open();
        await ann.Sees("? Name");
        using PageClient thief = await PageClient.Open(host, $"resume {ann.Id} 0 -");
        Assert.Equal(4004, await thief.Ends()); // also to come back
        Assert.Equal(1, runs);
    }

    [Fact]
    public async Task Without_a_network_nobody_needs_a_key()
    {
        await using PageHost host = await PageHost.Start(Hello);
        Assert.Matches("^http://127\\.0\\.0\\.1:[0-9]+$", host.Address);
        using PageClient ann = await host.Open();
        await ann.Sees("? Name");
    }

    [Fact]
    public async Task Nobody_finds_the_program_of_another_person()
    {
        await using PageHost host = await PageHost.Start(Hello);
        using PageClient ann = await host.Open();
        await ann.Sees("? Name");
        Assert.Matches("^[A-Za-z0-9_-]{22}$", ann.Id);
        using PageClient thief = await ann.ComesBack(id: new string('a', 22));
        Assert.Equal(4006, await thief.Ends());
        await ann.Types("Ann");
        await ann.Sees("? Name  Ann");
    }

    [Fact]
    public async Task A_word_that_no_page_says_ends_only_this_page()
    {
        await using PageHost host = await PageHost.Start(Hello);
        using PageClient ann = await host.Open(), evan = await host.Open(), ian = await host.Open(), lea = await host.Open();
        await Task.WhenAll(ann.Sees("? Name"), evan.Sees("? Name"), ian.Sees("? Name"), lea.Sees("? Name"));
        await ann.Says("run something");
        Assert.Equal(1008, await ann.Ends());
        await evan.Says("got 1000000"); // more than was sent
        Assert.Equal(1008, await evan.Ends());
        await ian.Says("size 10 10 " + new string('a', 300));
        Assert.Equal(1008, await ian.Ends());
        await lea.Types("Lea");
        await lea.Sees("? Name  Lea");
    }

    [Fact]
    public async Task A_program_in_a_page_cannot_open_another_one()
    {
        await using PageHost host = await PageHost.Start(() => UI.Serve(Hello).GetAwaiter().GetResult());
        using PageClient ann = await host.Open();
        Assert.Equal(4001, await ann.Ends());
        Assert.Contains("A program that runs in a page cannot open another page.", host.Console);
        Assert.DoesNotContain("cannot open", ann.Text); // what is wrong is for the one who runs the server
    }
}
