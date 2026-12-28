namespace Consolette;

/// <summary>What a part of a normal text is.</summary>
internal enum FoundKind : byte
{
    Number, Unit, Address, Email, Path, Date, Version, Guid, Network, Quote, Literal, Name, Good, Bad, Doubt, Note, Detail,
}

/// <summary>A part of a text that means something.</summary>
internal readonly record struct FoundValue(int Start, int Length, FoundKind Kind);

/// <summary>
/// Finds values in a normal text: numbers with their units, addresses, paths, dates, versions and so on. It goes through the
/// text once, and at the start of every word the first character says what it can be. No regular expressions: a log can
/// have many thousand lines in a second.
/// </summary>
internal static class ValueScanner
{
    private static readonly string[] Units =
    [
        "ms", "s", "sec", "min", "h", "d", "days", "day", "ns", "us", "µs", "μs",
        "B", "kB", "KB", "MB", "GB", "TB", "PB", "KiB", "MiB", "GiB", "TiB", "bytes",
        "B/s", "kB/s", "KB/s", "MB/s", "GB/s", "MiB/s", "GiB/s", "kbit/s", "Mbit/s", "Gbit/s", "Mbps", "Gbps", "req/s", "rows/s", "fps", "rpm",
        "Hz", "kHz", "MHz", "GHz", "W", "kW", "MW", "kWh", "V", "mV", "A", "mA", "mm", "cm", "m", "km", "km/h", "m/s", "g", "kg", "t", "l", "ml", "px", "pt", "em", "dpi", "bar", "Pa", "hPa",
        "°C", "°F", "K", "k", "M", "x", "×", "€", "$", "£", "EUR", "USD", "CHF", "%", "‰",
    ];

    /// <summary>The signs that close a quote.</summary>
    private const string Closing = "\"`”»'";

    // One letter behind a space is more often a word or a name than a unit: "2 m high", but also "2 A" and "3 x".
    private static bool StandsAlone(ReadOnlySpan<char> unit) => unit.Length > 1 || unit[0] is 's' or 'h' or 'd' or 'B' or 'm' or 'W' or 'V' or '€' or '$' or '£' or '%' or '‰';

    /// <summary>Adds everything that is found, in the order of the text.</summary>
    public static void Scan(ReadOnlySpan<char> text, List<FoundValue> found)
    {
        Span<int> looked = stackalloc int[Closing.Length];
        looked.Clear();
        for (int i = 0; i < text.Length;)
        {
            int length = At(text, i, found, looked);
            if (length > 0)
            {
                i += length;
                continue;
            }

            // Nothing begins here, so the rest of the word is not looked at again.
            if (!IsWord(text[i]))
            {
                i++;
                continue;
            }

            while (i < text.Length && IsWord(text[i])) i++;
            // "photo-812" and "a.5" are names, not numbers.
            while (i + 1 < text.Length && text[i] is '-' or '.' or '_' && IsWord(text[i + 1]))
            {
                i++;
                while (i < text.Length && IsWord(text[i])) i++;
            }
        }
    }

    private static bool IsWord(char c) => char.IsLetterOrDigit(c) || c == '_';

    private static bool IsDigit(ReadOnlySpan<char> text, int at) => (uint)at < (uint)text.Length && char.IsAsciiDigit(text[at]);

    private static int Digits(ReadOnlySpan<char> text, int at)
    {
        int end = at;
        while (IsDigit(text, end)) end++;
        return end - at;
    }

    /// <summary>True when a value may end here: no letter or digit follows.</summary>
    private static bool Ends(ReadOnlySpan<char> text, int at) => at >= text.Length || !IsWord(text[at]);

