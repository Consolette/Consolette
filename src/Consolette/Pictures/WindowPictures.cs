using System.Buffers;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// Shows real pixels in a window when the terminal can draw them, also below a dialog, in a pane and while the page is scrolled. A picture that changes again and
/// again has blocks until it rests: to send all of its pixels each time would be too slow.
/// </summary>
internal sealed class WindowPictures(UiScreen screen) : PictureLayer
{
    private const long MostAtOnce = 1_000_000, MostLater = 16_000_000; // pixels that are made for one frame: while the program waits for it, and by the clock
    private const int MostBoxes = 100;

    /// <summary>What changes sooner than this after the last change moves, and it rests when nothing has changed for the longer time.</summary>
    private static readonly TimeSpan Soon = TimeSpan.FromMilliseconds(200), Rest = TimeSpan.FromMilliseconds(400), Next = TimeSpan.FromMilliseconds(16);

    private readonly Lock _gate = new(); // every thread can write a frame
    private readonly Lock _looks = new(); // the program and the clock make pixels, but not at the same time
    private PictureWriter? _writer;
    private string _gone = string.Empty; // codes for pixels that have to go before the next frame
    private bool _asked;
    private TimeSpan _patience = Soon; // so long nobody tries to ask again
    private bool _isReady; // the next frame is drawn completely, and everything is prepared for that
    private volatile bool _isAwaited; // the clock looks at the pictures soon
    private long? _changedAt;
    private HashSet<(ulong Print, int Left, int Top)>? _waits, _due; // what is still drawn with blocks because it moves, and what gets its pixels now

    /// <summary>True when the window that is drawn now can show pixels, or when nobody knows it yet. A picture gets its marks only then.</summary>
    public static bool IsPossible
    {
        get
        {
            if ((UiScreen.Drawing ?? UiScreen.Covered) is not { HasPixels: true } screen || PlainText.IsActive || PictureSheet.IsOff) return false;
            if (PictureSheet.InWindow is { Mode: PictureMode.Blocks }) return false;
            if (screen.Pictures is null) Interlocked.CompareExchange(ref screen.Pictures, new WindowPictures(screen), null);
            return true;
        }
    }

    public override void Prepare(ScreenBuffer frame, bool all, bool isLater)
    {
        if (isLater) _isAwaited = false;
        TimeSpan? again = Next; // the other thread makes pixels now, and maybe not the ones for this frame
        if (_looks.TryEnter())
        {
            try
            {
                again = Look(frame, all, isLater ? MostLater : MostAtOnce);
            }
            finally
            {
                _looks.Exit();
            }
        }

        if (again is not { } time) return;
        _isAwaited = true;
        screen.LookAtPictures(time);
    }

    /// <summary>Makes the pixels that are missing. The result says when somebody has to look at this frame again, or null when nothing is missing any more.</summary>
    private TimeSpan? Look(ScreenBuffer frame, bool all, long most)
    {
        List<PicturePlace> places = Find(frame);
        places.RemoveAll(place => !place.IsSeen);
        if (places.Count > 0 && !FindWriter()) return _patience *= 2; // it could not be asked now
        if (_writer is not { } writer) return null;
        List<PicturePlace> fresh;
        lock (_gate)
        {
            if (all) _gone += writer.Leave();
            _isReady = all;
            fresh = places.FindAll(place => !writer.Knows(place) && writer.SizeOf(place.Mark) is not null);
        }

        if (fresh.Count == 0) return null;
        if (UntilTurn(fresh, writer.CanMove) is { } wait) return wait;
        long together = 0;
        foreach (PicturePlace place in fresh)
        {
            (int width, int height) = writer.SizeOf(place.Mark) ?? default;
            bool isNew;
            lock (_gate) isNew = !writer.Has(place.Mark);
            if (isNew && (together += (long)width * height) > most) return Next;
            PictureImage? image = isNew ? writer.Make(place.Mark, width, height) : null; // it takes some time, so nobody has to wait for the lock
            lock (_gate) writer.Learn(place, image);
        }

        _due = null;
        return null;
    }

