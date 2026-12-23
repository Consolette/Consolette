namespace Consolette;

/// <summary>Text that waits until the next picture: codes for a stream, or text for a writer of the program.</summary>
internal sealed record WaitingText(UiOutput? Output, byte[] Codes, TextWriter? Writer, string Text)
{
    /// <summary>A place in the text: here this part was over, and what comes after it belongs below it.</summary>
    public LivePart? Over { get; init; }

    /// <summary>Somebody already ends this part.</summary>
    public bool IsClosing { get; set; }

    /// <summary>After it the cursor stands at the start of a row.</summary>
    public bool EndsRow => Writer is not null ? Text.EndsWith('\n') : Codes.AsSpan().Contains((byte)'\n');

    /// <summary>After it the cursor stands in a row. Codes without a row, for example for the title of the window, do not move it.</summary>
    public bool IsOpen => Writer is not null && !Text.EndsWith('\n');
}

/// <summary>The text that waits for the next picture, in its order.</summary>
internal sealed class TextQueue
{
    private readonly Lock _gate = new();
    private readonly List<WaitingText> _texts = [];
    private volatile bool _open;
    private volatile int _pauses;

    /// <summary>True when text has to wait. False: it can be written at once.</summary>
    public bool IsOpen => _open && _pauses == 0;

    /// <summary>True when there is something that can be written now.</summary>
    public bool HasRows
    {
        get
        {
            lock (_gate) return Ready(all: false) > 0;
        }
    }

    public void Open()
    {
        lock (_gate) _open = true;
    }

    /// <summary>From now on nothing waits any more. False when something came in the last moment.</summary>
    public bool TryClose()
    {
        lock (_gate)
        {
            if (_texts.Count > 0) return false;
            _open = false;
            return true;
        }
    }

    /// <summary>Nothing waits until <see cref="Resume"/>.</summary>
    public void Pause()
    {
        lock (_gate) _pauses++;
    }

    public void Resume()
    {
        lock (_gate) _pauses--;
    }

    /// <summary>False when nothing moves now. Then the text can be written at once.</summary>
    public bool Add(WaitingText text)
    {
        lock (_gate)
        {
            if (!IsOpen) return false;
            _texts.Add(text);
            return true;
        }
    }

    // ------------------------------------------------------------------ parts that are over

    /// <summary>Notes the place where a part was over.</summary>
    public void Over(LivePart part)
    {
        lock (_gate)
        {
            if (_open && !part.HasLeft && IndexOf(part) < 0) _texts.Add(new WaitingText(null, [], null, string.Empty) { Over = part });
        }
    }

    /// <summary>
    /// The next part that has to end, because text comes after it. <paramref name="now"/>: text will come after it in a moment.
    /// Every part is given out once.
    /// </summary>
    public LivePart? NextOver(bool now)
    {
        lock (_gate)
        {
            for (int i = 0; i < _texts.Count; i++)
            {
                if (_texts[i].Over is not { } part || _texts[i].IsClosing) continue;
                if (!part.IsOver) _texts.RemoveAt(i--); // it went on
                else if (!now && i == _texts.Count - 1) return null;
                else
                {
                    _texts[i].IsClosing = true;
                    return part;
                }
            }

            return null;
        }
    }

    /// <summary>Puts the last rows of a part to its place in the text, or behind everything. Null: they are written already.</summary>
    public void End(LivePart part, WaitingText? last)
    {
        lock (_gate)
        {
            part.HasLeft = true;
            int place = IndexOf(part);
            if (place >= 0) _texts.RemoveAt(place);
            if (last is not null) _texts.Insert(place >= 0 ? place : _texts.Count, last);
        }
    }

    private int IndexOf(LivePart part) => _texts.FindIndex(text => ReferenceEquals(text.Over, part));

    // ------------------------------------------------------------------ writing

    /// <summary>
    /// Hands over what can be written now. A row without an end stays here until its end comes, or the picture would stand in it.
    /// <paramref name="all"/>: this row too.
    /// </summary>
    public WaitingText[] Take(bool all)
    {
        lock (_gate)
        {
            int ready = Ready(all);
            if (ready == 0) return [];
            WaitingText[] texts = [.. _texts.GetRange(0, ready)];
            _texts.RemoveRange(0, ready);
            return texts;
        }
    }

    /// <summary>Hands over everything, also what comes after a part that is over but could not be ended in time.</summary>
    public WaitingText[] TakeRest()
    {
        lock (_gate)
        {
            WaitingText[] texts = [.. _texts.Where(text => text.Over is null)];
            _texts.Clear();
            _open = false;
            return texts;
        }
    }

    private int Ready(bool all)
    {
        int open = -1, count = 0;
        for (; count < _texts.Count && _texts[count].Over is null; count++)
        {
            if (_texts[count].EndsRow) open = -1;
            else if (open < 0 && _texts[count].IsOpen) open = count;
        }

        return all || open < 0 ? count : open;
    }
}
