using System.Runtime.CompilerServices;
using System.Text;
using Consolette.Rendering;
using Xunit;

namespace Consolette.Tests;

/// <summary>Links and combined characters in a program that runs for weeks and shows millions of them.</summary>
public class LongRunTests
{
    [Fact]
    public void Every_link_stays_a_link()
    {
        for (int i = 0; i < 70_000; i++) Order(i).ToAnsi(20);
        Assert.Contains(";https://shop.example/orders/65534\x1b\\", Order(65_534).ToAnsi(20), StringComparison.Ordinal);
        Assert.Contains(";https://shop.example/orders/70000\x1b\\", Order(70_000).ToAnsi(20), StringComparison.Ordinal);
    }

    [Fact]
    public void One_picture_can_have_more_links_than_that()
    {
        const int Rows = 80_000;
        var buffer = ScreenBuffer.Create(5, Rows);
        for (int i = 0; i < Rows; i++) buffer.WriteText(0, i, "order", UiStyle.Plain.Link($"https://shop.example/many/{i}"));
        GC.Collect();
        GC.WaitForPendingFinalizers();
        for (int i = 0; i < Rows; i += 997) Assert.Equal($"https://shop.example/many/{i}", buffer.ReadCell(2, i).Style.LinkAddress);
        string[] rows = ScreenText.Ansi(buffer, ColorMode.TrueColor).Split('\n');
        for (int i = 0; i < Rows; i += 997) Assert.Contains($"/many/{i}\x1b\\", rows[i], StringComparison.Ordinal);
    }

