using System.Buffers;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// What the program of a person writes, on its way to the page. It is kept until the page says that it has it. So a page that has lost its
/// connection gets what is missing, and whoever writes faster than the page can read has to wait.
/// </summary>
internal sealed class PageStream : Stream
{
    /// <summary>So much can be on its way. With more the page would show what was true some time ago, and Ctrl+C would come too late.</summary>
    private const int Room = 256 * 1024;

    /// <summary>The page draws after each piece of a long text.</summary>
    private const int Piece = 32 * 1024;

    /// <summary>So much is kept for a page that does not read, when the writer cannot wait.</summary>
    private const int Most = 16 * 1024 * 1024;

    /// <summary>After so many milliseconds without an answer of the page its connection is taken for a broken one.</summary>
    private const int Patience = 30_000;

    private readonly object _gate = new(); // writers wait with it for room, and a Lock cannot do that
    private byte[] _bytes = new byte[1024];
    private int _from, _sent, _to; // the page may not have what is between the first two, and the rest waits
    private long _got; // what the page has for sure
    private long _fullAt, _lostAt = Environment.TickCount64;
    private PageLink? _link;
    private PageEnd? _end;
    private bool _sends, _isOver, _saidGoodbye, _wasRead;
    private int _hurries; // so many threads stand in the console and write here

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>True when the program cannot write any more.</summary>
    public bool HasEnded
    {
        get { lock (_gate) return _end is not null; }
    }

    /// <summary>So many milliseconds there is no connection at this time. 0: there is one.</summary>
    public long LostFor(long now)
    {
        lock (_gate) return _link is null ? Math.Max(1, now - _lostAt) : 0;
    }

    /// <summary>True when a page has been here.</summary>
    public bool WasRead
    {
        get { lock (_gate) return _wasRead; }
    }

    /// <summary>True when whoever writes has to wait for the page before.</summary>
    public bool IsFull
    {
        get { lock (_gate) return HasNoRoom; }
    }

    private bool HasNoRoom => _end is null && _to - _from >= Room;

    /// <summary>
    /// True for a program that has locked the console for itself and writes something else meanwhile. It may not wait long here, or one page on a slow
    /// line would stop the programs of all others. What comes from <c>Console.Write</c> has waited before.
    /// </summary>
    private static bool HoldsConsole => Monitor.IsEntered(Console.Out) || Monitor.IsEntered(Console.Error);

    public override void Write(byte[] buffer, int offset, int count) => Write(buffer.AsSpan(offset, count));

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        if (buffer.IsEmpty) return;
        PageLink? idle;
        lock (_gate)
        {
            Expect();
            if (_isOver) return; // a thread that the program has left behind. Nobody reads that, and an error would end the server
            Append(buffer);
            idle = Idle();
        }

