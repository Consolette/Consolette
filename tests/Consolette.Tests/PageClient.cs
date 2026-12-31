using System.Globalization;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using Consolette.Rendering;

namespace Consolette.Tests;

/// <summary>A server of pages in this process, with a port of its own.</summary>
internal sealed class PageHost : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly StringWriter _console = new();
    private Task _runs = Task.CompletedTask;

    /// <summary>The address as the server says it.</summary>
    public string Address { get; private set; } = string.Empty;

    /// <summary>The name and the port, as a browser sends them.</summary>
    public string Host => new Uri(Address).Authority;

    /// <summary>What the server has written to its own console, with the same line ends on every system.</summary>
    public string Console
    {
        get { lock (_console) return _console.ToString().ReplaceLineEndings("\n"); }
    }

    public static Task<PageHost> Start(Action program, Action<UiServer>? settings = null) => Start((set, stop) => UI.Serve(program, set, stop), settings);

    public static async Task<PageHost> Start(Func<Action<UiServer>, CancellationToken, Task> serve, Action<UiServer>? settings = null)
    {
        var host = new PageHost();
        var opened = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        host._runs = UI.WriteTo(UiOutput.To(TextWriter.Synchronized(host._console)), () => serve(server =>
        {
            server.Port(0).OnStart(opened.SetResult);
            settings?.Invoke(server);
        }, host._stop.Token));
        if (await Task.WhenAny(host._runs, opened.Task) == host._runs) await host._runs;
        host.Address = await opened.Task;
        return host;
    }

    /// <summary>Opens the page as a browser does.</summary>
    public Task<PageClient> Open(int columns = 60, int rows = 12, string light = "dark", string look = "full", string? key = null, string? speaks = null) =>
        PageClient.Open(this, $"start {columns} {rows} {light} {look} {key ?? KeyIn(Address)}", speaks);

    private static string KeyIn(string address) => address.IndexOf('#') is >= 0 and var at ? address[(at + 1)..] : "-";

    /// <summary>Sends these lines and returns the whole answer.</summary>
    public async Task<string> Ask(string request)
    {
        using var client = new TcpClient();
        var uri = new Uri(Address);
        await client.ConnectAsync(uri.Host, uri.Port);
        NetworkStream stream = client.GetStream();
        await stream.WriteAsync(Encoding.Latin1.GetBytes(request));
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return await reader.ReadToEndAsync().WaitAsync(TimeSpan.FromSeconds(20));
    }

    /// <summary>Ends the server as Ctrl+C does.</summary>
    public async Task Ends()
    {
        await _stop.CancelAsync();
        await _runs.WaitAsync(TimeSpan.FromSeconds(20));
    }

    public async ValueTask DisposeAsync()
    {
        await Ends();
        _stop.Dispose();
    }
}

/// <summary>The page of somebody without a browser: it keeps what comes, says that it has it, and sends keys.</summary>
internal sealed class PageClient : IDisposable
{
    private readonly ClientWebSocket _socket = new();
    private readonly MemoryOutput _window;
    private readonly StringBuilder _codes = new();
    private readonly PageHost _host;
    private Task _reads = Task.CompletedTask;
    private long _said;

    private PageClient(PageHost host, int columns, int rows) => (_host, _window) = (host, new MemoryOutput(columns, rows, interactive: true));

    /// <summary>With it the page can come back.</summary>
    public string? Id { get; private set; }

    /// <summary>So many messages with keys the server had when this connection began. Null: it has not said it yet.</summary>
    public long? Taken { get; private set; }

    /// <summary>So many bytes have come over this connection.</summary>
    public long Got { get; private set; }

    /// <summary>False: the page does not say what it has got, as if it could not read any more.</summary>
    public bool Answers { get; set; } = true;

    /// <summary>True: the server never hears that the page has got the last word.</summary>
    public bool IsMute { get; set; }

    /// <summary>Everything that has come, with all codes.</summary>
    public string Codes
    {
        get { lock (_codes) return _codes.ToString(); }
    }

    public string Text => _window.Window().Text;

