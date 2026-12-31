using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Consolette.Rendering;

namespace Consolette;

/// <summary>Fills the page and the head of every answer, and reads what a browser says about itself.</summary>
internal static class PageText
{
    /// <summary>The answer to a request that does not open a web socket.</summary>
    /// <param name="status">200 is the page. Every other number is a refusal.</param>
    /// <param name="host">The address under which the browser has found this server. It is one that the gate knows.</param>
    /// <param name="title">The name of the program.</param>
    /// <param name="idle">So long somebody can do nothing.</param>
    public static byte[] Answer(int status, string? host, string title, TimeSpan idle)
    {
        string nonce = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        byte[] body = Encoding.UTF8.GetBytes(status switch
        {
            200 => Page(title, idle, nonce),
            403 => Said("Open the whole address that the server shows."),
            404 => Said("There is no such page."),
            _ => string.Empty,
        });
        string reason = status switch
        {
            200 => "OK",
            403 => "Forbidden",
            404 => "Not Found",
            405 => "Method Not Allowed\r\nAllow: GET",
            426 => "Upgrade Required\r\nUpgrade: websocket\r\nSec-WebSocket-Version: 13",
            431 => "Request Header Fields Too Large",
            _ => "Bad Request",
        };
        // The page may do only what it needs: its own code, its own colors and the way back to this server.
        string rules = status == 200
            ? $"script-src 'nonce-{nonce}'; style-src 'nonce-{nonce}'; connect-src 'self' ws://{host} wss://{host}; img-src data:; "
            : string.Empty;
        byte[] head = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {status} {reason}\r\n"
            + $"Content-Type: text/{(status == 200 ? "html" : "plain")}; charset=utf-8\r\n"
            + $"Content-Length: {body.Length}\r\n"
            + $"Content-Security-Policy: default-src 'none'; {rules}base-uri 'none'; form-action 'none'; frame-ancestors 'none'\r\n"
            + "Cross-Origin-Opener-Policy: same-origin\r\nCross-Origin-Resource-Policy: same-origin\r\n"
            + "X-Frame-Options: DENY\r\nX-Content-Type-Options: nosniff\r\nReferrer-Policy: no-referrer\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n");
        return [.. head, .. body];
    }

    private static string Page(string title, TimeSpan idle, string nonce)
    {
        double here = idle == Timeout.InfiniteTimeSpan ? 60_000 : Math.Clamp(idle.TotalMilliseconds / 3, 100, 60_000); // so often it says that somebody looks at it
        UiTheme theme = UI.Theme, light = theme.IsAuto ? theme.For(light: true) : theme, dark = theme.IsAuto ? theme.For(light: false) : theme;
        return Encoding.UTF8.GetString(PageFile.Html)
            .Replace("{{nonce}}", nonce, StringComparison.Ordinal)
            .Replace("{{language}}", UI.Language, StringComparison.Ordinal)
            .Replace("{{light}}", Colors(light), StringComparison.Ordinal)
            .Replace("{{dark}}", Colors(dark), StringComparison.Ordinal)
            .Replace("{{words}}", WebUtility.HtmlEncode(Words()), StringComparison.Ordinal)
            .Replace("{{wide}}", CharacterWidth.WideSigns, StringComparison.Ordinal)
            .Replace("{{basic-dark}}", string.Join(' ', ScreenText.BasicColors(onLight: false)), StringComparison.Ordinal)
            .Replace("{{basic-light}}", string.Join(' ', ScreenText.BasicColors(onLight: true)), StringComparison.Ordinal)
            .Replace("{{most}}", PagePerson.MostBytes.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{{here}}", here.ToString("0", CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("{{title}}", WebUtility.HtmlEncode(title), StringComparison.Ordinal); // the last one, because it is the only text that is not ours

        static string Colors(UiTheme theme) =>
            $"--page: {ScreenText.Hex(ScreenText.PageColor(theme), theme)}; --text: {ScreenText.Hex(theme.Text, theme)}; --accent: {ScreenText.Hex(theme.Accent, theme)};";
    }

    /// <summary>The texts of the page, one in each line. The page knows their order.</summary>
    internal static string Words() => string.Join('\n',
        Said("The program has ended."),
        Said("The program has ended with an error."),
        Said("All places are taken. Please try again later."),
        Said("Nobody has pressed a key for a long time, so the program has ended."),
        Said("This address is not complete or not the newest one. Open the whole address that the server shows."),
        Said("The server has ended."),
        Said("The connection was lost for too long, so the program has ended."),
        Said("The page and the server do not understand each other. Load the page again."),
        Said("The connection is lost. The page tries again."),
        Said("The server does not answer."),
        Said("Start again"),
        Said("This text is too large for one paste."),
        Said("The program has a text for the clipboard."),
        Said("Copy it"),
        Said("Show such messages on the desktop too"),
        Said("Keys for the program. The first button of this page changes to simple text for a screen reader."),
        Said("Simple text for a screen reader"),
        Said("Back to the whole picture"),
        Said("Your answer"),
        Said("More keys"),
        Said("Left"),
        Said("Up"),
        Said("Right"),
        Said("Down"),
        Said("Enter"),
        Said("Keyboard"));

    /// <summary>What is known about a browser. It draws everything that the page can draw.</summary>
    public static TerminalInfo About(string? agent, bool isLight) => new()
    {
        Name = NameOf(agent ?? string.Empty),
        IsLight = isLight,
        Background = UiColor.Parse(isLight ? "#fbfbfd" : "#0d1117"),
        HasLinks = true,
        CanCopy = true,
        CanNotify = true,
        HasTabProgress = true,
        TellsShiftEnter = true,
        IsPage = true,
    };

    /// <summary>The name of the browser. Most of them say the names of the others too, so the order counts.</summary>
    internal static string NameOf(string agent)
    {
        foreach ((string sign, string name) in new[] { ("Edg", "Edge"), ("OPR/", "Opera"), ("Firefox/", "Firefox"), ("FxiOS/", "Firefox"), ("Chrome/", "Chrome"), ("CriOS/", "Chrome"), ("Safari/", "Safari") })
        {
            if (agent.Contains(sign, StringComparison.Ordinal)) return name;
        }

        return "Browser";
    }
}