    /// <summary>What begins at this place. Returns its length, or 0.</summary>
    /// <param name="text">The whole text.</param>
    /// <param name="at">The place.</param>
    /// <param name="found">Gets what is found.</param>
    /// <param name="looked">For every sign in <see cref="Closing"/>: up to where there is none.</param>
    private static int At(ReadOnlySpan<char> text, int at, List<FoundValue> found, Span<int> looked)
    {
        char c = text[at];
        int Add(int length, FoundKind kind)
        {
            if (length > 0) found.Add(new FoundValue(at, length, kind));
            return length;
        }

        switch (c)
        {
            case ' ':
                return 0;
            case '"' or '`' or '“' or '„' or '«':
                return Add(Quote(text, at, c switch { '“' or '„' => '”', '«' => '»', _ => c }, looked), FoundKind.Quote);
            case '\'' when at == 0 || !IsWord(text[at - 1]):
                return Add(Quote(text, at, '\'', looked), FoundKind.Quote);
            case '/' or '~' or '\\' or '.' when Path(text, at) is > 0 and var path:
                return Add(path, FoundKind.Path);
            case ':' when Network(text, at) is > 0 and var local:
                return Add(local, FoundKind.Network);
            case '#' when Digits(text, at + 1) is > 0 and var ticket && Ends(text, at + 1 + ticket):
                return Add(1 + ticket, FoundKind.Number);
            case '€' or '$' or '£' or '¥' when IsDigit(text, at + 1):
                return Add(1, FoundKind.Unit);
            case '-' or '+' or '−' when IsDigit(text, at + 1) && (at == 0 || !IsWord(text[at - 1]) && text[at - 1] is not (')' or ']')):
                return Number(text, at, found);
        }

        if (char.IsAsciiHexDigit(c))
        {
            if (Guid(text, at) is > 0 and var guid) return Add(guid, FoundKind.Guid);
            if (Network(text, at) is > 0 and var address) return Add(address, FoundKind.Network);
        }

        if (char.IsAsciiDigit(c))
        {
            if (Date(text, at) is > 0 and var date) return Add(date, FoundKind.Date);
            if (Version(text, at) is > 0 and var version) return Add(version, FoundKind.Version);
            return Number(text, at, found);
        }

        if (c is 'v' or 'V' && IsDigit(text, at + 1) && Version(text, at) is > 0 and var named) return Add(named, FoundKind.Version);
        return char.IsLetter(c) || c == '_' ? Word(text, at, found) : 0;
    }

    // ------------------------------------------------------------------ words

    private static int Word(ReadOnlySpan<char> text, int at, List<FoundValue> found)
    {
        int end = at;
        while (end < text.Length && (IsWord(text[end]) || (text[end] is '-' or '.' && end + 1 < text.Length && IsWord(text[end + 1])))) end++;
        int Add(int length, FoundKind kind)
        {
            if (length > 0) found.Add(new FoundValue(at, length, kind));
            return length;
        }

        ReadOnlySpan<char> rest = text[end..], word = text[at..end];
        if (rest.StartsWith("://") && rest.Length > 3 && !char.IsWhiteSpace(rest[3])) return Add(Address(text, at), FoundKind.Address);
        if (word.StartsWith("www.") && word.Length > 6) return Add(Address(text, at), FoundKind.Address);
        if (word.Length == 1 && rest.Length > 1 && rest[0] == ':' && rest[1] is '\\' or '/' && Path(text, at) is > 0 and var drive) return Add(drive, FoundKind.Path);
        if (rest.Length > 1 && rest[0] == '@' && char.IsLetterOrDigit(rest[1]))
        {
            int last = end + 1;
            while (last < text.Length && (IsWord(text[last]) || text[last] is '-' or '.')) last++;
            while (text[last - 1] is '-' or '.') last--;
            if (text[(end + 1)..last].Contains('.')) return Add(last - at, FoundKind.Email);
        }

        if (rest.Length > 1 && rest[0] is '/' or '\\' && IsWord(rest[1]) && Path(text, at) is > 0 and var path) return Add(path, FoundKind.Path);
        if (rest.Length > 1 && rest[0] == '=' && !char.IsWhiteSpace(rest[1]) && rest[1] != '=') return Add(end + 1 - at, FoundKind.Name);
        FoundKind? kind = word switch
        {
            "true" or "false" or "True" or "False" or "TRUE" or "FALSE" or "null" or "NULL" => FoundKind.Literal,
            "ERROR" or "ERR" or "FATAL" or "CRITICAL" or "CRIT" or "FAIL" or "FAILED" => FoundKind.Bad,
            "WARN" or "WARNING" or "WRN" => FoundKind.Doubt,
            "OK" or "PASS" or "PASSED" or "SUCCESS" or "DONE" => FoundKind.Good,
            "INFO" or "INF" or "NOTICE" => FoundKind.Note,
            "DEBUG" or "DBG" or "TRACE" or "TRC" or "VERBOSE" => FoundKind.Detail,
            _ => null,
        };
        return kind is { } known && Ends(text, end) ? Add(end - at, known) : 0;
    }

