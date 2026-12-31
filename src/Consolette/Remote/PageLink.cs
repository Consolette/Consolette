using System.Net.WebSockets;
using System.Text;

namespace Consolette;

/// <summary>Why a page gets nothing more. The numbers are those of a web socket, so the page can say it in words.</summary>
internal enum PageEnd
{
    /// <summary>The program has ended.</summary>
    Done = 1000,

    /// <summary>The page has sent something that no page of this server sends.</summary>
    Wrong = 1008,

    /// <summary>A paste was too large.</summary>
    TooLarge = 1009,

    /// <summary>The program has ended with an error.</summary>
    Failed = 4001,

    /// <summary>All places are taken.</summary>
    Full = 4002,

    /// <summary>Nobody has pressed a key for a long time.</summary>
    Idle = 4003,

    /// <summary>The key in the address is missing or wrong.</summary>
    NoKey = 4004,

    /// <summary>The server ends.</summary>
    Closed = 4005,

    /// <summary>The page has come back too late, and its program is not there any more.</summary>
    Gone = 4006,
}

/// <summary>One connection of a page. When it breaks, the page comes back with another one.</summary>
internal sealed class PageLink(WebSocket socket) : IDisposable
{
    private static readonly TimeSpan Goodbye = TimeSpan.FromSeconds(3);

    private readonly CancellationTokenSource _stop = new();
    private readonly Lock _gate = new();
    private Task? _goodbye;

    /// <summary>True for the errors of a connection that is not there any more.</summary>
    public static bool IsLost(Exception error) =>
        error is WebSocketException or IOException or ObjectDisposedException or OperationCanceledException or InvalidOperationException or System.Net.Sockets.SocketException;

    public ValueTask<ValueWebSocketReceiveResult> Receive(Memory<byte> buffer) => socket.ReceiveAsync(buffer, _stop.Token);

    /// <summary>The same for the first message, which has a limit of its own.</summary>
    public ValueTask<ValueWebSocketReceiveResult> Receive(Memory<byte> buffer, CancellationToken cancellationToken) => socket.ReceiveAsync(buffer, cancellationToken);

    /// <summary>Sends what the program has written. Only one can send at a time.</summary>
    public ValueTask Send(ReadOnlyMemory<byte> bytes) => socket.SendAsync(bytes, WebSocketMessageType.Binary, endOfMessage: true, _stop.Token);

    /// <summary>Tells the page something that is not for its screen.</summary>
    public ValueTask Say(string text) => socket.SendAsync(Encoding.UTF8.GetBytes(text).AsMemory(), WebSocketMessageType.Text, endOfMessage: true, _stop.Token);

    /// <summary>
    /// The last word. The page answers it, and whoever reads from the connection sees that. A page that does not is cut off. It is said only once: a
    /// quick answer can be here before the socket knows that the word is out, and a browser that hears it twice takes the connection for broken.
    /// </summary>
    public Task Close(PageEnd why)
    {
        lock (_gate) return _goodbye ??= SayGoodbye(why);
    }

    private async Task SayGoodbye(PageEnd why)
    {
        _stop.CancelAfter(Goodbye);
        await socket.CloseOutputAsync((WebSocketCloseStatus)why, null, _stop.Token).ConfigureAwait(false);
    }

    /// <summary>Says why the page gets nothing, and waits until it knows that. Closing at once could take the reason away from it.</summary>
    public async Task Refuse(PageEnd why)
    {
        await Close(why).ConfigureAwait(false);
        var rest = new byte[256];
        while ((await Receive(rest).ConfigureAwait(false)).MessageType != WebSocketMessageType.Close)
        {
        }
    }

    /// <summary>Answers when the page has closed the connection.</summary>
    public async Task Answer()
    {
        if (socket.State != WebSocketState.CloseReceived) return;
        try
        {
            await Close(PageEnd.Done).ConfigureAwait(false);
        }
        catch (Exception e) when (IsLost(e))
        {
            // It is closed anyway.
        }
    }

    /// <summary>Cuts the connection without a word.</summary>
    public void Cut() => socket.Abort();

    public void Dispose()
    {
        socket.Dispose();
        _stop.Dispose();
    }
}
