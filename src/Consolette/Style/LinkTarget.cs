using System.Collections.Concurrent;

namespace Consolette;

/// <summary>
/// The address that a click on a text opens. Styles and drawn pictures hold it, and when the last of them is gone, its memory
/// and its number are free again. So a program can show new links for years.
/// </summary>
internal sealed class LinkTarget
{
    /// <summary>The code that ends a link.</summary>
    public const string End = "\x1b]8;;\x1b\\";

    private const int MostNumbers = 1 << 22; // a cell has 22 bits for it
    private const int Rest = 4096; // a free number waits until so many others are free, so it never comes back at once

    private static readonly Lock Gate = new();
    private static readonly ConcurrentDictionary<string, int> Numbers = new(); // read without the lock
    private static readonly Queue<int> Free = [];
    private static volatile WeakReference<LinkTarget>?[] _all = new WeakReference<LinkTarget>?[64]; // others read it without the lock
    private static int _count = 1; // 0 is no link

    private string? _code;

    private LinkTarget(string address, int number) => (Address, Number) = (address, number);

    private LinkTarget(IKeyTaker part, int item, LinkTarget? below, int row, int number) : this(string.Empty, number) => (Part, Item, Below, Row) = (part, item, below, row);

    private LinkTarget(PictureMark picture, int item, LinkTarget? below, int number) : this(string.Empty, number) => (Picture, Item, Below) = (picture, item, below);

    ~LinkTarget()
    {
        lock (Gate)
        {
            if (Number == 0) return;
            Numbers.TryRemove(new(Address, Number)); // only this one: the same address can have a new object already
            _all[Number] = null;
            Free.Enqueue(Number);
        }
    }

    public string Address { get; }

    /// <summary>
    /// Not null for a place to click in a window: the part that gets the click. Such a mark goes through frames, panes and scrolled areas like a
    /// link, and <see cref="ClickMap"/> takes it out of the picture before anything is written.
    /// </summary>
    public IKeyTaker? Part { get; }

    /// <summary>
    /// Not null for a cell of a picture in a window that can show real pixels. The window takes this mark out of the frame too, before anything is written.
    /// </summary>
    public PictureMark? Picture { get; }

    /// <summary>What was clicked in the part, for example the number of a row, or -1 for the part itself. In a picture it is the place of the cell.</summary>
    public int Item { get; }

    /// <summary>The row of the part, counted from its top, or -1 when nobody has said it.</summary>
    public int Row { get; } = -1;

    /// <summary>The real link that stands in the same place.</summary>
    public LinkTarget? Below { get; }

    /// <summary>The small number that a cell keeps. No other link has it as long as this one lives.</summary>
    public int Number { get; }

    /// <summary>
    /// The code that begins the link. The same address always has the same id, so a terminal knows that the rows of a wrapped
    /// link belong together.
    /// </summary>
    public string Code
    {
        get
        {
            if (_code is not null) return _code;
            if (Address.Length == 0) return Below?.Code ?? End;
            uint hash = 2166136261;
            foreach (char c in Address) hash = (hash ^ c) * 16777619;
            return _code = $"\x1b]8;id={hash:x8};{Address}\x1b\\";
        }
    }

    /// <summary>The link to this address. There is one object for an address, so two styles with the same link are equal.</summary>
    public static LinkTarget? To(string? address)
    {
        if (string.IsNullOrEmpty(address)) return null;
        if (Known(address) is { } link) return link;
        if (LinkAddress.Of(address) is not { } clean) return null;
        lock (Gate)
        {
            if (Known(clean) is { } same) return same;
            int number = NextNumber();
            var made = new LinkTarget(clean, number);
            if (number == 0) return made; // four million links are in use: the program knows the address, a picture shows only the text
            _all[number] = new WeakReference<LinkTarget>(made);
            Numbers[clean] = number;
            return made;
        }
    }

    /// <summary>A place to click. It has a number like a link, so a cell can keep it.</summary>
    public static LinkTarget? To(IKeyTaker part, int item, LinkTarget? below, int row = -1)
    {
        lock (Gate)
        {
            int number = NextNumber();
            return number == 0 ? below : Listed(new LinkTarget(part, item, below, row, number)); // 0: nobody can click here, but everything else works
        }
    }

    /// <summary>A cell of a picture. <paramref name="below"/> is the link of a text that stands on it.</summary>
    public static LinkTarget? To(PictureMark picture, int item, LinkTarget? below = null)
    {
        lock (Gate)
        {
            int number = NextNumber();
            return number == 0 ? below : Listed(new LinkTarget(picture, item, below, number)); // 0: this cell stays a block
        }
    }

    private static LinkTarget Listed(LinkTarget made)
    {
        _all[made.Number] = new WeakReference<LinkTarget>(made);
        return made;
    }

    /// <summary>The link of a cell, or null for 0.</summary>
    public static LinkTarget? Of(int number) =>
        number != 0 && _all[number] is { } place && place.TryGetTarget(out LinkTarget? link) ? link : null;

    // The number can belong to another link by now, so the address is compared too.
    private static LinkTarget? Known(string address) =>
        Numbers.TryGetValue(address, out int number) && Of(number) is { } link && link.Address == address ? link : null;

    private static int NextNumber()
    {
        if (Free.Count > Rest || (_count == MostNumbers && Free.Count > 0)) return Free.Dequeue();
        if (_count == MostNumbers) return 0;
        if (_count == _all.Length)
        {
            var more = new WeakReference<LinkTarget>?[_count * 2];
            _all.CopyTo(more, 0);
            _all = more;
        }

        return _count++;
    }
}
