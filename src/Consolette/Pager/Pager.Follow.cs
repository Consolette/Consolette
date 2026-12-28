namespace Consolette;

// A text that gets longer while the user reads it.
public sealed partial class Pager
{
    private static readonly TimeSpan Patience = TimeSpan.FromMilliseconds(300);

    private readonly List<string>? _lines;
    private bool _rereads, _isOld; // a component can show something else in every picture
    private int _seen;
    private bool _follows, _sticks;
    private UiScreen? _screen;

    /// <summary>A pager that gets its text line by line with <see cref="Add"/>, for a log: <c>new Pager().Follow()</c>.</summary>
    public Pager()
    {
        _content = new StyledLine(string.Empty);
        _lines = [];
        _wraps = true;
    }

    /// <summary>
    /// Adds a line at the end, from any thread. Color codes in it work. The window shows it in a moment, also when thousands of lines come in a second.
    /// </summary>
    public Pager Add(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (_lines is null) throw new InvalidOperationException("This pager shows a fixed text. Use \"new Pager()\" for a text that grows.");
        lock (_lines) _lines.Add(line);
        _screen?.Wake();
        return this;
    }

    /// <summary>
    /// Stays at the end when more lines come. As soon as the user goes up the text stands still, and the last line says how many new lines there are; End
    /// follows again.
    /// </summary>
    public Pager Follow(bool follow = true)
    {
        (_follows, _sticks) = (follow, follow);
        return follow ? Rereads().StartAtEnd() : this;
    }

    /// <summary>Asks a component for its content again in every picture. A text does not change.</summary>
    internal Pager Rereads()
    {
        _rereads = _content is not (StyledLine or AnsiText);
        return this;
    }

    /// <summary>The number of lines that came while the user reads further up.</summary>
    private int NewLines => _follows && !_sticks && _text is { } text ? Math.Max(0, text.LineCount - _seen) : 0;

    private void FollowEnd()
    {
        _screen = UiScreen.Drawing;
        if (_follows && _sticks && _word.Length == 0) _top = int.MaxValue / 2;
    }

    /// <summary>Takes the lines that came since the last picture.</summary>
    private PagerText WithNewLines(PagerText text, int width)
    {
        int before = text.Rows.Count;
        lock (_lines!)
        {
            for (; text.Taken < _lines.Count; text.Taken++) text.Add(_lines[text.Taken], width);
        }

        if (text == _text && _word.Length > 0 && text.Rows.Count > before) _found.AddRange(text.Find(_word, before));
        return text;
    }

    /// <summary>Prints everything, for a pipe and for a text that fits.</summary>
    private void PrintAll()
    {
        if (_lines is null)
        {
            UI.Print(_content);
            return;
        }

        lock (_lines)
        {
            foreach (string line in _lines) UI.Print(new AnsiText(line));
        }
    }

    /// <summary>Everything as rows, when the window it stands in is written into a pipe.</summary>
    private List<Row> Printed(int width)
    {
        if (_lines is null) return _content.RowsFor(width);
        lock (_lines) return [.. _lines.SelectMany(line => new AnsiText(line).RowsFor(width))];
    }

    /// <summary>Shows the lines while they come, until the user closes the pager.</summary>
    internal static async Task ShowAsync(IAsyncEnumerable<string> lines, string title, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!UI.Output.IsInteractive || UI.Plain)
        {
            if (title.Length > 0) UI.Print(new StyledLine(string.Empty).Styled(title, UI.Theme.HeadingStyle));
            await foreach (string line in lines.WithCancellation(cancellationToken).ConfigureAwait(false)) UI.Print(new AnsiText(line));
            return;
        }

        Pager pager = new Pager().Title(title).Follow();
        var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken); // a source that hangs can still look at it later
        Task reading = Task.Run(() => pager.Read(lines, stop), CancellationToken.None);
        bool ended = false;
        try
        {
            ended = await UI.FullScreen(async screen =>
            {
                do screen.Show(pager);
                while (pager.HandleKey(await screen.ReadKeyAsync(stop.Token).ConfigureAwait(false)));
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The source has failed, or the program has stopped it. The next line says which one.
        }

        Task closing = Close(reading, stop);
        // A source that does not look at the token still waits for its next line. Nobody waits for it: it ends as soon as that line comes.
        if (await Task.WhenAny(closing, Task.Delay(Patience, CancellationToken.None)).ConfigureAwait(false) == closing) await closing.ConfigureAwait(false);
        else _ = closing.ContinueWith(static late => late.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        cancellationToken.ThrowIfCancellationRequested();
        if (!ended) throw PromptLoop.Quietly(title);
    }

    private static async Task Close(Task reading, CancellationTokenSource stop)
    {
        try
        {
            await stop.CancelAsync().ConfigureAwait(false);
            await reading.ConfigureAwait(false);
        }
        finally
        {
            stop.Dispose();
        }
    }

    private async Task Read(IAsyncEnumerable<string> lines, CancellationTokenSource stop)
    {
        try
        {
            await foreach (string line in lines.WithCancellation(stop.Token).ConfigureAwait(false))
            {
                if (stop.IsCancellationRequested) break; // this ends the source, also one that does not know the token
                Add(line);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The user has closed the pager.
        }
        catch
        {
            await stop.CancelAsync().ConfigureAwait(false); // the window closes, and the program gets the error
            throw;
        }
    }
}
