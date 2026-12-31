using System.Text;

namespace Consolette;

/// <summary>
/// The head of what a browser asks the server of a page for. It takes only what a browser sends for a page and for a web socket. Everything else
/// is refused, because what nobody needs can only do harm.
/// </summary>
internal sealed class PageRequest
{
    /// <summary>The cookies of all other programs on this computer come along, because a browser does not keep them apart by port.</summary>
    private const int MostBytes = 32 * 1024;

    private readonly Dictionary<string, string> _headers = new(StringComparer.OrdinalIgnoreCase);

    private PageRequest()
    {
    }

    /// <summary>The number of the answer when it cannot be taken: 400, 405 or 431. 0: it is fine.</summary>
    public int Refused { get; private init; }

    /// <summary>The address without the part behind a question mark.</summary>
    public string Path { get; private set; } = string.Empty;

    /// <summary>The value of a header, or null.</summary>
    public string? this[string header] => _headers.GetValueOrDefault(header);

    /// <summary>True when the browser wants a web socket.</summary>
    public bool WantsSocket => Has("Upgrade", "websocket") && Has("Connection", "upgrade");

    /// <summary>Reads to the empty line. Null: the browser has closed the connection without a word, as it does with a spare one.</summary>
    public static async Task<PageRequest?> Read(Stream stream, CancellationToken cancellationToken)
    {
        var bytes = new byte[2048];
        int count = 0;
        while (true)
        {
            int got = await stream.ReadAsync(bytes.AsMemory(count), cancellationToken).ConfigureAwait(false);
            if (got == 0) return null;
            int from = Math.Max(0, count - 3); // the end can be cut between two parts
            count += got;
            int end = bytes.AsSpan(from, count - from).IndexOf("\r\n\r\n"u8);
            // A browser waits for the answer, so nothing comes behind the head.
            if (end >= 0) return from + end + 4 == count ? Parse(bytes.AsSpan(0, count - 4)) : new PageRequest { Refused = 400 };
            if (count >= MostBytes) return new PageRequest { Refused = 431 };
            if (count == bytes.Length) Array.Resize(ref bytes, bytes.Length * 2);
        }
    }

    /// <summary>Takes the head apart. It comes without the empty line at its end.</summary>
    internal static PageRequest Parse(ReadOnlySpan<byte> head)
    {
        var wrong = new PageRequest { Refused = 400 };
        string[] lines = Encoding.Latin1.GetString(head).Split("\r\n");
        foreach (string line in lines)
        {
            foreach (char sign in line)
            {
                if (sign is < ' ' and not '\t' or '\x7f') return wrong; // a line end that is no whole one is here too
            }
        }

        string[] first = lines[0].Split(' ');
        if (first.Length != 3 || !first[1].StartsWith('/') || first[2] is not ("HTTP/1.1" or "HTTP/1.0")) return wrong;
        if (first[0] != "GET") return new PageRequest { Refused = 405 };
        var request = new PageRequest { Path = first[1].Split('?')[0] };
        for (int i = 1; i < lines.Length; i++)
        {
            int colon = lines[i].IndexOf(':');
            if (colon < 1 || lines[i].AsSpan(0, colon).ContainsAny(' ', '\t')) return wrong;
            (string name, string value) = (lines[i][..colon], lines[i][(colon + 1)..].Trim(' ', '\t'));
            if (request._headers.TryAdd(name, value)) continue;
            // Two different answers to the same question: whoever sits in between could read the other one.
            if (IsImportant(name)) return wrong;
            request._headers[name] += ", " + value;
        }

        return request["Transfer-Encoding"] is not null || request["Content-Length"] is not (null or "0") ? wrong : request;
    }

    private static bool IsImportant(string header) =>
        header.StartsWith("Sec-WebSocket-", StringComparison.OrdinalIgnoreCase)
        || header.Equals("Host", StringComparison.OrdinalIgnoreCase)
        || header.Equals("Origin", StringComparison.OrdinalIgnoreCase)
        || header.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)
        || header.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase);

    /// <summary>True when this word is one of those in a header.</summary>
    private bool Has(string header, string word)
    {
        foreach (string one in (this[header] ?? string.Empty).Split(','))
        {
            if (one.Trim().Equals(word, StringComparison.OrdinalIgnoreCase)) return true;
        }

        return false;
    }
}