    /// <summary>The time until new pixels may be made, or null: now. A picture that changes again and again waits until it rests.</summary>
    private TimeSpan? UntilTurn(List<PicturePlace> fresh, bool canMove)
    {
        var now = new HashSet<(ulong, int, int)>();
        foreach (PicturePlace place in fresh) now.Add(canMove ? (place.Mark.Print, 0, 0) : (place.Mark.Print, place.Left, place.Top));
        if (_due?.IsSupersetOf(now) == true) return null;
        bool isSame = _waits?.SetEquals(now) == true;
        TimeSpan since = _changedAt is { } at ? screen.Clock.GetElapsedTime(at) : TimeSpan.MaxValue;
        if (!isSame) _changedAt = screen.Clock.GetTimestamp();
        bool isTurn = since >= (isSame ? Rest : Soon);
        _due = isTurn ? now : null;
        _waits = isTurn ? null : now;
        return isTurn ? null : isSame ? Rest - since : Rest;
    }

    /// <summary>Finds out what draws the pixels in this terminal. False: nobody could ask it now. Until its answer is there the blocks are.</summary>
    private bool FindWriter()
    {
        if (PictureSheet.InWindow is null) _asked = _asked || screen.AskPictures();
        if (PictureSheet.InWindow is not { } way) return _asked;
        (double Width, double Height) cell = way.Cell is { Width: > 0, Height: > 0 } ? way.Cell : (10, 20);
        if (_writer is { } old && old.Mode == way.Mode && old.Cell == cell) return true;
        lock (_gate)
        {
            _gone += _writer?.Leave();
            if (_writer is not null) screen.DrawAll(); // the program has chosen another way, or the letters have another size
            _writer = way.Mode switch { PictureMode.Kitty => new KittyWindow { Cell = cell }, PictureMode.Sixel => new SixelWindow { Cell = cell }, _ => null };
        }

        return true;
    }

    public override string Leave()
    {
        lock (_gate)
        {
            string codes = _gone + _writer?.Leave();
            (_gone, _isReady) = (string.Empty, false);
            return codes;
        }
    }

    public override PictureCodes Take(ScreenBuffer frame, ScreenBuffer shown, bool all, ColorMode colors)
    {
        lock (_gate)
        {
            List<PicturePlace> places = Find(frame);
            string gone = _gone + (all && !_isReady ? _writer?.Leave() : string.Empty);
            (_gone, _isReady) = (string.Empty, false);
            ScreenBuffer clean = WithoutMarks(frame);
            if (_writer is not { } writer) return new PictureCodes(clean, shown, [], []);
            if (!_isAwaited && places.Exists(place => place.IsSeen && !writer.Knows(place) && writer.SizeOf(place.Mark) is not null))
            {
                // They have to be sent again, or they come out from below a short message, and nobody has prepared this frame.
                _isAwaited = true;
                screen.LookAtPictures(Next);
            }

            places.RemoveAll(place => !writer.Knows(place));
            foreach (PicturePlace place in places) MakeRoom(place, clean, writer);
            PictureCodes codes = writer.Write(places, clean, shown, all, colors);
            return gone.Length == 0 ? codes : codes with { Before = [.. System.Text.Encoding.ASCII.GetBytes(gone), .. codes.Before] };
        }
    }

    private static ScreenBuffer WithoutMarks(ScreenBuffer frame)
    {
        ScreenBuffer clean = frame;
        for (int i = 0; i < frame.Width * frame.Height; i++)
        {
            if (LinkTarget.Of(frame.Cells[i].LinkNumber) is not { Picture: not null } mark) continue;
            if (ReferenceEquals(clean, frame))
            {
                clean = ScreenBuffer.Create(frame.Width, frame.Height);
                clean.Start(frame);
            }

            clean.SetStyle(i % frame.Width, i / frame.Width, frame.Cells[i].Style.WithTarget(mark.Below));
        }

        return clean;
    }

