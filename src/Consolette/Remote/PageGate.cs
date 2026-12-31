using System.Buffers;
using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Consolette;

/// <summary>
/// Who may come in. The page of a stranger, open in the same browser, can send requests to this computer too, and it can give this computer a
/// name of its own. So the address in every request is looked at, and a web socket has to come from a page of this server.
/// </summary>
/// <param name="network">Other computers can come too. Then they need the key.</param>
internal sealed class PageGate(bool network)
{
    private static readonly SearchValues<char> HostSigns = SearchValues.Create("abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._:[]");

    /// <summary>The secret at the end of the address, new at every start. Null: nobody needs one, because only this computer can come.</summary>
    public string? Key { get; } = network ? Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(16)) : null;

    /// <summary>
    /// True for an address under which this server can be opened. Without a network that is only this computer, on every port, because the page can
    /// come through a tunnel. In a network it can have any name, and the key keeps strangers out.
    /// </summary>
    public bool KnowsHost(string? host)
    {
        if (host is null or { Length: 0 or > 255 } || host.AsSpan().ContainsAnyExcept(HostSigns)) return false;
        if (network) return true;
        int end = host.StartsWith('[') ? host.IndexOf(']') + 1 : host.IndexOf(':') is >= 0 and var colon ? colon : host.Length;
        string name = host[..end], port = host[end..];
        return (name is "127.0.0.1" or "[::1]" || name.Equals("localhost", StringComparison.OrdinalIgnoreCase))
            && (port.Length == 0 || (port.Length is > 1 and <= 6 && port[0] == ':' && !port.AsSpan(1).ContainsAnyExceptInRange('0', '9')));
    }

    /// <summary>True when the page that opens a web socket is one of this server. Every browser says that, and no page can change it.</summary>
    public static bool KnowsOrigin(string? origin, string? host) =>
        origin is not null && host is not null
        && (origin.Equals("http://" + host, StringComparison.OrdinalIgnoreCase) || origin.Equals("https://" + host, StringComparison.OrdinalIgnoreCase));

    /// <summary>True when the page has the right key, or needs none. It takes the same time for every wrong one.</summary>
    public bool Fits(string key) => Key is null || CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(Key));
}
