namespace Consolette;

/// <summary>Makes the address of a link out of what people write: a web address or the path of a file.</summary>
internal static class LinkAddress
{
    /// <summary>
    /// A full path becomes "file:///…". In every other address blanks and control characters are written as codes, because
    /// they would end the address early.
    /// </summary>
    public static string? Of(string? address)
    {
        if (string.IsNullOrWhiteSpace(address)) return null;
        address = address.Trim();
        // Windows does not take "/home/ann" as a full path, but a log from another computer has such ones.
        if (address[0] == '/' && !address.StartsWith("//", StringComparison.Ordinal)) return "file://" + string.Join('/', Array.ConvertAll(address.Split('/'), Coded));
        if (IsPath(address) && OfPath(address.Replace('\\', '/')) is { } file) return file;
        if (!address.AsSpan().ContainsAnyInRange('\0', ' ') && !address.Contains('\x7f')) return address;
        var clean = new System.Text.StringBuilder(address.Length + 8);
        foreach (char c in address)
        {
            if (c == ' ') clean.Append("%20");
            else if (!char.IsControl(c)) clean.Append(c);
        }

        return clean.ToString();
    }

    /// <summary>True for "https://…" and "mailto:…".</summary>
    public static bool IsWeb(ReadOnlySpan<char> text) =>
        text.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || text.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// "C:/Films/a.mp4" or "//server/share/a.mp4" as an address, null when the name of the server cannot be one. The class Uri gives the
    /// same, but it is so large that every small program would feel it.
    /// </summary>
    private static string? OfPath(string path)
    {
        bool isShare = path[1] == '/';
        int begin = isShare ? path.IndexOf('/', 2) : 2;
        if (begin < 0) begin = path.Length;
        if (isShare && !IsServer(path[2..begin])) return null;
        string[] parts = path[begin..].Split('/');
        var way = new List<string>(parts.Length);
        for (int i = 1; i < parts.Length; i++)
        {
            bool isUp = parts[i] == "..";
            if (isUp && way.Count > 0) way.RemoveAt(way.Count - 1);
            if (!isUp && parts[i] != ".") way.Add(Coded(parts[i]));
            else if (i == parts.Length - 1) way.Add(string.Empty);
        }

        return (isShare ? "file:" + path[..begin].ToLowerInvariant() : "file:///" + path[..begin]) + "/" + string.Join('/', way);
    }

    private static bool IsServer(string name) =>
        Array.Exists(name.ToCharArray(), char.IsLetterOrDigit) && Array.TrueForAll(name.ToCharArray(), c => char.IsLetterOrDigit(c) || c is '-' or '.' or '_');

    /// <summary>A part of a path with codes for everything that means something else in an address.</summary>
    private static string Coded(string part)
    {
        var text = new System.Text.StringBuilder(part.Length + 8);
        foreach (byte one in System.Text.Encoding.UTF8.GetBytes(part))
        {
            if (char.IsAsciiLetterOrDigit((char)one) || "-._~!$&'()*+,;=:@[]".Contains((char)one)) text.Append((char)one);
            else text.Append('%').Append(one.ToString("X2", System.Globalization.CultureInfo.InvariantCulture));
        }

        return text.ToString();
    }

    /// <summary>"C:\Films\a.mp4", "\\server\share" and "//server/share".</summary>
    private static bool IsPath(string text) =>
        text.StartsWith("//", StringComparison.Ordinal) || text.StartsWith(@"\\", StringComparison.Ordinal)
        || (text.Length > 2 && char.IsAsciiLetter(text[0]) && text[1] == ':' && text[2] is '\\' or '/');
}
