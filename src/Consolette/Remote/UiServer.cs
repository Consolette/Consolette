using System.Net;

namespace Consolette;

/// <summary>
/// How <c>UI.Serve</c> shows a program in the browser: <c>await UI.Serve(() => Shop.Run(), server => server.Port(9000).Network())</c>.
/// Nothing of it is needed.
/// </summary>
public sealed class UiServer
{
    internal UiServer()
    {
    }

    internal string Name { get; private set; } = AppDomain.CurrentDomain.FriendlyName;

    internal int? WantedPort { get; private set; }

    /// <summary>Null: only this computer.</summary>
    internal IPAddress? Outside { get; private set; }

    internal int People { get; private set; } = 100;

    internal TimeSpan Idle { get; private set; } = TimeSpan.FromHours(1);

    internal Action<string>? Started { get; private set; }

    /// <summary>Starts the thread of a program. A test has a system that gives no more of them.</summary>
    internal Action<Thread> Starts { get; set; } = thread => thread.Start();

    /// <summary>The name in the tab of the browser. Without it, it is the name of the program.</summary>
    public UiServer Title(StyledLine title)
    {
        ArgumentNullException.ThrowIfNull(title);
        Name = title.PlainText;
        return this;
    }

    /// <summary>The number at the end of the address. Without it, it is 8080 or the next one that is free, and with 0 any free one.</summary>
    public UiServer Port(int port)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(port);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(port, IPEndPoint.MaxPort);
        WantedPort = port;
        return this;
    }

    /// <summary>
    /// Phones and other computers can open the page too, with the whole address that the server shows. There is a secret key in it, new at every
    /// start, and without it nobody comes in. <paramref name="address"/> is one of this computer, for example "192.168.1.20". Without it, it
    /// listens at all of them.
    /// </summary>
    public UiServer Network(string? address = null)
    {
        if (address is null) Outside = IPAddress.Any;
        else if (IPAddress.TryParse(address, out IPAddress? known)) Outside = known.Equals(IPAddress.IPv6Any) ? IPAddress.Any : known;
        else throw new ArgumentException($"\"{address}\" is no address of a computer. It has to be like 192.168.1.20.", nameof(address));
        return this;
    }

    /// <summary>So many people can use the program at the same time. Without it, it is 100.</summary>
    public UiServer MaxPeople(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        People = count;
        return this;
    }

    /// <summary>
    /// The program of somebody ends after so much time without a key. A page that can be seen does not count as left. Without it, it is one hour,
    /// and with <see cref="Timeout.InfiniteTimeSpan"/> it never ends.
    /// </summary>
    public UiServer MaxIdle(TimeSpan time)
    {
        if (time != Timeout.InfiniteTimeSpan) ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(time, TimeSpan.Zero);
        Idle = time;
        return this;
    }

    /// <summary>Gets the address as soon as the page can be opened. Then the server does not show it by itself.</summary>
    public UiServer OnStart(Action<string> started)
    {
        Started = started ?? throw new ArgumentNullException(nameof(started));
        return this;
    }
}
