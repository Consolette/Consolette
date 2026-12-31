using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Consolette;

/// <summary>Finds a place for the page: a port that nobody else has, and the address that others can open.</summary>
internal static class PageAddress
{
    private const int First = 8080, Last = 8099;

    /// <summary>Begins to listen. Without a wanted port it takes the first free one, so the address stays the same from day to day.</summary>
    public static TcpListener Listen(IPAddress address, int? port)
    {
        IPEndPoint[] others = Listeners();
        if (port is { } wanted)
        {
            if (wanted > 0 && (IsTaken(address, wanted, others) || IsAnswered(address, wanted))) throw Taken(wanted, null);
            try
            {
                return Open(address, wanted);
            }
            catch (SocketException e) when (e.SocketErrorCode is SocketError.AddressAlreadyInUse)
            {
                throw Taken(wanted, e);
            }
            catch (SocketException e) when (e.SocketErrorCode is SocketError.AccessDenied)
            {
                throw new IOException($"The system does not let this program use port {wanted}. Numbers from 1024 on are for everybody.", e);
            }
        }

        for (int next = First; next <= Last; next++)
        {
            if (IsTaken(address, next, others) || IsAnswered(address, next)) continue;
            try
            {
                return Open(address, next);
            }
            catch (SocketException e) when (e.SocketErrorCode is SocketError.AddressAlreadyInUse or SocketError.AccessDenied)
            {
                // Somebody has it, or the system keeps it for something.
            }
        }

        return Listen(address, 0);
    }

    private static IOException Taken(int port, Exception? inner) =>
        new($"Another program uses port {port}. Take another one, or leave Port(…) out, then the next free one is taken.", inner);

    private static TcpListener Open(IPAddress address, int port)
    {
        // All addresses of this computer, the new long ones too.
        bool all = address.Equals(IPAddress.Any) && Socket.OSSupportsIPv6;
        var listener = new TcpListener(all ? IPAddress.IPv6Any : address, port);
        try
        {
            if (all) listener.Server.DualMode = true;
            listener.Start();
            return listener;
        }
        catch (SocketException e) when (e.SocketErrorCode is SocketError.AddressNotAvailable)
        {
            listener.Dispose();
            throw new IOException($"{address} is no address of this computer.", e);
        }
        catch
        {
            listener.Dispose();
            throw;
        }
    }

    /// <summary>Where the programs of this computer listen now. On a Mac it is only this program itself.</summary>
    internal static IPEndPoint[] Listeners()
    {
        try
        {
            return IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners();
        }
        catch (Exception e) when (e is NetworkInformationException or IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            return []; // the system does not say it. It still refuses an address that somebody has
        }
    }

    /// <summary>
    /// True when another program has this port. A Mac and Windows let two programs listen there, one at 127.0.0.1 and one at all addresses, and then
    /// nobody could open the page of the second one on this computer any more.
    /// </summary>
    internal static bool IsTaken(IPAddress address, int port, IPEndPoint[] others) =>
        Array.Exists(others, one => one.Port == port && (one.Address.Equals(address) || IsAll(one.Address) || IsAll(address)));

    /// <summary>True when somebody answers at this port. Only a Mac needs it, because it does not say where other programs listen.</summary>
    private static bool IsAnswered(IPAddress address, int port)
    {
        if (!OperatingSystem.IsMacOS()) return false;
        if (!IsAll(address)) return Answers(address, port);
        return Answers(IPAddress.Loopback, port) || Answers(IPAddress.IPv6Loopback, port) || (OfNetwork() is { } own && Answers(own, port));
    }

    /// <summary>
    /// Knocks at a port of this computer. When nobody is there, the system says it at once. It asks the system itself and not a task: on a busy computer that
    /// one would come too late, and the port of another program would look free.
    /// </summary>
    internal static bool Answers(IPAddress address, int port)
    {
        try
        {
            using var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp) { Blocking = false };
            socket.Bind(new IPEndPoint(address, 0)); // goes wrong with an address of another computer, so nobody knocks there
            try
            {
                socket.Connect(new IPEndPoint(address, port));
            }
            catch (SocketException e) when (e.SocketErrorCode is SocketError.WouldBlock)
            {
                // The answer is on its way. Somebody who is there and has no time gives none.
                if (!socket.Poll(TimeSpan.FromMilliseconds(200), SelectMode.SelectWrite)) return false;
            }

            return socket.Connected && !Equals(socket.LocalEndPoint, socket.RemoteEndPoint); // with the same number on both sides it has found itself
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private static bool IsAll(IPAddress address) => address.Equals(IPAddress.Any) || address.Equals(IPAddress.IPv6Any);

    /// <summary>The address of this computer for others in the network: the one that also leads out of it. Null: there is no network.</summary>
    public static IPAddress? OfNetwork()
    {
        IPAddress? any = null;
        foreach (NetworkInterface card in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (card.OperationalStatus != OperationalStatus.Up || card.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel) continue;
            IPInterfaceProperties about = card.GetIPProperties();
            foreach (UnicastIPAddressInformation own in about.UnicastAddresses)
            {
                byte[] parts = own.Address.GetAddressBytes();
                if (parts.Length != 4 || IPAddress.IsLoopback(own.Address) || parts is [169, 254, ..]) continue; // the last one: nobody has given it an address
                if (about.GatewayAddresses.Count > 0) return own.Address;
                any ??= own.Address;
            }
        }

        return any;
    }

    /// <summary>What somebody types to open the page.</summary>
    public static string Text(IPAddress address, int port, string? key)
    {
        if (address.Equals(IPAddress.Any)) address = OfNetwork() ?? IPAddress.Loopback;
        string host = address.AddressFamily == AddressFamily.InterNetworkV6 ? $"[{address}]" : address.ToString();
        return $"http://{host}{(port == 80 ? "" : $":{port}")}{(key is null ? "" : $"/#{key}")}";
    }
}