    /// <summary>A text in quotes, on one line. An apostrophe as in "don't" is not the end.</summary>
    private static int Quote(ReadOnlySpan<char> text, int at, char close, Span<int> looked)
    {
        const int Most = 1000; // a longer one is a sign that stands alone
        ref int from = ref looked[Closing.IndexOf(close)];
        int i = Math.Max(at + 1, from); // many signs that open and none that closes: every place is looked at once
        for (; i < Math.Min(text.Length, at + Most) && text[i] != '\n'; i++)
        {
            if (text[i] == '\\') i++;
            else if (text[i] == close && (close != '\'' || Ends(text, i + 1))) return i > at + 1 ? i + 1 - at : 0;
        }

        from = i;
        return 0;
    }

    /// <summary>"https://example.com/a?b=1". A point or a bracket at the end belongs to the sentence.</summary>
    private static int Address(ReadOnlySpan<char> text, int at)
    {
        int end = at, open = 0;
        while (end < text.Length && !char.IsWhiteSpace(text[end]) && !char.IsControl(text[end]) && text[end] is not ('"' or '\'' or '<' or '>' or '`' or '|'))
        {
            if (text[end] == '(') open++;
            if (text[end] == ')' && open-- == 0) break;
            end++;
        }

        while (end > at && text[end - 1] is '.' or ',' or ';' or ':' or '!' or '?' or ']' or '}') end--;
        return end - at;
    }

    /// <summary>
    /// "/etc/hosts", "~/work", "./run.sh", "C:\Data", "\\server\files" and "src/App.cs:12". Words with a slash between them
    /// such as "and/or" are not a path, so a path that begins with a name needs a file with an ending or two slashes.
    /// </summary>
    private static int Path(ReadOnlySpan<char> text, int at)
    {
        ReadOnlySpan<char> start = text[at..];
        bool named = char.IsLetterOrDigit(start[0]) || start[0] == '_';
        bool drive = named && start.Length > 2 && start[1] == ':' && start[2] is '\\' or '/';
        if (drive) named = false;
        else if (start[0] == '.' && !start.StartsWith("./") && !start.StartsWith("../") && !start.StartsWith(".\\") && !start.StartsWith("..\\")) return 0;
        else if (start[0] == '~' && !start.StartsWith("~/")) return 0;
        else if (start[0] == '\\' && !start.StartsWith("\\\\")) return 0;
        else if (start[0] is '/' or '\\' && at > 0 && (IsWord(text[at - 1]) || text[at - 1] is ')' or '/' or '<' or '*')) return 0;
        else if (start[0] == '/' && (start.Length < 2 || (!IsWord(start[1]) && start[1] != '.'))) return 0;

        int end = at + (drive ? 2 : 0), slashes = 0, point = -1;
        while (end < text.Length && (IsWord(text[end]) || text[end] is '/' or '\\' or '.' or '-' or '~' or '+' or '@' or '%' or '#'))
        {
            if (text[end] is '/' or '\\') (slashes, point) = (slashes + 1, -1);
            else if (text[end] == '.' && end > at) point = end;
            end++;
        }

        while (end > at && text[end - 1] is '.' or '%' or '+') end--;
        if (end - at < 2 || slashes == 0) return 0;
        bool ending = point > 0 && end - point is > 1 and <= 9 && char.IsLetter(text[point + 1]);
        if (named && !ending && slashes < 2) return 0;
        // The place in a file: "App.cs:12" or "App.cs:12:5".
        for (int i = 0; ending && i < 2 && end < text.Length && text[end] == ':' && Digits(text, end + 1) is > 0 and var line; i++) end += 1 + line;
        return end - at;
    }

    // ------------------------------------------------------------------ numbers

