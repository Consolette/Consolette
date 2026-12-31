using System.Diagnostics;
using System.Text;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Keys that wait until somebody reads them. Over a connection there can be a million of them, and somebody can send them on purpose.</summary>
public sealed class KeyQueueTests
{
    private static ConsoleKeyInfo Key(char letter) => new(letter, KeyDecoder.KeyOf(letter), false, false, false);

    private static readonly ConsoleKeyInfo CtrlC = new('\x03', ConsoleKey.C, false, false, true);

    [Fact]
    public void Keys_come_out_in_the_order_in_which_they_came()
    {
        var chance = new Random(7);
        var queue = new KeyQueue();
        var wanted = new List<ConsoleKeyInfo>(); // the same, written in the simplest way
        for (int step = 0; step < 60_000; step++)
        {
            ConsoleKeyInfo Any() => chance.Next(20) == 0 ? CtrlC : Key((char)('a' + chance.Next(26)));
            switch (chance.Next(step / 5000 % 2 == 0 ? 6 : 14)) // it grows for a while, then it gets empty
            {
                case 0 or 1 or 2:
                    ConsoleKeyInfo key = Any();
                    queue.Add(key);
                    wanted.Add(key);
                    break;
                case 3 when chance.Next(10) == 0:
                    ConsoleKeyInfo[] early = [.. Enumerable.Range(0, chance.Next(5)).Select(_ => Any())];
                    queue.PutBack(early);
                    wanted.InsertRange(0, early);
                    break;
                case 4 when chance.Next(500) == 0:
                    Assert.Equal(wanted, queue.TakeAll());
                    wanted.Clear();
                    break;
                default:
                    if (wanted.Count == 0) break;
                    Assert.Equal(wanted[0], queue.First);
                    Assert.Equal(wanted[0], queue.Next());
                    wanted.RemoveAt(0);
                    break;
            }

            Assert.Equal((wanted.Count, wanted.Count(PromptLoop.IsCtrlC)), (queue.Count, queue.CtrlC));
        }

        Assert.Equal(wanted, queue.TakeAll());
        Assert.Equal((0, 0, null), (queue.Count, queue.CtrlC, queue.First));
    }

    /// <summary>In parts, as they come over a network.</summary>
    private static StreamKeys Sent(string text, int part = 4096)
    {
        var keys = new StreamKeys();
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        for (int at = 0; at < bytes.Length; at += part) keys.Take(bytes.AsSpan(at, Math.Min(part, bytes.Length - at)), whole: false);
        return keys;
    }

    /// <summary>What goes through all keys for every key needs minutes for this and not some milliseconds.</summary>
    private static T Soon<T>(Func<T> work)
    {
        var time = Stopwatch.StartNew();
        T value = work();
        Assert.True(time.Elapsed.TotalSeconds < 5, $"took {time.Elapsed.TotalSeconds:0.0} s");
        return value;
    }

    [Theory]
    [InlineData(4096)]
    [InlineData(3_000_000)] // a page of UI.Serve sends a paste as one message
    public void A_long_text_does_not_make_every_key_slow(int part)
    {
        StreamKeys keys = Soon(() => Sent(new string('a', 2_000_000) + "\x03" + "bc", part));
        Assert.Equal(0, Soon(() => Enumerable.Range(0, 20_000).Count(_ => keys.TryReadNow(out ConsoleKeyInfo _)))); // Ctrl+C waits for the one who ends the work
        Soon(() =>
        {
            keys.DropCtrlC();
            return true;
        });
        Assert.True(keys.TryReadNow(out ConsoleKeyInfo b) && keys.TryReadNow(out ConsoleKeyInfo c) && !keys.TryReadNow(out _) && (b.KeyChar, c.KeyChar) == ('b', 'c'));
    }

    [Fact]
    public void A_code_without_an_end_ends_all_the_same()
    {
        var decoder = new KeyDecoder { TellsMouse = true };
        decoder.Add("\e[<"u8);
        for (int i = 0; i < 1000; i++) decoder.Add("0000000000"u8);
        decoder.Add("x"u8);
        ConsoleKeyInfo last = default;
        while (decoder.HasKey) last = decoder.Next();
        Assert.Equal('x', last.KeyChar); // and not the last letter of a code with 10,000 signs, which nobody would ever see
    }

    // ---------- a line over a connection ----------

    private static string? Line(string typed, bool secret = true)
    {
        StreamKeys keys = Sent(typed);
        keys.End();
        return RemoteLine.Read(new MemoryScreen(80, 4), keys, secret, "Name", CancellationToken.None);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_long_line_is_taken_back_at_once(bool secret)
    {
        foreach (string sign in new[] { "a", "日" })
        {
            string line = string.Concat(Enumerable.Repeat(sign, 60_000));
            Assert.Equal("Ann", Soon(() => Line(line + "\x15" + "Ann\r", secret)));
            Assert.Equal(sign, Soon(() => Line(line + new string('\x7f', 59_999) + "\r", secret)));
        }
    }

    [Fact]
    public void A_line_ends_somewhere()
    {
        Assert.Equal(65_536, Line(new string('a', 70_000) + "\r")!.Length);
        Assert.Equal(new string('a', 65_535), Line(new string('a', 70_000) + "\x7f\r"));
    }

    [Theory]
    [InlineData("Evan")]
    [InlineData("名前 Ann 日本")]
    [InlineData("e\u0301a\u0308o\u0302\u0323")]
    [InlineData("👍🏽👨‍👩‍👧‍👦🇭🇷🇬🇧❤️1️⃣")]
    [InlineData("नमस्ते กำ ที่นี่ ශ්‍රී")]
    [InlineData("a👍b日c🇬🇧")]
    public void Backspace_takes_one_sign(string text)
    {
        var signs = new List<string>();
        for (int at = 0, length; at < text.Length; at += length)
        {
            length = CharacterWidth.NextCluster(text.AsSpan(at), out _);
            signs.Add(text.Substring(at, length));
        }

        for (int count = 0; count <= signs.Count + 1; count++)
            Assert.Equal(string.Concat(signs.Take(Math.Max(0, signs.Count - count))), Line(text + new string('\x7f', count) + "\r"));
    }
}
