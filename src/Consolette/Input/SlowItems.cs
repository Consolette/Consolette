namespace Consolette;

/// <summary>
/// Loads the items for a typed text beside the keys: it waits until nobody types for a moment, stops the request for the older text,
/// and remembers what went wrong.
/// </summary>
internal sealed class SlowItems<T>(Func<string, CancellationToken, Task<IEnumerable<T>>> load)
{
    private const int PauseMilliseconds = 150;

    private Action? _cancel;
    private Task<IEnumerable<T>>? _task;
    private string? _wanted;
    private long _since;

    /// <summary>True until the items for the last text are here.</summary>
    public bool IsWorking => _wanted is not null || _task is not null;

    /// <summary>What the last request said when it failed, or an empty text.</summary>
    public string Problem { get; private set; } = string.Empty;

    /// <summary>The text of the last request.</summary>
    public string Text { get; private set; } = string.Empty;

    /// <summary>Wants the items for this text. An older request is stopped.</summary>
    public void Want(string text)
    {
        Stop();
        (Text, _wanted, _since, Problem) = (text, text, Environment.TickCount64, string.Empty);
    }

    /// <summary>Starts what is wanted when it is time, and gives the items once when they are here. After a mistake there are none.</summary>
    public IReadOnlyList<T>? Take(bool now)
    {
        if (_wanted is { } text)
        {
            if (!now && text.Length > 0 && Environment.TickCount64 - _since < PauseMilliseconds) return null;
            _wanted = null;
            var stop = new CancellationTokenSource();
            _cancel = stop.Cancel;
            _task = Start(text, stop.Token);
        }

        if (_task is not { IsCompleted: true } done) return null;
        _task = null;
        try
        {
            return [.. done.GetAwaiter().GetResult()];
        }
        catch (Exception e)
        {
            Problem = e is OperationCanceledException ? Said("The request was stopped") : e.Message;
            return [];
        }
    }

    /// <summary>Loads the items for one text and waits for them. Null after a mistake.</summary>
    public IReadOnlyList<T>? Load(string text, out string problem)
    {
        Stop();
        try
        {
            problem = string.Empty;
            return [.. load(text, CancellationToken.None).GetAwaiter().GetResult()];
        }
        catch (Exception e)
        {
            problem = e.Message;
            return null;
        }
    }

    public void Stop()
    {
        _cancel?.Invoke();
        (_cancel, _task, _wanted) = (null, null, null);
    }

    // A mistake before the first "await" is a mistake of the request, not of the question.
    private async Task<IEnumerable<T>> Start(string text, CancellationToken stop) => await load(text, stop).ConfigureAwait(false);
}