    /// <summary>"12", "-3.5", "1,234.5", "0xff", "1e-5" and "42%", and a unit behind it.</summary>
    private static int Number(ReadOnlySpan<char> text, int at, List<FoundValue> found)
    {
        int end = at + (char.IsAsciiDigit(text[at]) ? 0 : 1);
        if (text[end] == '0' && end + 2 < text.Length && text[end + 1] is 'x' or 'X' && char.IsAsciiHexDigit(text[end + 2]))
        {
            end += 2;
            while (end < text.Length && char.IsAsciiHexDigit(text[end])) end++;
            if (!Ends(text, end)) return 0;
            found.Add(new FoundValue(at, end - at, FoundKind.Number));
            return end - at;
        }

        end += Digits(text, end);
        for (int groups = 0; groups < 20 && end < text.Length && text[end] is '.' or ',' or '_' && IsDigit(text, end + 1); groups++) end += 1 + Digits(text, end + 1);
        if (end < text.Length && text[end] is 'e' or 'E')
        {
            int power = end + (end + 1 < text.Length && text[end + 1] is '+' or '-' ? 2 : 1);
            if (Digits(text, power) is > 0 and var digits && Ends(text, power + digits)) end = power + digits;
        }

        // The unit stands directly behind the number or after one space.
        int from = end < text.Length && text[end] is ' ' or '\u00a0' or '\u202f' ? end + 1 : end, unit = 0;
        char first = from < text.Length ? text[from] : '\0';
        foreach (string name in Units)
        {
            if (name[0] == first && name.Length > unit && text[from..].StartsWith(name) && (from == end || StandsAlone(name)) &&
                (!IsWord(name[^1]) || Ends(text, from + name.Length)) && !(from + name.Length < text.Length && text[from + name.Length] is '/' or '-' && from + name.Length + 1 < text.Length && IsWord(text[from + name.Length + 1]))) unit = name.Length;
        }

        if (unit == 0 && !Ends(text, end)) return 0; // "3rd" and "7zip" are words
        if (unit == 0 && end + 1 < text.Length && text[end] == '-' && char.IsLetter(text[end + 1])) return 0; // "64-bit"
        found.Add(new FoundValue(at, end - at, FoundKind.Number));
        if (unit == 0) return end - at;
        found.Add(new FoundValue(from, unit, FoundKind.Unit));
        return from + unit - at;
    }

    /// <summary>"2026-05-04", "2026-05-04T09:12:07.5Z", "04.05.2026", "09:12" and "09:12:07".</summary>
    private static int Date(ReadOnlySpan<char> text, int at)
    {
        int first = Digits(text, at), end = at + first;
        if (first == 4 && end < text.Length && text[end] is '-' or '/' && Two(text, end + 1, 12) && end + 3 < text.Length && text[end + 3] == text[end] && Two(text, end + 4, 31))
        {
            end += 6;
        }
        else if (first is 1 or 2 && end < text.Length && text[end] == '.' && Digits(text, end + 1) is > 0 and < 3 and var month
            && end + 1 + month < text.Length && text[end + 1 + month] == '.' && Digits(text, end + 2 + month) == 4)
        {
            end += month + 6;
        }
        else
        {
            return Time(text, at) is > 0 and var time && Ends(text, at + time) ? time : 0;
        }

        if (end + 1 < text.Length && text[end] is 'T' or ' ' && Time(text, end + 1) is > 0 and var clock) end += 1 + clock;
        return Ends(text, end) ? end - at : 0;
    }

    private static bool Two(ReadOnlySpan<char> text, int at, int most) =>
        Digits(text, at) == 2 && (text[at] - '0') * 10 + text[at + 1] - '0' <= most;

    private static int Time(ReadOnlySpan<char> text, int at)
    {
        if (!Two(text, at, 24) || at + 2 >= text.Length || text[at + 2] != ':' || !Two(text, at + 3, 59)) return 0;
        int end = at + 5;
        if (end < text.Length && text[end] == ':' && Two(text, end + 1, 60)) end += 3;
        if (end < text.Length && text[end] is '.' or ',' && IsDigit(text, end + 1)) end += 1 + Digits(text, end + 1);
        if (end < text.Length && text[end] == 'Z') end++;
        else if (end < text.Length && text[end] is '+' or '-' && Two(text, end + 1, 14)) end += 3 + (end + 3 < text.Length && text[end + 3] == ':' && Two(text, end + 4, 59) ? 3 : 0);
        return end - at;
    }