        if (idle is not null) _ = Send(idle); // the first part goes out on this thread, without a way over another one
    }

    public override void Flush()
    {
    }

    /// <summary>
    /// Waits until a text can come, and throws when the page has gone. A text above something that moves waits for the next picture, so nobody would
    /// notice either of it later.
    /// </summary>
    public void Expect()
    {
        lock (_gate)
        {
            if (HasNoRoom) WaitForRoom(HoldsConsole ? 50 : Timeout.Infinite);
            if (_end is not null && !_isOver) throw new TerminalGoneException();
        }
    }

    /// <summary>Comes back when the page has read enough, or when nobody may wait.</summary>
    public void WaitForRoom()
    {
        lock (_gate) WaitForRoom(Timeout.Infinite);
    }

    private void WaitForRoom(int patience)
    {
        while (HasNoRoom && _hurries == 0)
        {
            if (!Monitor.Wait(_gate, patience) && _to - _from < Most) return;
        }
    }

    /// <summary>
    /// Somebody who stands in the console begins or ends to write here. Until the end nobody waits for the page, because another thread that waits could
    /// hold what this one needs, such as the moving picture of the same person.
    /// </summary>
    public void Hurry(bool begins)
    {
        lock (_gate)
        {
            _hurries += begins ? 1 : -1;
            if (begins) Monitor.PulseAll(_gate);
        }
    }

    private void Append(ReadOnlySpan<byte> bytes)
    {
        int waits = _to - _from;
        if (_bytes.Length - _to < bytes.Length)
        {
            byte[] wider = waits + bytes.Length > _bytes.Length / 2 ? new byte[Math.Max(_bytes.Length * 2, waits + bytes.Length)] : _bytes;
            Buffer.BlockCopy(_bytes, _from, wider, 0, waits);
            (_bytes, _sent, _from, _to) = (wider, _sent - _from, 0, waits);
        }

        bytes.CopyTo(_bytes.AsSpan(_to));
        _to += bytes.Length;
    }

    /// <summary>The page has the first of these bytes.</summary>
    private void Drop(int count)
    {
        (_from, _got) = (_from + count, _got + count);
        if (_from == _to)
        {
            (_from, _sent, _to) = (0, 0, 0);
            if (_bytes.Length > 2 * Room) _bytes = new byte[1024]; // after a very long text
        }

        Monitor.PulseAll(_gate);
    }

    /// <summary>True when something can go out now. The last words wait for nothing.</summary>
    private bool HasMore => _sent < _to ? _sent - _from < Room || _end is not null : _end is not null && !_saidGoodbye;

    /// <summary>The connection when it has nothing to do and something waits for it. From now on it sends.</summary>
    private PageLink? Idle()
    {
        if (_sends || _link is null || !HasMore) return null;
        _sends = true;
        return _link;
    }

    /// <summary>Sends until nothing waits, or until the page has enough to read.</summary>
    private async Task Send(PageLink link)
    {
        byte[] piece = ArrayPool<byte>.Shared.Rent(Piece);
        try
        {
            while (true)
            {
                int count;
                PageEnd why;
                lock (_gate)
                {
                    if (_link != link) return; // the page has come back with another one
                    if (!HasMore)
                    {
                        _sends = false;
                        return;
                    }

                    count = Math.Min(Piece, _to - _sent);
                    _bytes.AsSpan(_sent, count).CopyTo(piece);
                    if (_sent - _from < Room && _sent + count - _from >= Room) _fullAt = Environment.TickCount64;
                    _sent += count;
                    why = _end ?? PageEnd.Done;
                    if (count == 0) _saidGoodbye = true;
                }

                if (count > 0)
                {
                    await link.Send(piece.AsMemory(0, count)).ConfigureAwait(false);
                    continue;
                }

                await link.Close(why).ConfigureAwait(false);
                return;
            }
        }
        catch (Exception e) when (PageLink.IsLost(e))
        {
            link.Cut(); // whoever reads from it notices that
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(piece);
        }
    }

    /// <summary>
    /// From now on the page is at the other end of this connection, and it has got so many bytes before. Null as the result: that cannot be.
    /// Otherwise it is the connection that the page had before, when nobody has noticed yet that it is broken.
    /// </summary>
    public bool Attach(PageLink link, long got)
    {
        PageLink? idle;
        lock (_gate)
        {
            if (got < _got || got - _got > _sent - _from) return false;
            Drop((int)(got - _got));
            // Nobody knows whether the last word has come through before. A page that has it does not come back.
            (_link, _sends, _sent, _wasRead, _saidGoodbye) = (link, false, _from, true, false);
            idle = Idle();
        }

        if (idle is not null) _ = Send(idle);
        return true;
    }

    /// <summary>This connection is broken or closed. False: the page has another one already.</summary>
    public bool Detach(PageLink link)
    {
        lock (_gate)
        {
            if (_link != link) return false;
            (_link, _sends, _lostAt) = (null, false, Environment.TickCount64);
            return true;
        }
    }

    /// <summary>The page says how many bytes it has got. False: that cannot be.</summary>
    public bool Got(PageLink link, long total)
    {
        PageLink? idle;
        lock (_gate)
        {
            if (_link != link) return true;
            if (total < _got || total - _got > _sent - _from) return false;
            Drop((int)(total - _got));
            _fullAt = Environment.TickCount64;
            idle = Idle();
        }

        if (idle is not null) _ = Send(idle);
        return true;
    }

    /// <summary>Cuts a connection whose page takes nothing any more. It can come back.</summary>
    public void CutWhenStuck(long now)
    {
        PageLink? link;
        lock (_gate) link = _sent - _from >= Room && now - _fullAt > Patience ? _link : null;
        link?.Cut();
    }

    /// <summary>
    /// Nothing more comes. The page gets what waits and then the reason. <paramref name="isOver"/>: the program is over, so whoever still writes is
    /// a thread that it has left behind. False: it runs, and the next write tells it.
    /// </summary>
    public void Finish(PageEnd why, bool isOver)
    {
        PageLink? idle;
        lock (_gate)
        {
            _isOver |= isOver;
            if (_end is not null) return;
            _end = why;
            idle = Idle();
            Monitor.PulseAll(_gate);
        }

        if (idle is not null) _ = Send(idle);
    }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();
}
