namespace Consolette;

/// <summary>
/// A list that never changes. A longer one goes on in the same memory, so nobody copies a million rows for one more, and other threads read the shorter one
/// in the meantime.
/// </summary>
internal sealed class Grown<T>
{
    private readonly Room _room;

    public Grown(T[] all) : this(new Room(all), all.Length)
    {
    }

    private Grown(Room room, int length) => (_room, Length) = (room, length);

    public int Length { get; }

    public T this[int index] => _room.All[index];

    public ReadOnlySpan<T> Span => _room.All.AsSpan(0, Length);

    /// <summary>The same as a list of .NET, without a copy.</summary>
    public ArraySegment<T> Segment => new(_room.All, 0, Length);

    /// <summary>So many of the first ones are also the first ones of the other list, when this one has grown out of it. Else 0.</summary>
    public int SharedWith(Grown<T>? other) => other is not null && ReferenceEquals(other._room, _room) ? Math.Min(other.Length, Length) : 0;

    /// <summary>A longer list.</summary>
    public Grown<T> With(ReadOnlySpan<T> more)
    {
        if (more.Length == 0) return this;
        int length = Length + more.Length;
        Room room = _room;
        // Behind this list there is room for only one other. Who comes later, for example on another thread, gets memory of its own.
        if (length > room.All.Length || Interlocked.CompareExchange(ref room.Used, length, Length) != Length)
        {
            var all = new T[Math.Max(length, (int)Math.Min(Array.MaxLength, 2L * Length))];
            Span.CopyTo(all);
            room = new Room(all) { Used = length };
        }

        more.CopyTo(room.All.AsSpan(Length));
        return new Grown<T>(room, length);
    }

    private sealed class Room(T[] all)
    {
        public readonly T[] All = all;

        /// <summary>The length of the longest list in this memory.</summary>
        public int Used = all.Length;
    }
}