    /// <summary>"v2", "v1.4" and "2.4.1-beta.2+a1b2": without the "v" it needs three numbers.</summary>
    private static int Version(ReadOnlySpan<char> text, int at)
    {
        bool named = text[at] is 'v' or 'V';
        int end = at + (named ? 1 : 0), numbers = 1;
        end += Digits(text, end);
        while (end < text.Length && text[end] == '.' && IsDigit(text, end + 1))
        {
            end += 1 + Digits(text, end + 1);
            numbers++;
        }

        if (numbers < (named ? 1 : 3)) return 0;
        for (int parts = 0; parts < 5 && end + 1 < text.Length && text[end] is '-' or '+' && char.IsLetterOrDigit(text[end + 1]); parts++)
        {
            end++;
            while (end < text.Length && (char.IsAsciiLetterOrDigit(text[end]) || (text[end] is '.' && end + 1 < text.Length && char.IsAsciiLetterOrDigit(text[end + 1])))) end++;
        }

        return Ends(text, end) ? end - at : 0;
    }

    private static int Guid(ReadOnlySpan<char> text, int at)
    {
        const int Length = 36;
        if (at + Length > text.Length || text[at + 8] != '-') return 0;
        for (int i = 0; i < Length; i++)
        {
            if (i is 8 or 13 or 18 or 23 ? text[at + i] != '-' : !char.IsAsciiHexDigit(text[at + i])) return 0;
        }

        return Ends(text, at + Length) ? Length : 0;
    }

    /// <summary>"10.0.0.7", "10.0.0.7:8080", "10.0.0.0/8", "::1" and "fe80::1c2a".</summary>
    private static int Network(ReadOnlySpan<char> text, int at)
    {
        int end = at, parts = 0;
        while (Digits(text, end) is >= 1 and <= 3 and var digits && (digits < 3 || int.Parse(text.Slice(end, digits)) <= 255))
        {
            end += digits;
            if (++parts == 4 || end >= text.Length || text[end] != '.') break;
            end++;
        }

        if (parts == 4 && !(end + 1 < text.Length && text[end] == '.' && char.IsLetterOrDigit(text[end + 1])))
        {
            if (end < text.Length && text[end] is ':' or '/' && Digits(text, end + 1) is > 0 and <= 5 and var port) end += 1 + port;
            return Ends(text, end) ? end - at : 0;
        }

        // The long kind: groups of hexadecimal digits. Without "::" it has eight of them, else it could be a time.
        if (IsInGroups(text, at)) return 0;
        (end, parts) = (at, 0);
        bool gap = false;
        while (end < text.Length)
        {
            int digits = 0;
            while (end + digits < text.Length && char.IsAsciiHexDigit(text[end + digits])) digits++;
            if (digits > 4 || parts == 8) return 0;
            if (digits > 0) parts++;
            end += digits;
            if (end >= text.Length || text[end] != ':') break;
            if (end + 1 < text.Length && text[end + 1] == ':')
            {
                if (gap) return 0;
                gap = true;
                end += 2;
                continue;
            }

            if (digits == 0 || end + 1 >= text.Length || !char.IsAsciiHexDigit(text[end + 1])) break;
            end++;
        }

        return (gap ? parts is > 0 and < 8 : parts == 8) && Ends(text, end) ? end - at : 0;
    }

    /// <summary>True behind a group and a colon: the groups were already looked at from the first one, and they are no address.</summary>
    private static bool IsInGroups(ReadOnlySpan<char> text, int at)
    {
        if (at < 2 || text[at] == ':' || text[at - 1] != ':') return false;
        int start = at - 1;
        while (start > 0 && at - start <= 5 && char.IsAsciiHexDigit(text[start - 1])) start--;
        return at - 1 - start is >= 1 and <= 4 && (start == 0 || !(IsWord(text[start - 1]) || text[start - 1] is '.' or '-'));
    }
}