    [Fact]
    public void A_style_keeps_its_link_for_ever()
    {
        UiStyle docs = UiStyle.Plain.Link("https://shop.example/docs");
        ScreenBuffer old = Drawn(docs);
        string first = ScreenText.Ansi(old, ColorMode.TrueColor);
        for (int round = 0; round < 3; round++)
        {
            for (int i = 0; i < 30_000; i++) Order(i + round * 30_000).ToAnsi(20);
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.Equal("https://shop.example/docs", docs.LinkAddress);
        Assert.Equal(first, ScreenText.Ansi(old, ColorMode.TrueColor));
        ScreenBuffer again = Drawn(docs);
        var diff = new FrameDiff();
        diff.Compute(old, again, ColorMode.TrueColor);
        Assert.Equal(0, diff.Length); // the same picture, so nothing is written

        static ScreenBuffer Drawn(UiStyle style)
        {
            var buffer = ScreenBuffer.Create(10, 1);
            buffer.WriteText(0, 0, "docs", style);
            return buffer;
        }
    }

    [Fact]
    public void Links_that_nobody_uses_any_more_need_no_memory()
    {
        AssertNothingIsLost(Many);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Many(int round)
        {
            for (int i = 0; i < 200_000; i++) UiStyle.Plain.Link($"https://shop.example/a/quite/long/address/of/an/order/{round}/{i}");
        }
    }

    [Fact]
    public void One_picture_that_is_written_over_again_and_again_keeps_only_what_it_shows()
    {
        var buffer = ScreenBuffer.Create(20, 2);
        buffer.WriteText(0, 1, "first", UiStyle.Plain.Link("https://shop.example/first"));
        AssertNothingIsLost(round =>
        {
            for (int i = 0; i < 200_000; i++) buffer.WriteText(0, 0, "order", UiStyle.Plain.Link($"https://shop.example/a/quite/long/address/over/{round}/{i}"));
        });
        Assert.Equal("https://shop.example/first", buffer.ReadCell(4, 1).Style.LinkAddress);
        Assert.EndsWith("/199999", buffer.ReadCell(4, 0).Style.LinkAddress, StringComparison.Ordinal);
    }

    /// <summary>
    /// The number is the memory of the whole process, and on a busy computer something else can need some for a moment. Memory that is
    /// really lost is lost in every round, so all three have to be too much. Every round needs new addresses: an old one that was lost is
    /// still known and would need nothing.
    /// </summary>
    private static void AssertNothingIsLost(Action<int> twoHundredThousandLinks)
    {
        var rounds = new List<string>();
        for (int round = 0; round < 3; round++)
        {
            FillTables();
            long before = Used();
            twoHundredThousandLinks(round);
            long more = Used() - before;
            if (more < 2_000_000) return;
            rounds.Add($"{more:N0}");
        }

        Assert.Fail($"{string.Join(", ", rounds)} bytes more after 200,000 links each");
    }

    /// <summary>
    /// 200,000 links live at the same time, so the tables have their full size before something is measured. Without it they grow while
    /// a busy computer is late with the garbage, and that looks like lost memory. Links that are really lost need 50 MB.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void FillTables()
    {
        UiStyle[] all = [.. Enumerable.Range(0, 200_000).Select(i => UiStyle.Plain.Link($"https://shop.example/all/at/once/{i}"))];
        GC.KeepAlive(all);
    }

    /// <summary>The memory is put together before it is counted. Without that the holes between the objects count too, now and then 16 MB of them.</summary>
    private static long Used()
    {
        for (int i = 0; i < 4; i++)
        {
            GC.WaitForPendingFinalizers();
            GC.Collect(GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true);
        }

        return GC.GetTotalMemory(forceFullCollection: false);
    }

    [Fact]
    public void A_link_goes_from_one_picture_into_another()
    {
        ScreenBuffer copy = Copied();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        for (int i = 0; i < 9000; i++) _ = UiStyle.Plain.Link($"https://shop.example/other/{i}");
        Assert.Equal("https://shop.example/copied", copy.ReadCell(1, 0).Style.LinkAddress);
        Assert.Equal("https://shop.example/copied", copy.ReadCell(1, 1).Style.LinkAddress);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static ScreenBuffer Copied()
        {
            var one = ScreenBuffer.Create(4, 1);
            one.WriteText(0, 0, "link", UiStyle.Plain.Link("https://shop.example/copied"));
            var other = ScreenBuffer.Create(4, 2);
            other.Copy(one, 0, 0);
            for (int x = 0; x < 4; x++) other.Put(x, 1, one.ReadCell(x, 0));
            return other;
        }
    }

    [Fact]
    public void A_recording_keeps_its_links()
    {
        Recording recording = UI.Test(() =>
        {
            for (int i = 0; i < 3000; i++) UI.Print(UI.Line().Link($"order {i}", $"https://shop.example/recorded/{i}"));
        }, width: 40, height: 4);
        GC.Collect();
        GC.WaitForPendingFinalizers();
        string html = recording.ToHtml();
        for (int i = 0; i < 3000; i += 271) Assert.Contains($"href=\"https://shop.example/recorded/{i}\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Combined_characters_are_right_after_very_many_others()
    {
        // Every letter with every accent, and then with two of them.
        var buffer = ScreenBuffer.Create(4, 1);
        int count = 0;
        for (int letter = 0x4E00; letter < 0x4E00 + 700; letter++)
        {
            for (int mark = 0x300; mark < 0x364; mark++)
            {
                if (mark == 0x34F) continue;
                string one = $"{(char)letter}{(char)mark}", two = one + '\u0323';
                buffer.WriteText(0, 0, one, default);
                Assert.Equal(one, buffer.ReadCell(0, 0).Text);
                buffer.WriteText(0, 0, two, default);
                Assert.Equal(two, buffer.ReadCell(0, 0).Text);
                count += 2;
            }
        }

        Assert.True(count > 130_000);
        const string Text = "🇩🇪 👨‍🚀 👍🏽 ❤️ é 1️⃣ 👨‍👩‍👧‍👦 กำ้ ẋ̧̣";
        Assert.Equal(Text, UI.Line(Text).ToText());
        Assert.Contains("👨‍🚀", UI.Line(Text).ToAnsi(), StringComparison.Ordinal);
        Assert.Contains("👨‍🚀", UI.Line(Text).ToHtml().Replace("&#128104;", "👨").Replace("&#128640;", "🚀"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_cell_stays_small() => Assert.Equal(20, Unsafe.SizeOf<Cell>());

    [Fact]
    public void Several_threads_can_make_links_at_the_same_time()
    {
        int wrong = 0;
        Parallel.For(0, 40_000, i =>
        {
            string address = $"https://shop.example/thread/{i % 5000}";
            if (!UI.Line().Link("order", address).ToAnsi(20).Contains($";{address}\x1b\\", StringComparison.Ordinal)) Interlocked.Increment(ref wrong);
            if (i % 9000 == 0) GC.Collect();
        });
        Assert.Equal(0, wrong);
    }

    private static StyledLine Order(int number) => UI.Line().Link("order", $"https://shop.example/orders/{number}");
}