    /// <summary>Leaves out the cells that show something else, and takes the blocks away where they would be seen.</summary>
    private static void MakeRoom(PicturePlace place, ScreenBuffer frame, PictureWriter writer)
    {
        PictureMark mark = place.Mark;
        for (int row = 0; row < mark.Rows; row++)
        {
            for (int column = 0; column < mark.Columns; column++)
            {
                if (!place.Sees(column, row)) continue;
                bool isText = mark.Texts?.ReadCell(column, row) is { IsEmpty: false } text && (!writer.CanBeBelow || text.Background.Kind != ColorKind.None);
                if (isText || (place.Top + row == frame.Height - 1 && !writer.CanBeLast)) place.Hide(column, row);
            }
        }

        if (place.Boxes().Count > MostBoxes) place.HideAll();
        if (!place.IsSeen || writer.Below(place) is not { } blank) return;
        var behind = new UiColor[mark.Columns];
        for (int row = Math.Max(0, -place.Top); row < Math.Min(mark.Rows, frame.Height - place.Top); row++)
        {
            FindBackground(place, frame, row, behind);
            for (int column = 0; column < mark.Columns; column++)
            {
                // A character stays as it is, on the color of its block: there are terminals that show this one and not the picture behind it.
                if (place.Sees(column, row) && !mark.HasSign(column, row)) frame.Put(place.Left + column, place.Top + row, new Cell { Rune = blank, Style = UiStyle.Plain.On(behind[column]) });
            }
        }
    }

    /// <summary>
    /// The background of a row, which can be seen through transparent pixels: the one that the page gives to the empty cells of the picture. The others have it
    /// from the nearest of these, or from beside the picture.
    /// </summary>
    private static void FindBackground(PicturePlace place, ScreenBuffer frame, int row, UiColor[] behind)
    {
        PictureMark mark = place.Mark;
        int y = place.Top + row, first = -1;
        UiColor last = default;
        for (int column = 0; column < mark.Columns; column++)
        {
            if (place.Sees(column, row) && mark.Blocks.ReadCell(column, row).Background.Kind == ColorKind.None)
            {
                last = frame.ReadCell(place.Left + column, y).Background;
                if (first < 0) first = column;
            }

            behind[column] = last;
        }

        UiColor start = first >= 0 ? behind[first] : place.Left > 0 ? frame.ReadCell(place.Left - 1, y).Background : frame.ReadCell(place.Left + mark.Columns, y).Background;
        Array.Fill(behind, start, 0, first < 0 ? mark.Columns : first);
    }

    // ------------------------------------------------------------------ where they are

    /// <summary>
    /// All pictures in a frame, with the cells that still look as they were drawn. A cell knows only its column or only its row, so the ones beside it say the
    /// other half. The same picture can stand in several places, and any part of it can be missing.
    /// </summary>
    internal static List<PicturePlace> Find(ScreenBuffer frame)
    {
        (int width, int height) = (frame.Width, frame.Height);
        LinkTarget?[]? marks = null;
        var places = new List<PicturePlace>();
        try
        {
            for (int i = 0; i < width * height; i++)
            {
                if (LinkTarget.Of(frame.Cells[i].LinkNumber) is not { Picture: not null } mark) continue;
                if (marks is null) Array.Clear(marks = ArrayPool<LinkTarget?>.Shared.Rent(width * height));
                marks[i] = mark;
            }

            if (marks is null) return places;
            PicturePlace? last = null;
            (int Column, int Row)? before = null;
            for (int i = 0; i < width * height; i++)
            {
                if (marks[i] is not { Picture: { } picture } mark)
                {
                    before = null;
                    continue;
                }

                // Both halves of a wide character have the mark of the first one.
                before = !frame.Cells[i].IsContinuation ? PlaceOf(marks, width, height, i % width, i / width, picture, mark) : before is { } half ? (half.Column + 1, half.Row) : null;
                if (before is not { } at || at.Column >= picture.Columns) continue;
                (int left, int top) = (i % width - at.Column, i / width - at.Row);
                if (last?.Is(picture, left, top) != true)
                {
                    last = places.Find(place => place.Is(picture, left, top));
                    if (last is null) places.Add(last = new PicturePlace(picture, left, top));
                }

                Cell drawn = picture.Blocks.ReadCell(at.Column, at.Row);
                last.Compare(at.Column, at.Row, drawn, frame.Cells[i].ShowsSameAs(drawn));
            }

            foreach (PicturePlace place in places) place.HideChanged();
            return places;
        }
        finally
        {
            if (marks is not null) ArrayPool<LinkTarget?>.Shared.Return(marks, clearArray: true);
        }
    }

