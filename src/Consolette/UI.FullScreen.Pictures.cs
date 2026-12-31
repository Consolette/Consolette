using Consolette.Rendering;

namespace Consolette;

// Real pixels in the window. Only a picture that is drawn in it makes them.
public sealed partial class UiScreen
{
    [ThreadStatic] private static UiScreen? _covered;

    /// <summary>The pixels of this window. Null: no picture was ever in it.</summary>
    internal PictureLayer? Pictures;

    private readonly Lock _looking = new(); // only for the clock below, so everybody can set it, also who has the reader of .NET
    private ITimer? _looks;

    /// <summary>The window below a question that is drawn now, or null.</summary>
    internal static UiScreen? Covered => _covered;

    /// <summary>True when the window is in a terminal that can have real pixels. Whether it knows them is found out when a picture needs it.</summary>
    internal bool HasPixels => _interactive && !_plain && _output.HasPixels;

    internal TimeProvider Clock => _output.Clock;

    /// <summary>Draws something that lies on this window later. A picture in it can have real pixels too.</summary>
    internal List<Row> OnTop(Func<List<Row>> draw)
    {
        UiScreen? before = _covered;
        _covered = this;
        try
        {
            return draw();
        }
        finally
        {
            _covered = before;
        }
    }

    /// <summary>
    /// Asks the terminal which pictures it can draw. Who waits for a key of this window finds the answer between the keys. Else it is read here and now: the
    /// program could look for keys by itself, and would take it for one. So no thread of it can begin with that before. False when it could not be asked now.
    /// </summary>
    internal bool AskPictures()
    {
        bool isRead = Volatile.Read(ref _reads) > 0;
        TextReader? reader = null;
        try
        {
            lock (_gate)
            {
                if (!_open || TerminalQuestion.AskPictures(isRead, Answered, out reader) is not { } question) return false;
                LookAtPictures(TerminalQuestion.Limit); // it can come late, and maybe nobody looks for a key then
                WriteCodes(question);
                if (question.Length > 0) DrawAll(); // a terminal that does not know these codes can show them as text, and nothing of it may stay
            }

            if (reader is not null) TerminalQuestion.ReadLate();
            return true;
        }
        finally
        {
            if (reader is not null) QuietKeys.GiveReader(reader);
        }

        void Answered(TerminalAnswers? answers)
        {
            PictureSheet.Answered(answers);
            LookAtPictures(TimeSpan.Zero);
        }
    }

    /// <summary>Takes the answers of the terminal, as long as nobody else reads the keys. Not in the lock of the window: who reads them can need it.</summary>
    private void ReadAnswers() => _turn?.Read(() =>
    {
        TerminalQuestion.ReadLate();
        return true;
    });

    /// <summary>The window ends, and its answer is still on the way. The next program must not get it, and no line that this one reads.</summary>
    private void TakeLastAnswer()
    {
        if (_reader is ConsoleInputReader) ConsoleInputReader.TakeAnswers();
        TerminalQuestion.ReadLate();
    }

    /// <summary>The next picture is drawn completely.</summary>
    internal void DrawAll() => _dirty = true;

    /// <summary>
    /// Looks at the pictures of the last page again after this time and gives them their pixels. The program is not asked for a new page, so it does not matter
    /// what it does meanwhile.
    /// </summary>
    internal void LookAtPictures(TimeSpan after)
    {
        lock (_looking)
        {
            if (_isGone) return;
            _looks ??= _output.Clock.CreateTimer(_ => Sharpen(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _looks.Change(after, Timeout.InfiniteTimeSpan);
        }
    }

    private void Sharpen()
    {
        try
        {
            if (Volatile.Read(ref _reads) == 0) ReadAnswers(); // a program that never looks for a key does not find one that came late
            ScreenBuffer? page;
            lock (_gate) page = _open && _inner is null ? _page : null;
            if (page is null || (page.Width, page.Height) != (Width, Height)) return; // the next one looks after its pictures itself
            Pictures?.Prepare(page, IsUnknown || IsOther(page), isLater: true);
            Repaint();
        }
        catch (Exception)
        {
            // The terminal is gone. The thread of the program notices it by itself, and nobody can catch an error of this one.
        }
    }
}