    public static async Task<PageClient> Open(PageHost host, string first, string? speaks = null, string? origin = null)
    {
        string[] words = first.Split(' ');
        int Size(int at, int most, int other) => words[0] == "start" && int.TryParse(words[at], out int size) ? Math.Clamp(size, 1, most) : other;
        var client = new PageClient(host, Size(1, 500, 60), Size(2, 200, 12));
        client._socket.Options.SetRequestHeader("Origin", origin ?? "http://" + host.Host);
        if (speaks is not null) client._socket.Options.SetRequestHeader("Accept-Language", speaks);
        client._socket.Options.SetRequestHeader("User-Agent", "Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/140.0.0.0 Safari/537.36");
        await client._socket.ConnectAsync(new Uri($"ws://{host.Host}/terminal"), CancellationToken.None);
        client._reads = client.Read();
        await client.Says(first);
        return client;
    }

    /// <summary>The same page after its connection has broken.</summary>
    public Task<PageClient> ComesBack(long? got = null, string? id = null) => Open(_host, $"resume {id ?? Id} {got ?? Got} -");

    private async Task Read()
    {
        var buffer = new byte[64 * 1024];
        while (true)
        {
            ValueWebSocketReceiveResult got;
            try
            {
                got = await _socket.ReceiveAsync(buffer.AsMemory(), CancellationToken.None);
                if (got.MessageType == WebSocketMessageType.Close)
                {
                    // When both say goodbye at the same time, the server does not wait for this one, and the connection can be closed already.
                    if (!IsMute && _socket.State == WebSocketState.CloseReceived) await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, CancellationToken.None);
                    return;
                }
            }
            catch (Exception e) when (e is WebSocketException or ObjectDisposedException or OperationCanceledException)
            {
                return;
            }

            string text = Encoding.UTF8.GetString(buffer, 0, got.Count);
            if (got.MessageType == WebSocketMessageType.Text)
            {
                if (text.Split(' ') is ["id", var id, var taken]) (Id, Taken) = (id, long.Parse(taken, CultureInfo.InvariantCulture));
                continue;
            }

            _window.WriteRaw(buffer.AsSpan(0, got.Count));
            lock (_codes) _codes.Append(text);
            Got += got.Count;
            if (Answers && Got - _said >= 16 * 1024) await Says($"got {_said = Got}");
        }
    }

    /// <summary>Sends words that are not for the program, such as the size of the window.</summary>
    public async Task Says(string words) => await _socket.SendAsync(Encoding.UTF8.GetBytes(words), WebSocketMessageType.Text, true, CancellationToken.None);

    public async Task<PageClient> Types(string keys) => await Sends(Encoding.UTF8.GetBytes(keys));

    /// <summary>Sends keys as they are. <paramref name="isWhole"/>: the message ends with them.</summary>
    public async Task<PageClient> Sends(byte[] keys, bool isWhole = true)
    {
        await _socket.SendAsync(keys, WebSocketMessageType.Binary, isWhole, CancellationToken.None);
        return this;
    }

    /// <summary>Waits until the screen shows this.</summary>
    public async Task<PageClient> Sees(string text)
    {
        for (long end = Environment.TickCount64 + 20_000; !Text.Contains(text); await Task.Delay(5))
            Assert.True(Environment.TickCount64 < end, $"\"{text}\" does not come. The screen shows:\n{Text}");
        return this;
    }

    /// <summary>Waits for the end of the connection and returns its number. Null: it was cut without a word.</summary>
    public async Task<int?> Ends()
    {
        await _reads.WaitAsync(TimeSpan.FromSeconds(20));
        return (int?)_socket.CloseStatus;
    }

    /// <summary>The tab is closed.</summary>
    public async Task Leaves()
    {
        await _socket.CloseOutputAsync(WebSocketCloseStatus.EndpointUnavailable, null, CancellationToken.None);
        await _reads.WaitAsync(TimeSpan.FromSeconds(20));
    }

    /// <summary>The connection breaks without a word.</summary>
    public async Task Breaks()
    {
        _socket.Abort();
        await _reads.WaitAsync(TimeSpan.FromSeconds(20));
    }

    public void Dispose() => _socket.Dispose();
}
