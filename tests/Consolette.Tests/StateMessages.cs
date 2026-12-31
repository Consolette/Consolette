using System.Text;
using System.Text.RegularExpressions;
using Xunit;

namespace Consolette.Tests;

/// <summary>Reads what a program has said about itself (OSC 7501), as strictly as the protocol says it. A terminal throws a wrong message away.</summary>
internal static partial class StateMessages
{
    /// <summary>The messages one after the other, for example "working 40% Copy", "blocked question Name" and "clear".</summary>
    public static List<string> In(string codes) => [.. Code().Matches(codes).Select(match => Read(match.Groups[1].Value))];

    /// <summary>The same, after this place.</summary>
    public static List<string> After(int start, string codes) => In(codes[start..]);

    private static string Read(string message)
    {
        Assert.True(message.Length + 9 <= 4096, "The message is too long.");
        var parts = new Dictionary<string, string>();
        foreach (string part in message.Split(':'))
        {
            int equal = part.IndexOf('=');
            Assert.True(equal > 0, message);
            Assert.True(parts.TryAdd(part[..equal], part[(equal + 1)..]), "Two times the same: " + message);
            Assert.Matches("^[A-Za-z0-9_.,+/=-]+$", part[(equal + 1)..]);
        }

        Assert.True(parts.Remove("state", out string? state), message);
        if (state == "clear")
        {
            Assert.Empty(parts);
            return state;
        }

        Assert.Contains(state, new[] { "idle", "working", "blocked", "done", "error" });
        Assert.True(parts.Remove("app", out string? app), "Every message says the name of the program.");
        Assert.Matches("^[A-Za-z0-9_.+-]{1,32}$", app);
        var words = new List<string> { state };
        if (parts.Remove("kind", out string? kind))
        {
            Assert.Equal("blocked", state);
            Assert.Contains(kind, new[] { "question", "permission", "auth" });
            words.Add(kind);
        }

        if (parts.Remove("progress", out string? progress))
        {
            Assert.Contains(state, new[] { "working", "blocked" });
            Assert.Matches("^([0-9]|[1-9][0-9]|100)$", progress);
            words.Add(progress + "%");
        }

        if (parts.Remove("msg", out string? text)) words.Add(TextOf(text));
        Assert.Empty(parts);
        return string.Join(' ', words);
    }

    private static string TextOf(string encoded)
    {
        byte[] bytes = Convert.FromBase64String(encoded);
        Assert.InRange(bytes.Length, 1, 2048);
        string text = new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(bytes);
        Assert.DoesNotContain(text, char.IsControl);
        return text;
    }

    [GeneratedRegex(@"\x1b\]7501;(.*?)(?:\x1b\\|\x07)", RegexOptions.Singleline)]
    private static partial Regex Code();
}
