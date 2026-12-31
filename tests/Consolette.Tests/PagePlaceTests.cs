using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;

namespace Consolette.Tests;

/// <summary>Who gets a place at the server, and when it is free for somebody else.</summary>
public sealed class PagePlaceTests
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(20);

    private static void Hello()
    {
        string name = UI.Ask("Name");
        UI.Ok($"Hello {name}");
    }

    /// <summary>What wakes a program can also break what it loads for everybody at this moment. So nobody is woken without a need.</summary>
    [Fact]
    public async Task Only_one_program_is_woken_for_one_place()
    {
        var woken = new ConcurrentQueue<string>();
        await using PageHost host = await PageHost.Start(() =>
        {
            string name = UI.Ask("Name");
            try
            {
                UI.Say($"Hello {name}");
                Thread.Sleep(Timeout.Infinite);
            }
            finally
            {
                woken.Enqueue(name);
            }
        }, server => server.MaxPeople(2));
        foreach (string name in new[] { "Ann", "Evan" })
        {
            using PageClient page = await host.Open();
            await page.Sees("? Name");
            await page.Types(name + "\r");
            await page.Sees("Hello " + name);
            await page.Leaves();
            await Task.Delay(50); // one after the other, also for a clock that counts in steps
        }

        using PageClient ian = await host.Open();
        await ian.Sees("? Name");
        await Task.Delay(100);
        Assert.Equal(["Ann"], woken); // she has been away for the longest time
        using PageClient lea = await host.Open();
        await lea.Sees("? Name");
        Assert.Equal(["Ann", "Evan"], woken);
    }

    /// <summary>The page of a phone in a pocket can come back and see the end, but not when somebody else needs the place.</summary>
    [Fact]
    public async Task A_program_that_is_over_makes_room_when_its_page_is_lost()
    {
        int people = 0;
        using var goes = new ManualResetEventSlim();
        await using PageHost host = await PageHost.Start(() =>
        {
            bool isFirst = Interlocked.Increment(ref people) == 1;
            UI.Say(isFirst ? "Hello Ann" : "Hello Evan");
            if (isFirst) goes.Wait();
        }, server => server.MaxPeople(1));
        using PageClient ann = await host.Open();
        await ann.Sees("Hello Ann");
        await ann.Breaks();
        using (PageClient ian = await host.Open()) Assert.Equal(4002, await ian.Ends()); // her program still runs, and she can come back
        goes.Set();
        for (long end = Environment.TickCount64 + 10_000; ; await Task.Delay(50))
        {
            using PageClient evan = await host.Open();
            if (await evan.Ends() == 1000)
            {
                Assert.Contains("Hello Evan", evan.Text);
                break;
            }

            Assert.True(Environment.TickCount64 < end, "Nobody gets the place.");
        }

        using PageClient late = await ann.ComesBack();
        Assert.Equal(4006, await late.Ends());
    }

    /// <summary>The page shows the end and the button to start again before the server knows that the end has arrived.</summary>
    [Fact]
    public async Task Somebody_who_starts_again_at_once_gets_the_own_place()
    {
        await using PageHost host = await PageHost.Start(Hello, server => server.MaxPeople(1));
        using PageClient ann = await host.Open();
        await ann.Sees("? Name");
        ann.IsMute = true; // a slow line: she sees the end, and her answer comes later
        await ann.Types("Ann\r");
        Assert.Equal(1000, await ann.Ends());
        using PageClient again = await host.Open();
        Task sees = again.Sees("? Name"), ends = again.Ends();
        await Task.WhenAny(ends, Task.Delay(200));
        Assert.False(ends.IsCompleted, "All places are taken.");
        await ann.Leaves();
        await sees;
    }

    [Fact]
    public async Task Somebody_can_start_again_many_times()
    {
        await using PageHost host = await PageHost.Start(Hello, server => server.MaxPeople(1));
        for (int i = 0; i < 30; i++)
        {
            using PageClient ann = await host.Open();
            await Task.WhenAny(ann.Sees("? Name"), ann.Ends());
            Assert.Contains("? Name", ann.Text);
            await ann.Types("Ann\r");
            Assert.Equal(1000, await ann.Ends());
        }
    }

    /// <summary>A page that never says that it has the end keeps its place for a moment, and nobody waits longer for it.</summary>
    [Fact]
    public async Task A_page_that_does_not_answer_keeps_nobody_waiting_for_long()
    {
        await using PageHost host = await PageHost.Start(Hello, server => server.MaxPeople(1));
        using PageClient ann = await host.Open();
        await ann.Sees("? Name");
        ann.IsMute = true;
        await ann.Types("Ann\r");
        Assert.Equal(1000, await ann.Ends());
        using PageClient evan = await host.Open();
        Assert.Equal(4002, await evan.Ends());
    }

    /// <summary>A container has a limit for threads, and other programs of this computer need some too.</summary>
    [Fact]
    public async Task Without_a_thread_for_the_program_its_place_is_free_again()
    {
        bool hasNone = true;
        await using PageHost host = await PageHost.Start(Hello, server => server.MaxPeople(1).Starts = thread =>
        {
#pragma warning disable CA2201 // This is what .NET throws then.
            if (hasNone) throw new OutOfMemoryException("There are no more threads.");
#pragma warning restore CA2201
            thread.Start();
        });
        using PageClient ann = await host.Open();
        Assert.Equal(4001, await ann.Ends());
        Assert.Contains("There are no more threads.", host.Console);
        hasNone = false;
        for (long end = Environment.TickCount64 + 10_000; ; await Task.Delay(20)) // it is free as soon as her page is gone
        {
            using PageClient evan = await host.Open();
            if (await Task.WhenAny(evan.Sees("? Name"), evan.Ends()) is Task<PageClient>) break;
            Assert.True(Environment.TickCount64 < end, "Nobody gets the place.");
        }
    }

    /// <summary>Somebody without the key can still open connections and say nothing.</summary>
    [Fact]
    public async Task Silent_connections_do_not_keep_the_others_out()
    {
        await using PageHost host = await PageHost.Start(Hello);
        var silent = new List<TcpClient>();
        try
        {
            for (int i = 0; i < 300; i++)
            {
                var one = new TcpClient();
                silent.Add(one);
                await one.ConnectAsync(IPEndPoint.Parse(host.Host));
            }

            long begun = Environment.TickCount64;
            using PageClient ann = await host.Open();
            await ann.Sees("? Name");
            Assert.True(Environment.TickCount64 - begun < 8000, "She has waited until the others had to go."); // they have ten seconds for their first word
        }
        finally
        {
            foreach (TcpClient one in silent) one.Dispose();
        }
    }

    [Fact]
    public async Task Somebody_who_comes_while_the_server_ends_does_not_stay()
    {
        using var goes = new ManualResetEventSlim();
        PageHost host = await PageHost.Start(() =>
        {
            UI.Say("Hello");
            for (long end = Environment.TickCount64 + 20_000; !goes.IsSet && Environment.TickCount64 < end;) Thread.SpinWait(1000); // nothing can wake it
        });
        using PageClient ann = await host.Open();
        await ann.Sees("Hello");
        using var late = new ClientWebSocket();
        late.Options.SetRequestHeader("Origin", "http://" + host.Host);
        await late.ConnectAsync(new Uri($"ws://{host.Host}/terminal"), CancellationToken.None);
        Task ends = host.Ends();
        Assert.Equal(4005, await ann.Ends()); // everybody has heard it, and the server waits for her program
        await late.SendAsync(Encoding.UTF8.GetBytes("start 60 12 dark full -"), WebSocketMessageType.Text, true, CancellationToken.None);
        var buffer = new byte[4096];
        while ((await late.ReceiveAsync(buffer, CancellationToken.None).WaitAsync(Limit)).MessageType != WebSocketMessageType.Close)
        {
        }

        Assert.Equal(4005, (int?)late.CloseStatus);
        goes.Set();
        await ends;
    }

    /// <summary>What a program does not end by itself gets a last picture at its end, and that one is for the same person as all others.</summary>
    [Fact]
    public async Task The_last_picture_is_for_the_same_person()
    {
        using var goes = new ManualResetEventSlim();
        await using PageHost host = await PageHost.Start(() =>
        {
            UI.Culture = new CultureInfo(string.Empty) { NumberFormat = { NumberDecimalSeparator = "," } };
            var price = new Price { Value = 1.5 };
            _ = UI.Live(price);
            goes.Wait();
            price.Value = 2.5;
        });
        using PageClient ann = await host.Open();
        await ann.Sees("1,5");
        goes.Set();
        Assert.Equal(1000, await ann.Ends());
        Assert.Contains("2,5", ann.Text);
        Assert.Equal("", host.Console);
    }

    private sealed class Price : UiPart
    {
        public double Value { get; set; }

        protected override UiComponent Build() => UI.Line(Value.ToString("0.0", UI.Culture));
    }
}
