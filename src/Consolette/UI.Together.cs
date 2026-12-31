using System.Collections.Concurrent;

namespace Consolette;

// Many items at the same time.
public static partial class UI
{
    /// <summary>
    /// Works on many items at the same time: <c>await UI.Together("Uploading", files, (file, stop) => Upload(file, stop), most: 8);</c>.
    /// One bar stands for all of them, below it only what runs now. An item that fails stays there with its reason and the others go on.
    /// </summary>
    /// <param name="label">The text in front of the bar.</param>
    /// <param name="items">What there is to do.</param>
    /// <param name="work">Does one item. The token is cancelled when everything has to stop.</param>
    /// <param name="name">The name of an item. Without it its own text.</param>
    /// <param name="most">How many run at the same time. Without it as many as the computer has cores, but not more than 8.</param>
    /// <param name="cancellationToken">Stops everything.</param>
    /// <exception cref="AggregateException">Comes at the end, with the errors of all items that failed.</exception>
    public static Task Together<T>(StyledLine label, IEnumerable<T> items, Func<T, CancellationToken, Task> work,
        Func<T, StyledLine>? name = null, int most = 0, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Together(label, items, (item, _, stop) => work(item, stop), name, most, cancellationToken);
    }

    /// <summary>Works on many items at the same time. The work can show how far it is with its task: <c>task.Max(size)</c> gives it a bar.</summary>
    /// <inheritdoc cref="Together{T}(StyledLine, IEnumerable{T}, Func{T, CancellationToken, Task}, Func{T, StyledLine}, int, CancellationToken)"/>
    public static Task Together<T>(StyledLine label, IEnumerable<T> items, Func<T, ProgressTask, CancellationToken, Task> work,
        Func<T, StyledLine>? name = null, int most = 0, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Together(label, items, (item, task, stop) => Ended(work(item, task, stop)), name, most, cancellationToken);
    }

    /// <summary>
    /// Works on many items at the same time and returns the results in the order of the items:
    /// <c>var small = await UI.Together("Shrinking", photos, (photo, stop) => Shrink(photo, stop));</c>.
    /// </summary>
    /// <inheritdoc cref="Together{T}(StyledLine, IEnumerable{T}, Func{T, CancellationToken, Task}, Func{T, StyledLine}, int, CancellationToken)"/>
    public static Task<IReadOnlyList<TResult>> Together<T, TResult>(StyledLine label, IEnumerable<T> items, Func<T, CancellationToken, Task<TResult>> work,
        Func<T, StyledLine>? name = null, int most = 0, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(work);
        return Together(label, items, (item, _, stop) => work(item, stop), name, most, cancellationToken);
    }

    /// <summary>Works on many items at the same time and returns the results in the order of the items. The work can show how far it is with its task.</summary>
    /// <inheritdoc cref="Together{T}(StyledLine, IEnumerable{T}, Func{T, CancellationToken, Task}, Func{T, StyledLine}, int, CancellationToken)"/>
    public static async Task<IReadOnlyList<TResult>> Together<T, TResult>(StyledLine label, IEnumerable<T> items, Func<T, ProgressTask, CancellationToken, Task<TResult>> work,
        Func<T, StyledLine>? name = null, int most = 0, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(work);
        T[] all = [.. items];
        var results = new TResult[all.Length];
        var errors = new ConcurrentQueue<Exception>();
        var options = new ParallelOptions
        {
            MaxDegreeOfParallelism = most > 0 ? most : Math.Clamp(Environment.ProcessorCount, 2, 8),
            CancellationToken = cancellationToken,
        };
        Progress progress = new Progress(Output.Clock).Columns(CountColumns).MaxRows(options.MaxDegreeOfParallelism + 20).Begin(Output);
        ProgressTask sum = progress.Add(label, all.Length);
        try
        {
            await Parallel.ForEachAsync(Enumerable.Range(0, all.Length), options, One).ConfigureAwait(false);
        }
        catch (Exception error)
        {
            progress.Close(error);
            throw;
        }

        progress.Close(null);
        return errors.IsEmpty ? results : throw new AggregateException($"{errors.Count} of {all.Length} failed", errors);

        async ValueTask One(int i, CancellationToken stop)
        {
            ProgressTask task = sum.Visit(name?.Invoke(all[i]) ?? all[i]?.ToString() ?? "?", null, place: i);
            ChildWatch others = ChildWatch.Begin();
            try
            {
                results[i] = await work(all[i], task, stop).ConfigureAwait(false);
                others.End();
                task.Complete();
                sum.Advance();
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception error)
            {
                others.End();
                errors.Enqueue(error);
                task.Fail(error.Message.Split('\n', 2)[0].TrimEnd('\r'));
                sum.Advance(1, Tone.Error);
            }
        }
    }
}
