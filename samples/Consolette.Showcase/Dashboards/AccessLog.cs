using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Consolette.Playground.Dashboards;

namespace Consolette.Showcase.Dashboards;

/// <summary>
/// Follows the access log of a web server in its usual form: <c>10.0.0.7 - - [30/Dec/2026:14:32:07 +0000] "GET /cart HTTP/1.1" 200 512</c>.
/// A number of seconds at the end, such as <c>$request_time</c>, is the time of the answer.
/// </summary>
public sealed partial class AccessLog(string file)
{
    /// <summary>A log can be very long, and only the last minutes are shown.</summary>
    private const long Enough = 4_000_000;

    private long _read = Math.Max(0, new FileInfo(file).Length - Enough);

    /// <summary>The lines that are new since the last time.</summary>
    public IReadOnlyList<WebRequest> Read()
    {
        if (!File.Exists(file)) // the server is about to begin a new one
        {
            _read = 0;
            return [];
        }

        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (stream.Length < _read) _read = 0; // it has begun one in the meantime
        stream.Position = _read;
        var bytes = new byte[stream.Length - _read];
        int count = stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
        int end = bytes.AsSpan(0, count).LastIndexOf((byte)'\n') + 1; // the server still writes the last line
        _read += end;
        return [.. Encoding.UTF8.GetString(bytes, 0, end).Split('\n').Select(ToRequest).OfType<WebRequest>()];
    }

    /// <summary>One line, or null when it has another form.</summary>
    internal static WebRequest? ToRequest(string line)
    {
        Match m = Line().Match(line);
        if (!m.Success || !DateTimeOffset.TryParseExact(m.Groups["time"].Value, "dd/MMM/yyyy:HH:mm:ss zzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset time)) return null;
        double seconds = double.TryParse(m.Groups["took"].Value, CultureInfo.InvariantCulture, out double took) ? took : 0;
        return new WebRequest(time.LocalDateTime, m.Groups["method"].Value, m.Groups["page"].Value, int.Parse(m.Groups["answer"].Value, CultureInfo.InvariantCulture), seconds * 1000, m.Groups["from"].Value);
    }

    [GeneratedRegex("""^(?<from>\S+) \S+ \S+ \[(?<time>[^\]]+)\] "(?<method>\S+) (?<page>\S+)[^"]*" (?<answer>\d{3}) .*?(?<took>\d+\.\d+)?\s*$""")]
    private static partial Regex Line();
}
