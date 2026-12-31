using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;

namespace Consolette;

/// <summary>
/// Gives everybody who opens the page a run of the program. It knows two addresses, the page and its web socket, and has nothing else to give:
/// no files, no commands and no way to a shell.
/// </summary>
#pragma warning disable CA1001 // The source of a token and the door have nothing to give back here: no timer and no handle of the system.
internal sealed class PageServer(UiServer settings, Func<CancellationToken, Task?> program, Action<Exception?> tells)
#pragma warning restore CA1001
{
    /// <summary>
    /// So many connections can be there that have not said yet what they want, and each of them has so many milliseconds for it, but only so many as soon
    /// as others wait at the door for them. A whole class can open the page at once, and somebody without the key cannot keep the others out by saying
    /// nothing. Browsers also open some connections only to have them.
    /// </summary>
    private const int MostWaiting = 256, Patience = 10_000, ShortPatience = 1000;

    /// <summary>In milliseconds: the time between two looks at everybody, and the time that programs have to end when the server ends, twice.</summary>
    private const int Pause = 250, Goodbye = 1500;

    /// <summary>So many programs without a person are asked for one place. Some of them hear nothing, and the page should not wait too long.</summary>
    private const int MostWoken = 3;

    private static readonly TimeSpan Alive = TimeSpan.FromSeconds(20);

    private readonly PageGate _gate = new(network: settings.Outside is not null);
    private readonly ConcurrentDictionary<string, PagePerson> _people = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly SemaphoreSlim _places = new(settings.People);
    private readonly LinkedList<(CancellationTokenSource Patience, long Since)> _waiting = []; // the oldest one first. Lock it
    private volatile bool _closes;

    /// <summary>Opens the door and returns when the token is cancelled and everybody has left.</summary>
    /// <param name="opened">Gets the address.</param>
    /// <param name="cancellationToken">Ends the server.</param>
    public async Task Run(Action<string> opened, CancellationToken cancellationToken)
    {
        IPAddress address = settings.Outside ?? IPAddress.Loopback;
        using TcpListener listener = PageAddress.Listen(address, settings.WantedPort);
        opened(PageAddress.Text(address, ((IPEndPoint)listener.LocalEndpoint).Port, _gate.Key));

        Task looks = Look(cancellationToken);
        await Accept(listener, cancellationToken).ConfigureAwait(false);
        listener.Stop();
        await looks.ConfigureAwait(false);

        _closes = true; // who comes in from now on hears it at once
        var all = new List<Task>();
        foreach (PagePerson person in _people.Values)
        {
            person.End(PageEnd.Closed);
            all.Add(person.Over);
        }

        Task ended = Task.WhenAll(all);
        await Task.WhenAny(ended, Task.Delay(Goodbye, CancellationToken.None)).ConfigureAwait(false);
        foreach (PagePerson person in _people.Values) person.Wake();
        await Task.WhenAny(ended, Task.Delay(Goodbye, CancellationToken.None)).ConfigureAwait(false);
        await _stop.CancelAsync().ConfigureAwait(false);
    }

    private async Task Accept(TcpListener listener, CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await MakeRoom(cancellationToken).ConfigureAwait(false);
                _ = Welcome(await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false));
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (SocketException)
            {
                await Task.Delay(100, CancellationToken.None).ConfigureAwait(false); // for example too many open files. The next one can work again
            }
        }
    }

    /// <summary>Waits until another connection can come in. When too many are there, the one that has said nothing for the longest time has to go.</summary>
    private async Task MakeRoom(CancellationToken cancellationToken)
    {
        while (true)
        {
            lock (_waiting)
            {
                if (_waiting.Count < MostWaiting) return;
                (CancellationTokenSource patience, long since) = _waiting.First!.Value;
                if (Environment.TickCount64 - since >= ShortPatience)
                {
                    _waiting.RemoveFirst();
                    _ = patience.CancelAsync();
                    return;
                }
            }

            await Task.Delay(20, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task Look(CancellationToken cancellationToken)
    {
        long maxIdle = settings.Idle == Timeout.InfiniteTimeSpan ? long.MaxValue : (long)settings.Idle.TotalMilliseconds;
        while (!cancellationToken.IsCancellationRequested)
        {
            await Task.Delay(Pause, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            foreach (PagePerson person in _people.Values) person.Look(maxIdle, Environment.TickCount64);
        }
    }

    /// <summary>One connection, from the first byte to the last one.</summary>
    private async Task Welcome(TcpClient client)
    {
        using TcpClient own = client;
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        var waits = new LinkedListNode<(CancellationTokenSource, long)>((patience, Environment.TickCount64));
        lock (_waiting) _waiting.AddLast(waits);
        try
        {
            client.NoDelay = true; // a key is one byte, and it must not wait for more
            Stream stream = client.GetStream();
            patience.CancelAfter(Patience);
            if (await PageRequest.Read(stream, patience.Token).ConfigureAwait(false) is not { } request) return;
            Stands(last: true);
            int answer = AnswerTo(request);
            if (answer != 101)
            {
                await stream.WriteAsync(PageText.Answer(answer, request["Host"], settings.Name, settings.Idle), patience.Token).ConfigureAwait(false);
                client.Client.Shutdown(SocketShutdown.Send);
                // The other side may still send something, and closing now would throw the answer away.
                var rest = new byte[1024];
                while (await stream.ReadAsync(rest, patience.Token).ConfigureAwait(false) > 0)
                {
                }

                return;
            }

            await stream.WriteAsync(Encoding.ASCII.GetBytes(Handshake(request["Sec-WebSocket-Key"]!)), patience.Token).ConfigureAwait(false);
            using var link = new PageLink(WebSocket.CreateFromStream(stream, new WebSocketCreationOptions { IsServer = true, KeepAliveInterval = Alive, KeepAliveTimeout = Alive }));
            string first = await FirstWords(link, patience.Token).ConfigureAwait(false);
            Stands(last: true);
            (PagePerson? person, long got) = await Enter(link, request, first, patience.Token).ConfigureAwait(false);
            Stands(last: false);
            if (person is not null) await person.Listen(link, got).ConfigureAwait(false);
        }
        catch (Exception e) when (PageLink.IsLost(e))
        {
            // Somebody has gone.
        }
        finally
        {
            Stands(last: false);
        }

        // Whoever has said something goes to the end of the line, and in the end out of it.
        void Stands(bool last)
        {
            lock (_waiting)
            {
                if (waits.List is null) return;
                _waiting.Remove(waits);
                if (!last) return;
                waits.Value = (patience, Environment.TickCount64);
                _waiting.AddLast(waits);
            }
        }
    }

    /// <summary>The number of the answer: 101 opens a web socket.</summary>
    private int AnswerTo(PageRequest request)
    {
        if (request.Refused != 0) return request.Refused;
        if (!_gate.KnowsHost(request["Host"])) return 403;
        if (request.Path == "/") return 200;
        if (request.Path != "/terminal") return 404;
        if (!request.WantsSocket || request["Sec-WebSocket-Version"] != "13" || !IsNonce(request["Sec-WebSocket-Key"])) return 426;
        return PageGate.KnowsOrigin(request["Origin"], request["Host"]) ? 101 : 403;
    }

    private static bool IsNonce(string? key)
    {
        Span<byte> bytes = stackalloc byte[18];
        return key is { Length: 24 } && Convert.TryFromBase64String(key, bytes, out int count) && count == 16;
    }

    private static string Handshake(string key)
    {
#pragma warning disable CA5350 // The rules of web sockets say it so. It is no secret, it only shows that the server knows the rules.
        string accept = Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));
#pragma warning restore CA5350
        return $"HTTP/1.1 101 Switching Protocols\r\nUpgrade: websocket\r\nConnection: Upgrade\r\nSec-WebSocket-Accept: {accept}\r\n\r\n";
    }

    /// <summary>The first message of a page. Empty when no page would send it.</summary>
    private static async Task<string> FirstWords(PageLink link, CancellationToken cancellationToken)
    {
        var buffer = new byte[256];
        int count = 0;
        while (true)
        {
            // A message that is too long fills the buffer, and then nothing more can come.
            ValueWebSocketReceiveResult got = await link.Receive(buffer.AsMemory(count), cancellationToken).ConfigureAwait(false);
            count += got.Count;
            if (got.MessageType != WebSocketMessageType.Text || (count == buffer.Length && !got.EndOfMessage)) return string.Empty;
            if (got.EndOfMessage) return Encoding.UTF8.GetString(buffer, 0, count);
        }
    }

    /// <summary>
    /// The first message says what the page wants: a new run of the program, or the one that it had before its connection broke. Without a person as
    /// the result it knows why it gets nothing.
    /// </summary>
    private async Task<(PagePerson? Person, long Got)> Enter(PageLink link, PageRequest request, string first, CancellationToken cancellationToken)
    {
        switch (first.Split(' '))
        {
            case ["start", var columns, var rows, ("light" or "dark") and var light, ("plain" or "full") and var look, var key] when PagePerson.ReadSize(columns, rows) is { } size:
                if (!_gate.Fits(key)) return await Refuse(PageEnd.NoKey).ConfigureAwait(false);
                if (!await TakePlace(cancellationToken).ConfigureAwait(false)) return await Refuse(PageEnd.Full).ConfigureAwait(false);
                var person = new PagePerson(program, tells, size, PageText.About(request["User-Agent"], light == "light"), request["Accept-Language"], look == "plain");
                _people[person.Id] = person;
                _ = Forget(person);
                person.Start(settings.Starts);
                if (_closes) person.End(PageEnd.Closed); // nobody else tells it any more
                return (person, 0);
            case ["resume", var id, var total, var key] when long.TryParse(total, NumberStyles.None, CultureInfo.InvariantCulture, out long bytes):
                if (!_gate.Fits(key)) return await Refuse(PageEnd.NoKey).ConfigureAwait(false);
                return _people.TryGetValue(id, out PagePerson? known) ? (known, bytes) : await Refuse(PageEnd.Gone).ConfigureAwait(false);
            default:
                return await Refuse(PageEnd.Wrong).ConfigureAwait(false);
        }

        async Task<(PagePerson?, long)> Refuse(PageEnd why)
        {
            await link.Refuse(why).ConfigureAwait(false);
            return (null, 0);
        }
    }

    /// <summary>
    /// False: all places are taken. A program can go on for a while after its person has gone, but not when somebody needs its place. They give way one after
    /// the other, because what wakes a program can also break what it loads for everybody at this moment.
    /// </summary>
    private async Task<bool> TakePlace(CancellationToken cancellationToken)
    {
        if (await _places.WaitAsync(0, cancellationToken).ConfigureAwait(false)) return true;
        long now = Environment.TickCount64;
        bool isOneLeaving = false;
        List<(long Time, PagePerson Person)> gone = [];
        foreach (PagePerson person in _people.Values)
        {
            isOneLeaving |= person.IsLeaving(now);
            if (person.GoneFor(now) is > 0 and var time) gone.Add((time, person));
        }

        // A page shows the end before this server knows that it has arrived. Without waiting, whoever starts again at once would find the own place taken.
        if (isOneLeaving && await _places.WaitAsync(Goodbye, cancellationToken).ConfigureAwait(false)) return true;
        gone.Sort((one, other) => other.Time.CompareTo(one.Time));
        for (int i = 0; i < Math.Min(MostWoken, gone.Count); i++)
        {
            if (gone[i].Person.GiveWay() && await _places.WaitAsync(Goodbye, cancellationToken).ConfigureAwait(false)) return true;
        }

        return await _places.WaitAsync(0, cancellationToken).ConfigureAwait(false); // somebody can have left while this looked at the others
    }

    /// <summary>The place is free for somebody else.</summary>
    private async Task Forget(PagePerson person)
    {
        await person.Over.ConfigureAwait(false);
        _places.Release(); // first, so nobody finds the place taken by somebody who is not there any more
        _people.TryRemove(person.Id, out _);
    }
}