    /// <summary>The column and the row of the picture that a cell shows. Null when nothing beside it says that, or when they do not agree.</summary>
    private static (int Column, int Row)? PlaceOf(LinkTarget?[] marks, int width, int height, int x, int y, PictureMark picture, LinkTarget mark)
    {
        int? column = picture.ColumnOf(mark);
        (int Column, int Row)? found = null;
        for (int side = 0; side < 4; side++)
        {
            (int right, int down) = side switch { 0 => (-1, 0), 1 => (1, 0), 2 => (0, -1), _ => (0, 1) };
            if (x + right < 0 || x + right >= width || y + down < 0 || y + down >= height) continue;
            if (marks[(y + down) * width + x + right] is not { } next || next.Picture != picture) continue;
            int? other = picture.ColumnOf(next);
            if (other is null == column is null) continue;
            (int Column, int Row) at = column is { } own ? (own, picture.RowOf(next) - down) : (other!.Value - right, picture.RowOf(mark));
            // At the edge of the picture the next cell can belong to another place with the same picture.
            if (!picture.Has(at.Column, at.Row, column is not null) || !picture.Has(at.Column + right, at.Row + down, column is null)) continue;
            if (found is { } known && known != at) return null;
            found = at;
        }

        return found;
    }
}

/// <summary>A picture in a frame of a window: where its upper left corner is, maybe outside of the window, and which of its cells can be seen.</summary>
internal sealed class PicturePlace(PictureMark mark, int left, int top)
{
    private readonly bool[] _seen = new bool[mark.Columns * mark.Rows];
    private int _same, _other; // cells with a color: how many still have it, and how many got another one

    public PictureMark Mark => mark;

    public int Left => left;

    public int Top => top;

    public bool IsSeen => Array.IndexOf(_seen, true) >= 0;

    public bool Is(PictureMark other, int x, int y) => ReferenceEquals(other, mark) && x == left && y == top;

    public bool Sees(int column, int row) => _seen[row * mark.Columns + column];

    public void Show(int column, int row) => _seen[row * mark.Columns + column] = true;

    /// <summary>Looks at one cell of the frame: does it still look as it was drawn?</summary>
    public void Compare(int column, int row, in Cell drawn, bool isSame)
    {
        if (isSame) Show(column, row);
        if (drawn.Rune.Value is 0 or ' ' && drawn.Background.Kind == ColorKind.None) return; // a blank has no color that somebody can change
        if (isSame) _same++;
        else _other++;
    }

    /// <summary>
    /// Somebody has given other colors to the picture, and its pixels do not have them. Then all of it keeps its blocks, also where a cell is blank and nobody can see
    /// the difference: pixels only there would be the rest of another picture.
    /// </summary>
    public void HideChanged()
    {
        if (_other > _same) HideAll();
    }

    public void Hide(int column, int row) => _seen[row * mark.Columns + column] = false;

    public void HideAll() => Array.Clear(_seen);

    /// <summary>The cells that can be seen, as numbers of cells in a window with this width.</summary>
    public IEnumerable<int> SeenIn(int width)
    {
        for (int i = 0; i < _seen.Length; i++)
        {
            if (_seen[i]) yield return (top + i / mark.Columns) * width + left + i % mark.Columns;
        }
    }

    /// <summary>The cells that can be seen, as a few rectangles. The ones with characters on them stand alone.</summary>
    public List<CellBox> Boxes()
    {
        List<CellBox> done = [], above = []; // above: they reach the row before
        for (int row = 0; row < mark.Rows; row++)
        {
            var now = new List<CellBox>();
            for (int column = 0; column < mark.Columns; column++)
            {
                if (!Sees(column, row)) continue;
                (int from, bool hasSigns) = (column, mark.HasSign(column, row));
                while (column + 1 < mark.Columns && Sees(column + 1, row) && mark.HasSign(column + 1, row) == hasSigns) column++;
                int across = column + 1 - from, same = above.FindIndex(box => box.Column == from && box.Across == across && box.HasSigns == hasSigns);
                now.Add(same < 0 ? new CellBox(from, row, across, 1, hasSigns) : above[same] with { Down = above[same].Down + 1 });
                if (same >= 0) above.RemoveAt(same);
            }

            done.AddRange(above);
            above = now;
        }

        done.AddRange(above);
        return done;
    }
}
